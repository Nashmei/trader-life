// TRADER LIFE - Core trading engine. Pure C#, no UnityEngine dependency.
// Market/pending orders, SL/TP, spread + slippage, margin, stop-out,
// floating/realized P/L and full trade history.
using System;
using System.Collections.Generic;

namespace TraderLife.Core
{
    public enum Side { Buy = 1, Sell = -1 }
    public enum PendingType { BuyLimit, SellLimit, BuyStop, SellStop }

    [Serializable]
    public class Position
    {
        public int Id;
        public string Symbol;
        public int Direction; // +1 buy, -1 sell
        public double Lots;
        public double EntryPrice;
        public double StopLoss;   // 0 = none
        public double TakeProfit; // 0 = none
        public double OpenTimeMinutes;
        public double MarginUsed;
        public bool IsBuy { get { return Direction > 0; } }
    }

    [Serializable]
    public class PendingOrder
    {
        public int Id;
        public string Symbol;
        public int Type; // PendingType
        public double Lots;
        public double Price;
        public double StopLoss, TakeProfit;
        public double PlacedTimeMinutes;
        public PendingType OrderType { get { return (PendingType)Type; } }
        public bool IsBuy { get { return OrderType == PendingType.BuyLimit || OrderType == PendingType.BuyStop; } }
    }

    [Serializable]
    public class TradeRecord
    {
        public int Id;
        public string Symbol;
        public int Direction;
        public double Lots, EntryPrice, ExitPrice, Profit;
        public double OpenTimeMinutes, CloseTimeMinutes;
        public string CloseReason; // Manual / StopLoss / TakeProfit / StopOut
    }

    public class TradeEvent
    {
        public string Kind; // Opened, Closed, PendingFilled, PendingCancelled, StopOut, MarginWarning
        public string Message;
        public double Profit;
        public TradeEvent(string kind, string msg, double profit = 0) { Kind = kind; Message = msg; Profit = profit; }
    }

    public class TradingEngine
    {
        public double Balance;
        public double Leverage = 100.0;
        public double StopOutLevel = 0.5; // liquidate when equity <= 50% of used margin
        public double SlippageFactor = 0.15; // fraction of spread, random direction against trader
        public readonly List<Position> Positions = new List<Position>();
        public readonly List<PendingOrder> Pending = new List<PendingOrder>();
        public readonly List<TradeRecord> History = new List<TradeRecord>();
        public readonly List<TradeEvent> Events = new List<TradeEvent>();
        public double TotalRealizedProfit;
        public int TotalTrades, WinningTrades;
        private int _nextId = 1;
        private readonly Random _rng;
        private bool _marginWarned;

        public TradingEngine(double startingBalance, int seed = 0)
        {
            Balance = startingBalance;
            _rng = seed == 0 ? new Random() : new Random(seed + 7919);
        }

        public double FloatingProfit(MarketSimulator market)
        {
            double sum = 0;
            foreach (var p in Positions) sum += ProfitOf(p, market);
            return sum;
        }

        public double ProfitOf(Position p, MarketSimulator market)
        {
            var s = market.Get(p.Symbol);
            double exit = p.IsBuy ? s.Bid : s.Ask;
            return (exit - p.EntryPrice) * p.Direction * p.Lots * s.Def.ContractSize;
        }

        public double UsedMargin { get { double m = 0; foreach (var p in Positions) m += p.MarginUsed; return m; } }
        public double Equity(MarketSimulator market) { return Balance + FloatingProfit(market); }
        public double FreeMargin(MarketSimulator market) { return Equity(market) - UsedMargin; }
        public double MarginLevel(MarketSimulator market)
        {
            double used = UsedMargin;
            return used <= 0 ? double.PositiveInfinity : Equity(market) / used * 100.0;
        }

        public double RequiredMargin(SymbolState s, double lots)
        {
            return s.Mid * lots * s.Def.ContractSize / Leverage;
        }

        private double ApplySlippage(SymbolState s, bool isBuy)
        {
            double slip = s.Spread * SlippageFactor * _rng.NextDouble();
            return isBuy ? slip : -slip; // always slightly against the trader
        }

        /// <summary>Open a market position. Returns the position, or null + error.</summary>
        public Position OpenMarket(MarketSimulator market, string symbol, Side side, double lots,
                                   double stopLoss, double takeProfit, out string error)
        {
            error = null;
            var s = market.Get(symbol);
            lots = ClampLots(s.Def, lots);
            double margin = RequiredMargin(s, lots);
            if (margin > FreeMargin(market))
            { error = "Not enough free margin (need $" + margin.ToString("F2") + ")"; return null; }

            bool isBuy = side == Side.Buy;
            double entry = (isBuy ? s.Ask : s.Bid) + ApplySlippage(s, isBuy);
            if (!ValidateSlTp(isBuy, entry, stopLoss, takeProfit, out error)) return null;

            var p = new Position
            {
                Id = _nextId++, Symbol = symbol, Direction = isBuy ? 1 : -1, Lots = lots,
                EntryPrice = entry, StopLoss = stopLoss, TakeProfit = takeProfit,
                OpenTimeMinutes = market.TimeMinutes, MarginUsed = margin
            };
            Positions.Add(p);
            Events.Add(new TradeEvent("Opened",
                (isBuy ? "BUY " : "SELL ") + lots.ToString("F2") + " " + symbol + " @ " + Fmt(s, entry)));
            return p;
        }

        public PendingOrder PlacePending(MarketSimulator market, string symbol, PendingType type, double lots,
                                         double price, double stopLoss, double takeProfit, out string error)
        {
            error = null;
            var s = market.Get(symbol);
            lots = ClampLots(s.Def, lots);
            if (price <= 0) { error = "Invalid price"; return null; }
            switch (type)
            {
                case PendingType.BuyLimit: if (price >= s.Ask) { error = "Buy Limit must be below current Ask"; return null; } break;
                case PendingType.SellLimit: if (price <= s.Bid) { error = "Sell Limit must be above current Bid"; return null; } break;
                case PendingType.BuyStop: if (price <= s.Ask) { error = "Buy Stop must be above current Ask"; return null; } break;
                case PendingType.SellStop: if (price >= s.Bid) { error = "Sell Stop must be below current Bid"; return null; } break;
            }
            bool isBuy = type == PendingType.BuyLimit || type == PendingType.BuyStop;
            if (!ValidateSlTp(isBuy, price, stopLoss, takeProfit, out error)) return null;
            var o = new PendingOrder
            {
                Id = _nextId++, Symbol = symbol, Type = (int)type, Lots = lots, Price = price,
                StopLoss = stopLoss, TakeProfit = takeProfit, PlacedTimeMinutes = market.TimeMinutes
            };
            Pending.Add(o);
            Events.Add(new TradeEvent("PendingPlaced", type + " " + lots.ToString("F2") + " " + symbol + " @ " + Fmt(s, price)));
            return o;
        }

        public bool CancelPending(int id)
        {
            for (int i = 0; i < Pending.Count; i++)
                if (Pending[i].Id == id) { Pending.RemoveAt(i); return true; }
            return false;
        }

        public bool ModifySlTp(int positionId, double stopLoss, double takeProfit, out string error)
        {
            error = null;
            foreach (var p in Positions)
                if (p.Id == positionId)
                {
                    if (!ValidateSlTp(p.IsBuy, p.EntryPrice, stopLoss, takeProfit, out error)) return false;
                    p.StopLoss = stopLoss; p.TakeProfit = takeProfit;
                    return true;
                }
            error = "Position not found";
            return false;
        }

        private bool ValidateSlTp(bool isBuy, double entry, double sl, double tp, out string error)
        {
            error = null;
            if (sl > 0 && isBuy && sl >= entry) { error = "Stop Loss must be below entry for a Buy"; return false; }
            if (sl > 0 && !isBuy && sl <= entry) { error = "Stop Loss must be above entry for a Sell"; return false; }
            if (tp > 0 && isBuy && tp <= entry) { error = "Take Profit must be above entry for a Buy"; return false; }
            if (tp > 0 && !isBuy && tp >= entry) { error = "Take Profit must be below entry for a Sell"; return false; }
            return true;
        }

        private double ClampLots(SymbolDef def, double lots)
        {
            lots = Math.Round(lots / def.LotStep) * def.LotStep;
            if (lots < def.MinLot) lots = def.MinLot;
            if (lots > def.MaxLot) lots = def.MaxLot;
            return Math.Round(lots, 2);
        }

        /// <summary>Close at market. Returns realized profit, or NaN if not found.</summary>
        public double ClosePosition(MarketSimulator market, int id, string reason = "Manual")
        {
            for (int i = 0; i < Positions.Count; i++)
            {
                var p = Positions[i];
                if (p.Id != id) continue;
                var s = market.Get(p.Symbol);
                double exit = p.IsBuy ? s.Bid : s.Ask;
                double profit = (exit - p.EntryPrice) * p.Direction * p.Lots * s.Def.ContractSize;
                Balance += profit;
                TotalRealizedProfit += profit;
                TotalTrades++;
                if (profit > 0) WinningTrades++;
                History.Add(new TradeRecord
                {
                    Id = p.Id, Symbol = p.Symbol, Direction = p.Direction, Lots = p.Lots,
                    EntryPrice = p.EntryPrice, ExitPrice = exit, Profit = profit,
                    OpenTimeMinutes = p.OpenTimeMinutes, CloseTimeMinutes = market.TimeMinutes,
                    CloseReason = reason
                });
                if (History.Count > 500) History.RemoveRange(0, History.Count - 500);
                Positions.RemoveAt(i);
                Events.Add(new TradeEvent("Closed",
                    "Closed " + p.Symbol + " " + (profit >= 0 ? "+" : "") + "$" + profit.ToString("F2") + " (" + reason + ")", profit));
                return profit;
            }
            return double.NaN;
        }

        /// <summary>Per-tick checks: pending fills, SL/TP, margin call / stop-out.</summary>
        public void Update(MarketSimulator market)
        {
            // Pending fills
            for (int i = Pending.Count - 1; i >= 0; i--)
            {
                var o = Pending[i];
                var s = market.Get(o.Symbol);
                bool triggered =
                    (o.OrderType == PendingType.BuyLimit && s.Ask <= o.Price) ||
                    (o.OrderType == PendingType.SellLimit && s.Bid >= o.Price) ||
                    (o.OrderType == PendingType.BuyStop && s.Ask >= o.Price) ||
                    (o.OrderType == PendingType.SellStop && s.Bid <= o.Price);
                if (!triggered) continue;
                Pending.RemoveAt(i);
                string err;
                var pos = OpenMarket(market, o.Symbol, o.IsBuy ? Side.Buy : Side.Sell, o.Lots, o.StopLoss, o.TakeProfit, out err);
                if (pos != null)
                    Events.Add(new TradeEvent("PendingFilled", o.OrderType + " filled: " + o.Symbol + " @ " + Fmt(s, pos.EntryPrice)));
                else
                    Events.Add(new TradeEvent("PendingCancelled", o.OrderType + " " + o.Symbol + " cancelled: " + err));
            }

            // SL / TP
            for (int i = Positions.Count - 1; i >= 0; i--)
            {
                var p = Positions[i];
                var s = market.Get(p.Symbol);
                string reason = null;
                if (p.IsBuy)
                {
                    if (p.StopLoss > 0 && s.Bid <= p.StopLoss) reason = "StopLoss";
                    else if (p.TakeProfit > 0 && s.Bid >= p.TakeProfit) reason = "TakeProfit";
                }
                else
                {
                    if (p.StopLoss > 0 && s.Ask >= p.StopLoss) reason = "StopLoss";
                    else if (p.TakeProfit > 0 && s.Ask <= p.TakeProfit) reason = "TakeProfit";
                }
                if (reason != null) ClosePosition(market, p.Id, reason);
            }

            // Margin warning + stop-out
            if (Positions.Count > 0)
            {
                double level = MarginLevel(market);
                if (level < 120 && !_marginWarned)
                {
                    _marginWarned = true;
                    Events.Add(new TradeEvent("MarginWarning", "Margin level low: " + level.ToString("F0") + "%"));
                }
                if (level > 200) _marginWarned = false;

                if (Equity(market) <= UsedMargin * StopOutLevel)
                {
                    // Liquidate worst position first until margin is healthy or none left.
                    while (Positions.Count > 0 && Equity(market) <= UsedMargin * StopOutLevel)
                    {
                        Position worst = null; double worstProfit = double.MaxValue;
                        foreach (var p in Positions)
                        {
                            double pr = ProfitOf(p, market);
                            if (pr < worstProfit) { worstProfit = pr; worst = p; }
                        }
                        Events.Add(new TradeEvent("StopOut", "STOP OUT: liquidating " + worst.Symbol, worstProfit));
                        ClosePosition(market, worst.Id, "StopOut");
                    }
                    if (Balance < 0) Balance = 0; // negative balance protection
                }
            }
        }

        public bool Deposit(double amount)
        {
            if (amount <= 0) return false;
            Balance += amount;
            return true;
        }

        public bool Withdraw(double amount, MarketSimulator market)
        {
            if (amount <= 0 || amount > FreeMargin(market) || amount > Balance) return false;
            Balance -= amount;
            return true;
        }

        public double WinRate { get { return TotalTrades == 0 ? 0 : (double)WinningTrades / TotalTrades * 100.0; } }

        public static string Fmt(SymbolState s, double price)
        {
            return price.ToString("F" + s.Def.Digits);
        }

        // ---- Save / load support ----
        public int NextId { get { return _nextId; } set { _nextId = value; } }
    }
}
