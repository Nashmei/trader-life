// TRADER LIFE core test harness. Runs on plain .NET (no Unity):
//   dotnet run --project Tests/TraderLife.Tests.csproj
using System;
using System.Collections.Generic;
using System.Text.Json;
using TraderLife.Core;

public static class CoreTests
{
    static int passed, failed;
    static void Check(string name, bool cond, string detail = "")
    {
        if (cond) { passed++; Console.WriteLine("  PASS  " + name); }
        else { failed++; Console.WriteLine("  FAIL  " + name + "  " + detail); }
    }
    static bool Near(double a, double b, double tol) { return Math.Abs(a - b) <= tol; }

    public static int Main()
    {
        Console.WriteLine("=== TRADER LIFE core tests ===");

        // ---- Market: ticks move, candles aggregate ----
        var market = new MarketSimulator(seed: 42);
        double gold0 = market.Get("XAUUSD").Mid;
        Check("market has 7 symbols", market.Symbols.Count == 7);
        Check("history pre-seeded (M1 candles)", market.Get("XAUUSD").M1.Count > 2000,
              "count=" + market.Get("XAUUSD").M1.Count);
        for (int i = 0; i < 240; i++) market.Step(1.0);
        double gold1 = market.Get("XAUUSD").Mid;
        Check("price moves over 4 game hours", Math.Abs(gold1 - gold0) > 0.01, gold0 + " -> " + gold1);
        Check("bid < ask, spread positive", market.Get("XAUUSD").Bid < market.Get("XAUUSD").Ask);
        var m5 = market.GetCandles("XAUUSD", Timeframe.M5, 100);
        var m1 = market.GetCandles("XAUUSD", Timeframe.M1, 500);
        Check("M5 aggregation fewer than M1", m5.Count < m1.Count, m5.Count + " vs " + m1.Count);
        bool ohlcOk = true;
        foreach (var c in m5) if (!(c.High >= Math.Max(c.Open, c.Close) && c.Low <= Math.Min(c.Open, c.Close))) ohlcOk = false;
        Check("candle OHLC invariants hold", ohlcOk);
        var h1 = market.GetCandles("BTCUSD", Timeframe.H1, 60);
        Check("H1 candles exist", h1.Count >= 40, "count=" + h1.Count);

        // Determinism with same seed
        var mA = new MarketSimulator(seed: 7); var mB = new MarketSimulator(seed: 7);
        for (int i = 0; i < 60; i++) { mA.Step(1); mB.Step(1); }
        Check("deterministic seed reproduces prices", Near(mA.Get("EURUSD").Mid, mB.Get("EURUSD").Mid, 1e-12));

        // News shock moves price + emits item
        var mNews = new MarketSimulator(seed: 3);
        double before = mNews.Get("XAUUSD").Mid;
        mNews.ForceNews("XAUUSD", 3);
        Check("news shock moves price up", mNews.Get("XAUUSD").Mid > before);
        Check("news item emitted", mNews.PendingNews.Count == 1);

        // Indicators
        var candles = market.GetCandles("XAUUSD", Timeframe.M15, 200);
        var sma = Indicators.Sma(candles, 20);
        var ema = Indicators.Ema(candles, 20);
        var rsi = Indicators.Rsi(candles, 14);
        Check("SMA defined after period", !double.IsNaN(sma[sma.Length - 1]) && double.IsNaN(sma[0]));
        Check("EMA defined after period", !double.IsNaN(ema[ema.Length - 1]));
        double lastRsi = rsi[rsi.Length - 1];
        Check("RSI within 0..100", lastRsi >= 0 && lastRsi <= 100, "rsi=" + lastRsi);

        // ---- Trading: buy/sell P/L math with spread ----
        var session = new GameSession(seed: 11);
        var eng = session.Trading; var mkt = session.Market;
        eng.SlippageFactor = 0; // exact math
        string err;
        double bal0 = eng.Balance;
        var pos = eng.OpenMarket(mkt, "XAUUSD", Side.Buy, 0.10, 0, 0, out err);
        Check("market buy opens", pos != null, err ?? "");
        Check("buy entry = ask (spread paid)", Near(pos.EntryPrice, mkt.Get("XAUUSD").Ask, 1e-9));
        double floatNow = eng.ProfitOf(pos, mkt);
        Check("immediate floating P/L = -spread cost", floatNow < 0 && Near(floatNow, -mkt.Get("XAUUSD").Spread * 0.10 * 100, 0.01),
              "float=" + floatNow);
        // Force price up $10 -> profit = (10 - spread) * 0.1 * 100
        mkt.Get("XAUUSD").Mid += 10;
        double expected = (mkt.Get("XAUUSD").Bid - pos.EntryPrice) * 0.10 * 100;
        double realized = eng.ClosePosition(mkt, pos.Id);
        Check("close P/L math correct", Near(realized, expected, 0.01), realized + " vs " + expected);
        Check("balance updated by realized P/L", Near(eng.Balance, bal0 + realized, 0.01));
        Check("history recorded", eng.History.Count == 1 && eng.TotalTrades == 1);

        // Sell side
        var sell = eng.OpenMarket(mkt, "EURUSD", Side.Sell, 0.50, 0, 0, out err);
        Check("market sell opens at bid", sell != null && Near(sell.EntryPrice, mkt.Get("EURUSD").Bid, 1e-9), err ?? "");
        mkt.Get("EURUSD").Mid -= 0.0020; // price falls -> sell profits
        double sellProfit = eng.ClosePosition(mkt, sell.Id);
        Check("sell profits when price falls", sellProfit > 50, "profit=" + sellProfit);

        // Margin rejection
        var tooBig = eng.OpenMarket(mkt, "XAUUSD", Side.Buy, 50, 0, 0, out err);
        Check("oversized position rejected on margin", tooBig == null && err != null, err ?? "opened!");

        // SL / TP validation + triggering
        double mid = mkt.Get("XAUUSD").Mid;
        var badSl = eng.OpenMarket(mkt, "XAUUSD", Side.Buy, 0.05, mid + 5, 0, out err);
        Check("invalid SL (above entry for buy) rejected", badSl == null);
        var tpPos = eng.OpenMarket(mkt, "XAUUSD", Side.Buy, 0.05, mid - 8, mid + 6, out err);
        Check("position with SL/TP opens", tpPos != null, err ?? "");
        mkt.Get("XAUUSD").Mid += 7; // bid crosses TP
        eng.Update(mkt);
        Check("take profit triggers close", eng.Positions.Count == 0 &&
              eng.History[eng.History.Count - 1].CloseReason == "TakeProfit");
        var slPos = eng.OpenMarket(mkt, "XAUUSD", Side.Buy, 0.05, mkt.Get("XAUUSD").Mid - 5, 0, out err);
        mkt.Get("XAUUSD").Mid -= 6;
        eng.Update(mkt);
        Check("stop loss triggers close at a loss", eng.Positions.Count == 0 &&
              eng.History[eng.History.Count - 1].CloseReason == "StopLoss" &&
              eng.History[eng.History.Count - 1].Profit < 0);

        // Pending orders
        double askNow = mkt.Get("BTCUSD").Ask;
        var pend = eng.PlacePending(mkt, "BTCUSD", PendingType.BuyLimit, 0.05, askNow - 500, 0, 0, out err);
        Check("buy limit placed below ask", pend != null, err ?? "");
        var badPend = eng.PlacePending(mkt, "BTCUSD", PendingType.BuyLimit, 0.05, askNow + 500, 0, 0, out err);
        Check("buy limit above ask rejected", badPend == null);
        mkt.Get("BTCUSD").Mid -= 600;
        eng.Update(mkt);
        Check("pending buy limit fills when price reaches it", eng.Pending.Count == 0 && eng.Positions.Count == 1);
        eng.ClosePosition(mkt, eng.Positions[0].Id);

        // Margin call / stop-out
        var s2 = new GameSession(seed: 5);
        s2.Trading.SlippageFactor = 0;
        // Deposit more so a big position fits, then crash the price.
        s2.Trading.Deposit(6000);
        var big = s2.Trading.OpenMarket(s2.Market, "XAUUSD", Side.Buy, 1.0, 0, 0, out err);
        Check("big position opens with margin", big != null, err ?? "");
        s2.Market.Get("XAUUSD").Mid -= 80; // huge adverse move on 1 lot gold
        s2.Trading.Update(s2.Market);
        Check("stop-out liquidates on margin call", s2.Trading.Positions.Count == 0 &&
              s2.Trading.History[s2.Trading.History.Count - 1].CloseReason == "StopOut");
        Check("balance never negative after stop-out", s2.Trading.Balance >= 0, "bal=" + s2.Trading.Balance);

        // ---- Economy: deposit/withdraw, shop, net worth ----
        var s3 = new GameSession(seed: 9);
        double bank0 = s3.Economy.Bank, trade0 = s3.Trading.Balance;
        string msg = s3.BankToTrading(200);
        Check("bank -> trading deposit", Near(s3.Economy.Bank, bank0 - 200, 0.01) && Near(s3.Trading.Balance, trade0 + 200, 0.01), msg);
        msg = s3.TradingToBank(150);
        Check("trading -> bank withdrawal", Near(s3.Trading.Balance, trade0 + 50, 0.01), msg);
        msg = s3.BankToTrading(999999);
        Check("overdraft deposit refused", s3.Economy.Bank >= 0 && msg.Contains("Not enough"), msg);
        double nw0 = s3.NetWorth;
        Check("net worth = cash+bank+equity+assets", nw0 > 900 && nw0 < 1100, "nw=" + nw0);

        s3.Economy.Bank += 5000;
        string shopErr;
        bool bought = s3.Economy.BuyUpgrade("pc2", s3.ClockMinutes, out shopErr);
        Check("upgrade purchase deducts money", bought && s3.Economy.Owns("pc2"), shopErr ?? "");
        Check("PC2 unlocks pro indicators + drawing", s3.Economy.ProIndicatorsUnlocked && s3.Economy.DrawingUnlocked);
        bool boughtAgain = s3.Economy.BuyUpgrade("pc2", s3.ClockMinutes, out shopErr);
        Check("double-buy refused", !boughtAgain);
        bool skipTier = s3.Economy.BuyUpgrade("monitor3", s3.ClockMinutes, out shopErr);
        Check("prerequisite enforced (monitor3 needs monitor2)", !skipTier);
        s3.ApplyUpgradeEffects();
        Check("PC2 reduces slippage", s3.Trading.SlippageFactor < 0.15);
        Check("wealth rank progresses", Economy.WealthRank(500) == "Broke Beginner" &&
              Economy.WealthRank(30000) == "Pro Trader" && Economy.WealthRank(2000000) == "Trading Tycoon");

        // Food shopping + eating
        bool foodBought = s3.Economy.BuyFood("burger", 2, s3.ClockMinutes, out shopErr);
        Check("buy food into inventory", foodBought && s3.Economy.FoodCount("burger") == 2, shopErr ?? "");

        // ---- Life: sleep/eat/decay/day rollover bills ----
        var s4 = new GameSession(seed: 13);
        s4.Life.Energy = 30; s4.Life.Satiety = 40;
        s4.Sleep(8);
        Check("sleep restores energy", s4.Life.Energy > 90, "energy=" + s4.Life.Energy);
        double satBefore = s4.Life.Satiety;
        string eatMsg = s4.Eat("instant_noodles");
        Check("eat raises satiety + consumes item", s4.Life.Satiety > satBefore && s4.Economy.FoodCount("instant_noodles") == 2, eatMsg);
        double energyBefore = s4.Life.Energy;
        s4.AdvanceGameMinutes(120, awake: true);
        Check("awake decay drains energy/satiety", s4.Life.Energy < energyBefore);
        int dayBefore = s4.Day; double bankBefore = s4.Economy.Bank + s4.Economy.Cash;
        s4.MinuteOfDay = 1430;
        s4.AdvanceGameMinutes(30, awake: true);
        Check("day rollover increments day", s4.Day == dayBefore + 1);
        Check("rent+bills charged at day rollover", s4.Economy.Bank + s4.Economy.Cash < bankBefore,
              bankBefore + " -> " + (s4.Economy.Bank + s4.Economy.Cash));
        string workMsg = s4.FreelanceWork(2);
        Check("freelance work pays", workMsg.Contains("paid"), workMsg);
        int lvl0 = s4.Life.SkillLevel;
        s4.Study(6);
        Check("study grants skill XP", s4.Life.SkillXp > 0 && s4.Life.SkillLevel >= lvl0);

        // Positions survive / SL-TP can trigger while sleeping (fast-forward sim)
        var s5 = new GameSession(seed: 17);
        s5.Trading.SlippageFactor = 0;
        var overnight = s5.Trading.OpenMarket(s5.Market, "XAUUSD", Side.Buy, 0.05, 0,
                                              s5.Market.Get("XAUUSD").Mid + 3, out err);
        Check("overnight position opens", overnight != null, err ?? "");
        s5.Sleep(10);
        Check("market kept simulating during sleep", s5.Market.TimeMinutes > 2880 + 500);

        // ---- Save DTO round-trip via JSON (fields, like Unity JsonUtility) ----
        var s6 = new GameSession(seed: 21);
        s6.Economy.Bank += 1234.56;
        s6.Trading.Deposit(2000); s6.Trading.OpenMarket(s6.Market, "NAS100", Side.Buy, 0.20, 0, 0, out err);
        s6.Economy.BuyUpgrade("plant", s6.ClockMinutes, out shopErr);
        s6.Day = 4; s6.MinuteOfDay = 15 * 60 + 30;
        var dto = s6.ExportState();
        var jsonOpts = new JsonSerializerOptions { IncludeFields = true };
        string json = JsonSerializer.Serialize(dto, jsonOpts);
        var dto2 = JsonSerializer.Deserialize<GameStateDto>(json, jsonOpts);
        var s7 = new GameSession(seed: 99);
        s7.ImportState(dto2);
        Check("save round-trip: day/clock", s7.Day == 4 && Near(s7.MinuteOfDay, 930, 0.01));
        Check("save round-trip: bank", Near(s7.Economy.Bank, s6.Economy.Bank, 0.01));
        Check("save round-trip: open position restored", s7.Trading.Positions.Count == 1 &&
              s7.Trading.Positions[0].Symbol == "NAS100" && Near(s7.Trading.Positions[0].Lots, 0.20, 1e-9));
        Check("save round-trip: upgrade owned", s7.Economy.Owns("plant"));
        Check("save round-trip: symbol prices restored",
              Near(s7.Market.Get("XAUUSD").Mid, s6.Market.Get("XAUUSD").Mid, 0.01));
        Check("save JSON is non-trivial", json.Length > 500, "len=" + json.Length);

        Console.WriteLine("=== " + passed + " passed, " + failed + " failed ===");
        return failed == 0 ? 0 : 1;
    }
}
