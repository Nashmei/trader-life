// TRADER LIFE - Core market simulation. Pure C#, no UnityEngine dependency.
// Offline dynamic market: geometric Brownian motion with trend regimes,
// volatility clustering, spreads that widen with volatility, scheduled and
// random economic news shocks, and M1 candle aggregation to higher timeframes.
using System;
using System.Collections.Generic;

namespace TraderLife.Core
{
    public enum Timeframe { M1 = 1, M5 = 5, M15 = 15, H1 = 60, D1 = 1440 }

    [Serializable]
    public class Candle
    {
        public double TimeMinutes; // bucket start, minutes since market epoch
        public double Open, High, Low, Close;
        public double Volume;
        public Candle() { }
        public Candle(double t, double price) { TimeMinutes = t; Open = High = Low = Close = price; }
        public void Update(double price, double vol)
        {
            if (price > High) High = price;
            if (price < Low) Low = price;
            Close = price;
            Volume += vol;
        }
    }

    [Serializable]
    public class NewsItem
    {
        public double TimeMinutes;
        public string Symbol;      // affected symbol, or "ALL"
        public string Headline;
        public int Impact;         // -3..+3 signed strength
        public NewsItem() { }
        public NewsItem(double t, string sym, string head, int impact)
        { TimeMinutes = t; Symbol = sym; Headline = head; Impact = impact; }
    }

    public class SymbolDef
    {
        public string Symbol, DisplayName;
        public double StartPrice;
        public double DailyVolatility; // e.g. 0.012 = 1.2% typical daily move
        public double BaseSpread;      // in price units
        public double ContractSize;    // units per 1.00 lot
        public int Digits;
        public double MinLot = 0.01, MaxLot = 50.0, LotStep = 0.01;
        public SymbolDef(string s, string name, double start, double vol, double spread, double contract, int digits)
        { Symbol = s; DisplayName = name; StartPrice = start; DailyVolatility = vol; BaseSpread = spread; ContractSize = contract; Digits = digits; }
    }

    public class SymbolState
    {
        public SymbolDef Def;
        public double Mid;
        public double DayOpen;
        public double TrendDriftPerDay;   // current regime drift (fraction/day)
        public double VolMultiplier = 1.0; // volatility clustering state
        public double RegimeMinutesLeft;
        public List<Candle> M1 = new List<Candle>();
        public double Bid { get { return Mid - Spread / 2.0; } }
        public double Ask { get { return Mid + Spread / 2.0; } }
        public double Spread { get { return Def.BaseSpread * (0.7 + 0.6 * VolMultiplier); } }
        public double ChangePct { get { return DayOpen > 0 ? (Mid - DayOpen) / DayOpen * 100.0 : 0; } }
    }

    public class MarketSimulator
    {
        public readonly List<SymbolState> Symbols = new List<SymbolState>();
        private readonly Dictionary<string, SymbolState> _bySymbol = new Dictionary<string, SymbolState>();
        private readonly Random _rng;
        private double _spareGaussian; private bool _hasSpare;

        public double TimeMinutes { get; private set; }
        public List<NewsItem> PendingNews = new List<NewsItem>(); // drained by GameSession
        private double _nextNewsAt;
        public bool NewsEnabled = true;

        private static readonly string[] BullHeadlines = {
            "Central bank hints at rate cuts, risk assets rally",
            "Strong jobs data beats expectations",
            "Inflation cools faster than forecast",
            "Major fund announces large buy program",
            "Trade tensions ease after new agreement",
            "Earnings season opens with upside surprise"
        };
        private static readonly string[] BearHeadlines = {
            "Inflation prints hotter than expected",
            "Central bank official warns on sticky prices",
            "Geopolitical tensions escalate overnight",
            "Weak retail sales miss forecasts",
            "Liquidity crunch fears hit markets",
            "Major bank downgrades growth outlook"
        };
        private static readonly string[] GoldBull = {
            "Safe-haven demand surges, gold bid aggressively",
            "Central banks step up gold purchases",
            "Real yields slide, gold breaks higher"
        };
        private static readonly string[] GoldBear = {
            "Dollar strength pressures gold lower",
            "Profit-taking hits gold after record run",
            "Risk-on mood drains safe-haven flows"
        };
        private static readonly string[] CryptoBull = {
            "Spot ETF inflows hit weekly record",
            "Whale wallets accumulate on dip",
            "Exchange reserves fall to multi-year low"
        };
        private static readonly string[] CryptoBear = {
            "Regulator signals tougher crypto rules",
            "Large liquidation cascade shakes crypto",
            "Exchange outage spooks traders"
        };

        public MarketSimulator(int seed = 0, bool seedHistory = true)
        {
            _rng = seed == 0 ? new Random() : new Random(seed);
            AddSymbol(new SymbolDef("XAUUSD", "Gold",        2650.00, 0.011, 0.35,   100,    2));
            AddSymbol(new SymbolDef("EURUSD", "Euro / Dollar", 1.0850, 0.0045, 0.00012, 100000, 5));
            AddSymbol(new SymbolDef("GBPUSD", "Pound / Dollar",1.2720, 0.0055, 0.00016, 100000, 5));
            AddSymbol(new SymbolDef("BTCUSD", "Bitcoin",     97500.0, 0.028,  18.0,   1,      1));
            AddSymbol(new SymbolDef("USOIL",  "Crude Oil",      71.40, 0.016,  0.045,  1000,   2));
            AddSymbol(new SymbolDef("NAS100", "Nasdaq 100",   21450.0, 0.013,  1.8,    20,     1));
            AddSymbol(new SymbolDef("SPX500", "S&P 500",       5980.0, 0.009,  0.55,   50,     1));

            // Pre-roll two days of M1 history so charts/indicators have data at start.
            if (seedHistory)
            {
                NewsEnabled = false;
                for (int i = 0; i < 2880; i++) Step(1.0);
                NewsEnabled = true;
                PendingNews.Clear();
            }
            foreach (var s in Symbols) s.DayOpen = s.Mid;
            ScheduleNextNews();
        }

        private void AddSymbol(SymbolDef def)
        {
            var st = new SymbolState { Def = def, Mid = def.StartPrice, DayOpen = def.StartPrice, RegimeMinutesLeft = 60 + _rng.NextDouble() * 300 };
            Symbols.Add(st);
            _bySymbol[def.Symbol] = st;
        }

        public SymbolState Get(string symbol) { return _bySymbol[symbol]; }
        public bool Has(string symbol) { return _bySymbol.ContainsKey(symbol); }

        private double Gaussian()
        {
            if (_hasSpare) { _hasSpare = false; return _spareGaussian; }
            double u, v, s;
            do { u = _rng.NextDouble() * 2 - 1; v = _rng.NextDouble() * 2 - 1; s = u * u + v * v; } while (s >= 1 || s == 0);
            double mul = Math.Sqrt(-2.0 * Math.Log(s) / s);
            _spareGaussian = v * mul; _hasSpare = true;
            return u * mul;
        }

        private void ScheduleNextNews()
        {
            // A news event every ~2-7 game hours.
            _nextNewsAt = TimeMinutes + 120 + _rng.NextDouble() * 300;
        }

        /// <summary>Advance the market by dtMinutes (call with small steps, e.g. &lt;=1).</summary>
        public void Step(double dtMinutes)
        {
            if (dtMinutes <= 0) return;
            double remaining = dtMinutes;
            while (remaining > 0)
            {
                double dt = Math.Min(remaining, 1.0);
                remaining -= dt;
                TimeMinutes += dt;

                if (NewsEnabled && TimeMinutes >= _nextNewsAt)
                {
                    FireNews();
                    ScheduleNextNews();
                }

                foreach (var s in Symbols)
                {
                    // Trend regime: occasionally flips/strengthens.
                    s.RegimeMinutesLeft -= dt;
                    if (s.RegimeMinutesLeft <= 0)
                    {
                        s.RegimeMinutesLeft = 90 + _rng.NextDouble() * 420;
                        double strength = Gaussian() * 0.9; // in units of daily vol
                        s.TrendDriftPerDay = strength * s.Def.DailyVolatility;
                    }
                    // Volatility clustering: mean-reverting multiplier in [0.45, 3.2].
                    double volShock = Gaussian() * 0.06 * Math.Sqrt(dt);
                    s.VolMultiplier += volShock + (1.0 - s.VolMultiplier) * 0.004 * dt;
                    if (s.VolMultiplier < 0.45) s.VolMultiplier = 0.45;
                    if (s.VolMultiplier > 3.2) s.VolMultiplier = 3.2;

                    double sigmaPerMinute = s.Def.DailyVolatility * s.VolMultiplier / Math.Sqrt(1440.0);
                    double driftPerMinute = s.TrendDriftPerDay / 1440.0;
                    double ret = driftPerMinute * dt + sigmaPerMinute * Math.Sqrt(dt) * Gaussian();
                    s.Mid *= Math.Exp(ret);
                    if (s.Mid <= 0) s.Mid = s.Def.StartPrice * 0.01;

                    // M1 candle aggregation.
                    double bucket = Math.Floor(TimeMinutes);
                    var list = s.M1;
                    Candle last = list.Count > 0 ? list[list.Count - 1] : null;
                    double tickVol = (0.5 + _rng.NextDouble()) * s.VolMultiplier * dt;
                    if (last == null || last.TimeMinutes < bucket)
                    {
                        var c = new Candle(bucket, s.Mid);
                        c.Update(s.Mid, tickVol);
                        list.Add(c);
                        if (list.Count > 6000) list.RemoveRange(0, 1000); // ~4 days of M1
                    }
                    else last.Update(s.Mid, tickVol);
                }
            }
        }

        private void FireNews()
        {
            // 55% market-wide macro, 45% symbol-specific.
            bool macro = _rng.NextDouble() < 0.55;
            int direction = _rng.NextDouble() < 0.5 ? 1 : -1;
            int impact = direction * (1 + _rng.Next(3)); // 1..3
            string headline;
            string affected = "ALL";

            if (macro)
            {
                headline = direction > 0 ? BullHeadlines[_rng.Next(BullHeadlines.Length)]
                                         : BearHeadlines[_rng.Next(BearHeadlines.Length)];
                foreach (var s in Symbols)
                {
                    // Gold/crypto often move against / with risk mood differently.
                    double beta = s.Def.Symbol == "XAUUSD" ? -0.45 : s.Def.Symbol == "BTCUSD" ? 1.25 : 1.0;
                    Shock(s, direction * beta * Math.Abs(impact));
                }
            }
            else
            {
                var s = Symbols[_rng.Next(Symbols.Count)];
                affected = s.Def.Symbol;
                if (s.Def.Symbol == "XAUUSD") headline = direction > 0 ? GoldBull[_rng.Next(GoldBull.Length)] : GoldBear[_rng.Next(GoldBear.Length)];
                else if (s.Def.Symbol == "BTCUSD") headline = direction > 0 ? CryptoBull[_rng.Next(CryptoBull.Length)] : CryptoBear[_rng.Next(CryptoBear.Length)];
                else headline = (direction > 0 ? "Bullish flow lifts " : "Heavy selling hits ") + s.Def.DisplayName;
                Shock(s, direction * Math.Abs(impact) * 1.4);
            }
            PendingNews.Add(new NewsItem(TimeMinutes, affected, headline, impact));
        }

        private void Shock(SymbolState s, double signedImpact)
        {
            double jump = signedImpact * s.Def.DailyVolatility * 0.22 * (0.7 + _rng.NextDouble() * 0.6);
            s.Mid *= Math.Exp(jump);
            s.VolMultiplier = Math.Min(3.2, s.VolMultiplier + Math.Abs(signedImpact) * 0.35);
            s.TrendDriftPerDay += Math.Sign(signedImpact) * s.Def.DailyVolatility * 0.5;
            s.RegimeMinutesLeft = Math.Max(s.RegimeMinutesLeft, 60);
        }

        /// <summary>Force a news shock (used by tests and scripted events).</summary>
        public void ForceNews(string symbol, int impact)
        {
            var s = Get(symbol);
            Shock(s, impact);
            PendingNews.Add(new NewsItem(TimeMinutes, symbol, "Breaking: " + s.Def.DisplayName + (impact >= 0 ? " surges" : " drops"), impact));
        }

        public void OnNewDay()
        {
            foreach (var s in Symbols) s.DayOpen = s.Mid;
        }

        /// <summary>Aggregated candles for a timeframe, most recent last.</summary>
        public List<Candle> GetCandles(string symbol, Timeframe tf, int maxCount)
        {
            var src = Get(symbol).M1;
            int size = (int)tf;
            var result = new List<Candle>();
            Candle current = null;
            double currentBucket = double.NaN;
            foreach (var m in src)
            {
                double bucket = Math.Floor(m.TimeMinutes / size) * size;
                if (current == null || bucket != currentBucket)
                {
                    current = new Candle(bucket, m.Open) { High = m.High, Low = m.Low, Close = m.Close, Volume = m.Volume };
                    currentBucket = bucket;
                    result.Add(current);
                }
                else
                {
                    if (m.High > current.High) current.High = m.High;
                    if (m.Low < current.Low) current.Low = m.Low;
                    current.Close = m.Close;
                    current.Volume += m.Volume;
                }
            }
            if (result.Count > maxCount) result.RemoveRange(0, result.Count - maxCount);
            return result;
        }

        /// <summary>Restore prices from a save; history is re-seeded around the saved price.</summary>
        public void RestorePrices(List<double> mids)
        {
            for (int i = 0; i < Symbols.Count && i < mids.Count; i++)
            {
                if (mids[i] > 0)
                {
                    double ratio = mids[i] / Symbols[i].Mid;
                    Symbols[i].Mid = mids[i];
                    Symbols[i].DayOpen = mids[i];
                    foreach (var c in Symbols[i].M1)
                    { c.Open *= ratio; c.High *= ratio; c.Low *= ratio; c.Close *= ratio; }
                }
            }
        }
    }

    public static class Indicators
    {
        public static double[] Sma(List<Candle> candles, int period)
        {
            var outArr = new double[candles.Count];
            double sum = 0;
            for (int i = 0; i < candles.Count; i++)
            {
                sum += candles[i].Close;
                if (i >= period) sum -= candles[i - period].Close;
                outArr[i] = i >= period - 1 ? sum / period : double.NaN;
            }
            return outArr;
        }

        public static double[] Ema(List<Candle> candles, int period)
        {
            var outArr = new double[candles.Count];
            double k = 2.0 / (period + 1);
            double ema = candles.Count > 0 ? candles[0].Close : 0;
            for (int i = 0; i < candles.Count; i++)
            {
                ema = i == 0 ? candles[0].Close : candles[i].Close * k + ema * (1 - k);
                outArr[i] = i >= period - 1 ? ema : double.NaN;
            }
            return outArr;
        }

        public static double[] Rsi(List<Candle> candles, int period = 14)
        {
            var outArr = new double[candles.Count];
            for (int i = 0; i < outArr.Length; i++) outArr[i] = double.NaN;
            if (candles.Count <= period) return outArr;
            double gain = 0, loss = 0;
            for (int i = 1; i <= period; i++)
            {
                double d = candles[i].Close - candles[i - 1].Close;
                if (d > 0) gain += d; else loss -= d;
            }
            gain /= period; loss /= period;
            outArr[period] = loss == 0 ? 100 : 100 - 100 / (1 + gain / loss);
            for (int i = period + 1; i < candles.Count; i++)
            {
                double d = candles[i].Close - candles[i - 1].Close;
                gain = (gain * (period - 1) + Math.Max(d, 0)) / period;
                loss = (loss * (period - 1) + Math.Max(-d, 0)) / period;
                outArr[i] = loss == 0 ? 100 : 100 - 100 / (1 + gain / loss);
            }
            return outArr;
        }
    }
}
