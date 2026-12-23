// TRADER LIFE - Game session orchestration + save DTOs. Pure C#, no UnityEngine.
// Unity layer serializes GameStateDto with JsonUtility; tests use System.Text.Json.
using System;
using System.Collections.Generic;

namespace TraderLife.Core
{
    [Serializable]
    public class FoodStockDto { public string FoodId; public int Count; }

    [Serializable]
    public class GameStateDto
    {
        public int Version = 1;
        public int Day = 1;
        public double MinuteOfDay = 8 * 60;
        public double Cash, Bank, TradingBalance;
        public double Energy, Satiety, Mood, SkillXp;
        public List<Position> Positions = new List<Position>();
        public List<PendingOrder> Pending = new List<PendingOrder>();
        public List<TradeRecord> History = new List<TradeRecord>();
        public List<string> OwnedUpgrades = new List<string>();
        public List<FoodStockDto> Food = new List<FoodStockDto>();
        public List<LedgerEntry> Ledger = new List<LedgerEntry>();
        public List<GameMessage> Messages = new List<GameMessage>();
        public List<double> SymbolMids = new List<double>();
        public double TotalRealizedProfit;
        public int TotalTrades, WinningTrades, NextTradeId = 1;
        public double BestNetWorth;
    }

    public class GameSession
    {
        public MarketSimulator Market;
        public TradingEngine Trading;
        public LifeSimulation Life = new LifeSimulation();
        public Economy Economy = new Economy();
        public readonly List<GameMessage> Messages = new List<GameMessage>();
        public readonly List<string> Toasts = new List<string>(); // drained by UI

        public int Day = 1;
        public double MinuteOfDay = 8 * 60; // start Day 1, 08:00
        public double SpeedMultiplier = 1.0;
        public const double GameMinutesPerRealSecond = 1.0; // 1 real sec = 1 game min at 1x
        public double BestNetWorth;

        public double ClockMinutes { get { return (Day - 1) * 1440.0 + MinuteOfDay; } }
        public string ClockText
        {
            get
            {
                int h = (int)MinuteOfDay / 60, m = (int)MinuteOfDay % 60;
                return "Day " + Day + "  " + h.ToString("D2") + ":" + m.ToString("D2");
            }
        }
        public double NetWorth { get { return Economy.NetWorth(Trading.Equity(Market)); } }
        public string Rank { get { return Economy.WealthRank(NetWorth); } }

        public GameSession(int seed = 0)
        {
            Market = new MarketSimulator(seed);
            Trading = new TradingEngine(500, seed); // $500 already in trading account
            Economy.Cash = 120;
            Economy.Bank = 380;
            Economy.FoodInventory["instant_noodles"] = 3;
            Economy.FoodInventory["coffee"] = 2;
            Economy.AddLedger(ClockMinutes, "Starting bank balance", 380);
            AddMessage("Welcome to TRADER LIFE", "You have $500 in your trading account, $380 in the bank and $120 cash. Tap the computer to trade, phone for banking/shopping, bed to sleep. Goal: become a Trading Tycoon.", "System");
        }

        public void AddMessage(string title, string body, string kind)
        {
            Messages.Insert(0, new GameMessage(ClockMinutes, title, body, kind));
            if (Messages.Count > 120) Messages.RemoveRange(120, Messages.Count - 120);
        }

        private void Toast(string text) { Toasts.Add(text); }

        /// <summary>Advance by real seconds (called every frame by Unity).</summary>
        public void AdvanceRealTime(double realSeconds)
        {
            AdvanceGameMinutes(realSeconds * GameMinutesPerRealSecond * SpeedMultiplier, awake: true);
        }

        /// <summary>Core time step. awake=false while sleeping (no energy decay).</summary>
        public void AdvanceGameMinutes(double minutes, bool awake)
        {
            double remaining = minutes;
            while (remaining > 0)
            {
                double dt = Math.Min(remaining, 1.0);
                remaining -= dt;

                Market.Step(dt);
                Trading.Update(Market);
                DrainEvents();

                if (awake) Life.TickAwake(dt, Economy.MoodBonus);

                MinuteOfDay += dt;
                if (MinuteOfDay >= 1440)
                {
                    MinuteOfDay -= 1440;
                    Day++;
                    OnNewDay();
                }
            }
            double nw = NetWorth;
            if (nw > BestNetWorth) BestNetWorth = nw;
        }

        private void DrainEvents()
        {
            foreach (var news in Market.PendingNews)
            {
                AddMessage("📰 " + (news.Symbol == "ALL" ? "Market News" : news.Symbol + " News"), news.Headline, "News");
                Toast("📰 " + news.Headline);
            }
            Market.PendingNews.Clear();

            foreach (var ev in Trading.Events)
            {
                AddMessage(ev.Kind, ev.Message, "Trade");
                Toast(ev.Message);
                if (ev.Kind == "Closed") Life.OnTradeResult(ev.Profit);
            }
            Trading.Events.Clear();
        }

        private void OnNewDay()
        {
            Market.OnNewDay();
            double rent = Economy.DailyRent;
            double bills = 6 + Economy.RoomTier * 4; // utilities/internet
            bool paidRent = Economy.Pay(rent, ClockMinutes, "Rent (Day " + Day + ")");
            bool paidBills = Economy.Pay(bills, ClockMinutes, "Bills: utilities + internet");
            if (paidRent && paidBills)
                AddMessage("Daily expenses", "Rent $" + rent.ToString("F0") + " + bills $" + bills.ToString("F0") + " paid.", "Bill");
            else
            {
                Life.Mood = Math.Max(0, Life.Mood - 15);
                AddMessage("⚠️ Unpaid bills!", "You could not cover rent/bills today. Earn money (trade or freelance work at the desk) before it gets worse.", "Bill");
                Toast("⚠️ Unpaid rent/bills!");
            }
            // Small daily bank interest on savings.
            if (Economy.Bank > 0)
            {
                double interest = Economy.Bank * 0.0004;
                if (interest >= 0.01) Economy.Receive(interest, ClockMinutes, "Bank interest");
            }
        }

        // ------------------------------------------------------------ actions

        public string Sleep(double hours)
        {
            double energyBefore = Life.Energy;
            double bonus = Economy.Owns("bed2") ? 1.35 : 1.0;
            AdvanceGameMinutes(hours * 60, awake: false);
            Life.Sleep(hours * bonus);
            string msg = "Slept " + hours.ToString("F0") + "h. Energy " + energyBefore.ToString("F0") + " → " + Life.Energy.ToString("F0") + ".";
            AddMessage("Sleep", msg, "Life");
            return msg;
        }

        public string Eat(string foodId)
        {
            var food = LifeSimulation.GetFood(foodId);
            if (food == null) return "Unknown food";
            if (!Economy.ConsumeFood(foodId)) return "No " + food.Name + " in the fridge. Buy groceries on your phone.";
            if (Economy.Owns("fridge2")) food = new FoodItem(food.Id, food.Name, food.Emoji, food.Price, food.Satiety * 1.2, food.Mood, food.Energy);
            Life.Eat(food);
            AdvanceGameMinutes(20, awake: true);
            string msg = "Ate " + food.Emoji + " " + food.Name + ". Satiety " + Life.Satiety.ToString("F0") + "%.";
            AddMessage("Food", msg, "Life");
            return msg;
        }

        public string WatchTv(double hours)
        {
            double quality = Economy.Owns("tv2") ? 2 : 1;
            AdvanceGameMinutes(hours * 60, awake: true);
            Life.WatchTv(0, quality); // mood applied below without double decay
            Life.Mood = Math.Min(100, Life.Mood + (6 + quality * 3) * hours);
            return "Watched TV " + hours.ToString("F0") + "h. Mood " + Life.Mood.ToString("F0") + "%.";
        }

        public string Study(double hours)
        {
            double desk = Economy.Owns("desk2") ? 1 : 0;
            int levelBefore = Life.SkillLevel;
            AdvanceGameMinutes(hours * 60, awake: true);
            Life.Study(hours, desk);
            if (Economy.Owns("chair2")) Life.Energy = Math.Min(100, Life.Energy + 2 * hours);
            string msg = "Studied charts " + hours.ToString("F0") + "h. Skill Lv." + Life.SkillLevel + (Life.SkillLevel > levelBefore ? " (LEVEL UP!)" : "");
            AddMessage("Study", msg, "Life");
            return msg;
        }

        public string FreelanceWork(double hours)
        {
            double pay = hours * (14 + Life.SkillLevel * 3);
            AdvanceGameMinutes(hours * 60, awake: true);
            Life.WorkFreelance(hours);
            if (Economy.Owns("chair2")) Life.Energy = Math.Min(100, Life.Energy + 2 * hours);
            Economy.Receive(pay, ClockMinutes, "Freelance work (" + hours.ToString("F0") + "h)");
            string msg = "Freelance work paid $" + pay.ToString("F0") + " into your bank.";
            AddMessage("Work", msg, "Life");
            return msg;
        }

        public string Exercise(double hours)
        {
            AdvanceGameMinutes(hours * 60, awake: true);
            Life.Exercise(hours);
            return "Worked out. Mood " + Life.Mood.ToString("F0") + "%, energy " + Life.Energy.ToString("F0") + "%.";
        }

        // ------------------------------------------------------------ banking

        public string BankToTrading(double amount)
        {
            if (amount <= 0) return "Enter an amount";
            if (Economy.Bank < amount) return "Not enough in bank";
            Economy.Bank -= amount;
            Trading.Deposit(amount);
            Economy.AddLedger(ClockMinutes, "Deposit to trading account", -amount);
            return "Deposited $" + amount.ToString("F2") + " to trading account.";
        }

        public string TradingToBank(double amount)
        {
            if (amount <= 0) return "Enter an amount";
            if (!Trading.Withdraw(amount, Market)) return "Cannot withdraw (check free margin / balance)";
            Economy.Receive(amount, ClockMinutes, "Withdrawal from trading account");
            return "Withdrew $" + amount.ToString("F2") + " to bank.";
        }

        public string CashToBank(double amount)
        {
            if (amount <= 0 || Economy.Cash < amount) return "Not enough cash";
            Economy.Cash -= amount; Economy.Bank += amount;
            Economy.AddLedger(ClockMinutes, "Cash deposit", 0);
            return "Deposited $" + amount.ToString("F2") + " cash to bank.";
        }

        public string BankToCash(double amount)
        {
            if (amount <= 0 || Economy.Bank < amount) return "Not enough in bank";
            Economy.Bank -= amount; Economy.Cash += amount;
            return "Withdrew $" + amount.ToString("F2") + " cash.";
        }

        // ------------------------------------------------------------ save/load

        public GameStateDto ExportState()
        {
            var dto = new GameStateDto
            {
                Version = 1, Day = Day, MinuteOfDay = MinuteOfDay,
                Cash = Economy.Cash, Bank = Economy.Bank, TradingBalance = Trading.Balance,
                Energy = Life.Energy, Satiety = Life.Satiety, Mood = Life.Mood, SkillXp = Life.SkillXp,
                Positions = new List<Position>(Trading.Positions),
                Pending = new List<PendingOrder>(Trading.Pending),
                History = new List<TradeRecord>(Trading.History),
                OwnedUpgrades = new List<string>(Economy.OwnedUpgrades),
                Ledger = new List<LedgerEntry>(Economy.Ledger),
                Messages = new List<GameMessage>(Messages),
                TotalRealizedProfit = Trading.TotalRealizedProfit,
                TotalTrades = Trading.TotalTrades, WinningTrades = Trading.WinningTrades,
                NextTradeId = Trading.NextId, BestNetWorth = BestNetWorth
            };
            foreach (var kv in Economy.FoodInventory)
                dto.Food.Add(new FoodStockDto { FoodId = kv.Key, Count = kv.Value });
            foreach (var s in Market.Symbols) dto.SymbolMids.Add(s.Mid);
            return dto;
        }

        public void ImportState(GameStateDto dto)
        {
            if (dto == null) return;
            Day = Math.Max(1, dto.Day);
            MinuteOfDay = dto.MinuteOfDay;
            Economy.Cash = dto.Cash; Economy.Bank = dto.Bank;
            Trading.Balance = dto.TradingBalance;
            Life.Energy = dto.Energy; Life.Satiety = dto.Satiety; Life.Mood = dto.Mood; Life.SkillXp = dto.SkillXp;
            Trading.Positions.Clear(); if (dto.Positions != null) Trading.Positions.AddRange(dto.Positions);
            Trading.Pending.Clear(); if (dto.Pending != null) Trading.Pending.AddRange(dto.Pending);
            Trading.History.Clear(); if (dto.History != null) Trading.History.AddRange(dto.History);
            Trading.TotalRealizedProfit = dto.TotalRealizedProfit;
            Trading.TotalTrades = dto.TotalTrades; Trading.WinningTrades = dto.WinningTrades;
            Trading.NextId = Math.Max(1, dto.NextTradeId);
            Economy.OwnedUpgrades.Clear(); if (dto.OwnedUpgrades != null) Economy.OwnedUpgrades.AddRange(dto.OwnedUpgrades);
            Economy.FoodInventory.Clear();
            if (dto.Food != null) foreach (var f in dto.Food) Economy.FoodInventory[f.FoodId] = f.Count;
            Economy.Ledger.Clear(); if (dto.Ledger != null) Economy.Ledger.AddRange(dto.Ledger);
            Messages.Clear(); if (dto.Messages != null) Messages.AddRange(dto.Messages);
            BestNetWorth = dto.BestNetWorth;
            if (dto.SymbolMids != null && dto.SymbolMids.Count > 0) Market.RestorePrices(dto.SymbolMids);
            ApplyUpgradeEffects();
        }

        /// <summary>Re-apply passive upgrade effects (slippage etc.).</summary>
        public void ApplyUpgradeEffects()
        {
            Trading.SlippageFactor = Economy.PcTier >= 3 ? 0.02 : Economy.PcTier == 2 ? 0.08 : 0.15;
        }
    }
}
