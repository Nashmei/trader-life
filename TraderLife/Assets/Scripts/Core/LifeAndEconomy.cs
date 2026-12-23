// TRADER LIFE - Life simulation + economy/progression. Pure C#, no UnityEngine.
using System;
using System.Collections.Generic;

namespace TraderLife.Core
{
    public class FoodItem
    {
        public string Id, Name, Emoji;
        public double Price, Satiety, Mood, Energy;
        public FoodItem(string id, string name, string emoji, double price, double satiety, double mood, double energy)
        { Id = id; Name = name; Emoji = emoji; Price = price; Satiety = satiety; Mood = mood; Energy = energy; }
    }

    public class LifeSimulation
    {
        public double Energy = 85;   // 0..100
        public double Satiety = 70;  // 0 = starving, 100 = full
        public double Mood = 65;     // 0..100
        public double SkillXp = 0;   // trading skill from studying
        public int SkillLevel { get { return 1 + (int)Math.Sqrt(SkillXp / 100.0); } }
        public bool Exhausted { get { return Energy <= 1; } }
        public bool Starving { get { return Satiety <= 5; } }

        public static readonly List<FoodItem> Foods = new List<FoodItem>
        {
            new FoodItem("instant_noodles", "Instant Noodles", "🍜", 2,   30, -2, 0),
            new FoodItem("sandwich",        "Sandwich",        "🥪", 6,   45,  2, 2),
            new FoodItem("burger",          "Burger Meal",     "🍔", 12,  65,  6, 3),
            new FoodItem("sushi",           "Sushi Set",       "🍣", 28,  60, 12, 5),
            new FoodItem("steak",           "Steak Dinner",    "🥩", 55,  85, 16, 8),
            new FoodItem("coffee",          "Coffee",          "☕", 4,    5,  3, 18),
            new FoodItem("energy_drink",    "Energy Drink",    "🥤", 5,    3,  1, 26),
            new FoodItem("fruit_bowl",      "Fruit Bowl",      "🍓", 9,   35,  6, 8),
        };

        public static FoodItem GetFood(string id)
        {
            foreach (var f in Foods) if (f.Id == id) return f;
            return null;
        }

        private static double Clamp(double v) { return v < 0 ? 0 : v > 100 ? 100 : v; }

        /// <summary>Decay while awake. moodBonus comes from furniture/clothing.</summary>
        public void TickAwake(double gameMinutes, double moodBonus)
        {
            double h = gameMinutes / 60.0;
            Energy = Clamp(Energy - 4.0 * h);
            Satiety = Clamp(Satiety - 4.6 * h);
            double moodTarget = 55 + moodBonus;
            if (Satiety < 25) moodTarget -= 25;
            if (Energy < 25) moodTarget -= 20;
            Mood = Clamp(Mood + (moodTarget - Mood) * Math.Min(1, 0.08 * h * 4));
        }

        public void Sleep(double hours)
        {
            Energy = Clamp(Energy + 13.0 * hours);
            Satiety = Clamp(Satiety - 2.2 * hours);
            Mood = Clamp(Mood + 3.0 * hours);
        }

        public void Eat(FoodItem food)
        {
            Satiety = Clamp(Satiety + food.Satiety);
            Mood = Clamp(Mood + food.Mood);
            Energy = Clamp(Energy + food.Energy);
        }

        public void WatchTv(double hours, double tvQuality)
        {
            Mood = Clamp(Mood + (6 + tvQuality * 3) * hours);
            Energy = Clamp(Energy - 1.5 * hours);
            Satiety = Clamp(Satiety - 4.6 * hours);
        }

        public void Study(double hours, double deskQuality)
        {
            SkillXp += hours * (22 + deskQuality * 10);
            Energy = Clamp(Energy - 6 * hours);
            Satiety = Clamp(Satiety - 4.6 * hours);
            Mood = Clamp(Mood - 1 * hours);
        }

        public void WorkFreelance(double hours)
        {
            Energy = Clamp(Energy - 7 * hours);
            Satiety = Clamp(Satiety - 4.6 * hours);
            Mood = Clamp(Mood - 2 * hours);
        }

        public void Exercise(double hours)
        {
            Energy = Clamp(Energy - 9 * hours);
            Satiety = Clamp(Satiety - 7 * hours);
            Mood = Clamp(Mood + 9 * hours);
        }

        public void OnTradeResult(double profit)
        {
            if (profit > 0) Mood = Clamp(Mood + Math.Min(12, profit / 40.0 + 2));
            else if (profit < 0) Mood = Clamp(Mood - Math.Min(14, -profit / 35.0 + 2));
        }
    }

    // ---------------------------------------------------------------- economy

    public class ShopItem
    {
        public string Id, Name, Description, Category; // PC, Monitor, Furniture, Room, Clothing, Phone
        public double Price;
        public int Tier;
        public string RequiresId; // prerequisite upgrade id, or null
        public ShopItem(string id, string name, string desc, string cat, double price, int tier, string requires = null)
        { Id = id; Name = name; Description = desc; Category = cat; Price = price; Tier = tier; RequiresId = requires; }
    }

    [Serializable]
    public class LedgerEntry
    {
        public double TimeMinutes; // session clock minutes (day*1440+minute)
        public string Label;
        public double Amount; // + income, - expense
        public LedgerEntry() { }
        public LedgerEntry(double t, string label, double amount) { TimeMinutes = t; Label = label; Amount = amount; }
    }

    [Serializable]
    public class GameMessage
    {
        public double TimeMinutes;
        public string Title, Body, Kind; // News, Trade, Bill, System, Life
        public GameMessage() { }
        public GameMessage(double t, string title, string body, string kind)
        { TimeMinutes = t; Title = title; Body = body; Kind = kind; }
    }

    public class Economy
    {
        public double Cash;
        public double Bank;
        public readonly List<string> OwnedUpgrades = new List<string>();
        public readonly Dictionary<string, int> FoodInventory = new Dictionary<string, int>();
        public readonly List<LedgerEntry> Ledger = new List<LedgerEntry>();

        public static readonly List<ShopItem> Catalog = new List<ShopItem>
        {
            new ShopItem("pc2", "Gaming PC", "Unlocks Pro Terminal indicators (SMA/EMA/RSI) + trendline drawing", "PC", 650, 2),
            new ShopItem("pc3", "Pro Workstation", "Faster fills: near-zero slippage, unlocks depth panel", "PC", 2400, 3, "pc2"),
            new ShopItem("monitor2", "Second Monitor", "Watchlist panel + 2 charts side by side in Pro Terminal", "Monitor", 220, 2),
            new ShopItem("monitor3", "Triple Monitor Setup", "Full trading desk: 3 charts + positions wall", "Monitor", 700, 3, "monitor2"),
            new ShopItem("bed2", "Comfy Bed", "Sleep restores +35% energy", "Furniture", 350, 2),
            new ShopItem("chair2", "Ergonomic Chair", "Study/work drains less energy", "Furniture", 280, 2),
            new ShopItem("desk2", "Standing Desk", "Study XP +50%", "Furniture", 420, 2),
            new ShopItem("tv2", "55\" 4K TV", "Watching TV boosts mood much more", "Furniture", 800, 2),
            new ShopItem("fridge2", "Smart Fridge", "Food gives +20% satiety", "Furniture", 550, 2),
            new ShopItem("plant", "Monstera Plant", "+5 mood baseline", "Furniture", 45, 1),
            new ShopItem("poster", "Bull Market Poster", "+4 mood baseline, looks rich", "Furniture", 60, 1),
            new ShopItem("rug2", "Persian Rug", "+6 mood baseline", "Furniture", 300, 2),
            new ShopItem("clothes2", "Designer Outfit", "+8 mood baseline", "Clothing", 400, 2),
            new ShopItem("clothes3", "Luxury Suit + Watch", "+14 mood baseline, tycoon look", "Clothing", 3500, 3, "clothes2"),
            new ShopItem("phone2", "Flagship Phone", "Price alerts + faster banking (no fees)", "Phone", 900, 2),
            new ShopItem("room2", "City Apartment", "Bigger room, skyline view. Rent $60/day", "Room", 5000, 2),
            new ShopItem("room3", "Penthouse", "Top-floor luxury. Rent $180/day", "Room", 40000, 3, "room2"),
        };

        public static ShopItem GetItem(string id)
        {
            foreach (var i in Catalog) if (i.Id == id) return i;
            return null;
        }

        public bool Owns(string id) { return OwnedUpgrades.Contains(id); }

        // Derived capability flags used by UI / simulation.
        public int PcTier { get { return Owns("pc3") ? 3 : Owns("pc2") ? 2 : 1; } }
        public int MonitorCount { get { return Owns("monitor3") ? 3 : Owns("monitor2") ? 2 : 1; } }
        public int RoomTier { get { return Owns("room3") ? 3 : Owns("room2") ? 2 : 1; } }
        public bool ProIndicatorsUnlocked { get { return PcTier >= 2; } }
        public bool DrawingUnlocked { get { return PcTier >= 2; } }
        public double DailyRent { get { return RoomTier == 3 ? 180 : RoomTier == 2 ? 60 : 22; } }
        public double MoodBonus
        {
            get
            {
                double b = 0;
                if (Owns("plant")) b += 5;
                if (Owns("poster")) b += 4;
                if (Owns("rug2")) b += 6;
                if (Owns("clothes2")) b += 8;
                if (Owns("clothes3")) b += 14;
                if (RoomTier == 2) b += 6;
                if (RoomTier == 3) b += 14;
                return b;
            }
        }
        public double AssetsValue
        {
            get
            {
                double v = 0;
                foreach (var id in OwnedUpgrades) { var it = GetItem(id); if (it != null) v += it.Price * 0.7; }
                return v;
            }
        }

        public void AddLedger(double time, string label, double amount)
        {
            Ledger.Add(new LedgerEntry(time, label, amount));
            if (Ledger.Count > 300) Ledger.RemoveRange(0, Ledger.Count - 300);
        }

        /// <summary>Pay from bank first, then cash. Returns false if insufficient.</summary>
        public bool Pay(double amount, double time, string label)
        {
            if (amount <= 0) return true;
            if (Bank + Cash < amount) return false;
            double fromBank = Math.Min(Bank, amount);
            Bank -= fromBank;
            Cash -= (amount - fromBank);
            AddLedger(time, label, -amount);
            return true;
        }

        public void Receive(double amount, double time, string label, bool toBank = true)
        {
            if (toBank) Bank += amount; else Cash += amount;
            AddLedger(time, label, amount);
        }

        public bool BuyUpgrade(string id, double time, out string error)
        {
            error = null;
            var item = GetItem(id);
            if (item == null) { error = "Unknown item"; return false; }
            if (Owns(id)) { error = "Already owned"; return false; }
            if (item.RequiresId != null && !Owns(item.RequiresId))
            { error = "Requires " + GetItem(item.RequiresId).Name + " first"; return false; }
            if (!Pay(item.Price, time, "Bought " + item.Name))
            { error = "Not enough money ($" + item.Price.ToString("F0") + ")"; return false; }
            OwnedUpgrades.Add(id);
            return true;
        }

        public bool BuyFood(string foodId, int qty, double time, out string error)
        {
            error = null;
            var food = LifeSimulation.GetFood(foodId);
            if (food == null) { error = "Unknown food"; return false; }
            if (!Pay(food.Price * qty, time, "Groceries: " + food.Name + " x" + qty))
            { error = "Not enough money"; return false; }
            int cur; FoodInventory.TryGetValue(foodId, out cur);
            FoodInventory[foodId] = cur + qty;
            return true;
        }

        public int FoodCount(string foodId)
        {
            int c; return FoodInventory.TryGetValue(foodId, out c) ? c : 0;
        }

        public bool ConsumeFood(string foodId)
        {
            int c = FoodCount(foodId);
            if (c <= 0) return false;
            FoodInventory[foodId] = c - 1;
            return true;
        }

        public double NetWorth(double tradingEquity)
        {
            return Cash + Bank + tradingEquity + AssetsValue;
        }

        public static string WealthRank(double netWorth)
        {
            if (netWorth < 1000) return "Broke Beginner";
            if (netWorth < 5000) return "Retail Trader";
            if (netWorth < 20000) return "Consistent Trader";
            if (netWorth < 75000) return "Pro Trader";
            if (netWorth < 250000) return "Fund Manager";
            if (netWorth < 1000000) return "Market Whale";
            return "Trading Tycoon";
        }
    }
}
