// TRADER LIFE - Smartphone: banking, shopping (food + upgrades),
// messages/notifications feed, expenses ledger.
using System;
using TraderLife.Core;
using UnityEngine;
using UnityEngine.UI;

namespace TraderLife.UI
{
    public class PhonePanel : MonoBehaviour
    {
        private GameManager _gm;
        private GameObject _root;
        private string _tab = "Bank";
        private string _shopCategory = "Food";
        private RectTransform _content;
        private Text _header;
        private InputField _amount;

        public bool IsOpen { get { return _root != null && _root.activeSelf; } }

        public void Build(GameManager gm, Transform parent)
        {
            _gm = gm;
            // Phone-shaped panel anchored right, like holding a phone.
            _root = UiFactory.Panel(parent, "PhonePanel", new Color(0.08f, 0.09f, 0.13f, 0.98f));
            UiFactory.Place(UiFactory.Rect(_root), 0.56f, 0.03f, 0.985f, 0.97f);
            _root.SetActive(false);

            _header = UiFactory.Label(_root.transform, "📱 Phone", 32, Theme.TextMain, TextAnchor.MiddleLeft, true);
            UiFactory.Place(UiFactory.Rect(_header.gameObject), 0, 1, 0.7f, 1, 22, -62, 0, 8);
            var close = UiFactory.Btn(_root.transform, "✕", Theme.Red, Hide, 28);
            UiFactory.Place(UiFactory.Rect(close.gameObject), 0.86f, 1, 1f, 1, 0, -62, 14, 10);

            string[] tabs = { "Bank", "Shop", "Messages", "Ledger" };
            for (int i = 0; i < tabs.Length; i++)
            {
                string tab = tabs[i];
                var b = UiFactory.Btn(_root.transform, tab, Theme.PanelLight, () => { _tab = tab; Refresh(); }, 23);
                UiFactory.Place(UiFactory.Rect(b.gameObject), 0.02f + i * 0.245f, 0.875f, 0.02f + (i + 1) * 0.245f - 0.012f, 0.935f);
            }

            var scroll = UiFactory.ScrollList(_root.transform, 8);
            UiFactory.Place(UiFactory.Rect(scroll.parent.parent.gameObject), 0.02f, 0.02f, 0.98f, 0.865f);
            _content = scroll;
        }

        public void Show(string tab = null)
        {
            if (tab != null) _tab = tab;
            _root.SetActive(true);
            Refresh();
        }

        public void Hide() { _root.SetActive(false); }

        private GameSession S { get { return _gm.Session; } }

        public void Refresh()
        {
            if (!IsOpen) return;
            _header.text = "📱 " + _tab + "   " + S.ClockText;
            UiFactory.ClearChildren(_content);
            if (_tab == "Bank") BuildBank();
            else if (_tab == "Shop") BuildShop();
            else if (_tab == "Messages") BuildMessages();
            else BuildLedger();
        }

        private GameObject InfoRow(string text, int size = 24, Color? color = null, float height = 64)
        {
            var row = UiFactory.Row(_content, height, Theme.PanelLight);
            var t = UiFactory.Label(row.transform, text, size, color ?? Theme.TextMain);
            UiFactory.Place(UiFactory.Rect(t.gameObject), 0, 0, 1, 1, 14, 4, 14, 4);
            return row;
        }

        private void ActionRow(string label, Color color, Action onClick)
        {
            var row = UiFactory.Row(_content, 62, new Color(0, 0, 0, 0));
            var b = UiFactory.Btn(row.transform, label, color, onClick, 24);
            UiFactory.Place(UiFactory.Rect(b.gameObject), 0, 0, 1, 1);
        }

        // ------------------------------------------------------------ bank
        private void BuildBank()
        {
            var eco = S.Economy;
            double equity = S.Trading.Equity(S.Market);
            InfoRow("🏦 Bank balance\n" + UiFactory.Money(eco.Bank), 27, Theme.TextMain, 78);
            InfoRow("💵 Cash\n" + UiFactory.Money(eco.Cash), 27, Theme.TextMain, 78);
            InfoRow("📈 Trading account (equity)\n" + UiFactory.Money(equity) +
                    "   floating " + UiFactory.SignedMoney(S.Trading.FloatingProfit(S.Market)), 25, Theme.Accent, 78);
            InfoRow("💎 Net worth: " + UiFactory.Money(S.NetWorth) + "\nRank: " + S.Rank +
                    "   •   Best: " + UiFactory.Money(S.BestNetWorth), 25, Theme.Green, 78);

            var amountRow = UiFactory.Row(_content, 66, new Color(0, 0, 0, 0));
            _amount = UiFactory.Input(amountRow.transform, "Amount $", "100");
            UiFactory.Place(UiFactory.Rect(_amount.gameObject), 0, 0, 0.55f, 1);
            double[] quick = { 50, 100, 500 };
            for (int i = 0; i < quick.Length; i++)
            {
                double q = quick[i];
                var b = UiFactory.Btn(amountRow.transform, "$" + q.ToString("F0"), Theme.PanelLight,
                                      () => { _amount.text = q.ToString("F0"); }, 22);
                UiFactory.Place(UiFactory.Rect(b.gameObject), 0.57f + i * 0.145f, 0, 0.57f + (i + 1) * 0.145f - 0.01f, 1);
            }

            ActionRow("⬆ Deposit Bank → Trading", Theme.Green, () => DoBank(S.BankToTrading(Amount())));
            ActionRow("⬇ Withdraw Trading → Bank", Theme.Blue, () => DoBank(S.TradingToBank(Amount())));
            ActionRow("💵 Deposit Cash → Bank", Theme.PanelLight, () => DoBank(S.CashToBank(Amount())));
            ActionRow("💵 Withdraw Bank → Cash", Theme.PanelLight, () => DoBank(S.BankToCash(Amount())));
            InfoRow("Rent $" + eco.DailyRent.ToString("F0") + "/day + bills are charged at midnight.\n" +
                    "Earn: trade, or freelance/study at the desk chair.", 21, Theme.TextDim, 72);
            ActionRow("🗑 Reset game (new life)", Theme.Red, () => _gm.ConfirmReset());
        }

        private double Amount()
        {
            double v;
            return _amount != null && double.TryParse(_amount.text,
                System.Globalization.NumberStyles.Any,
                System.Globalization.CultureInfo.InvariantCulture, out v) ? v : 0;
        }

        private void DoBank(string result)
        {
            _gm.Toast(result);
            _gm.SaveGame();
            Refresh();
        }

        // ------------------------------------------------------------ shop
        private void BuildShop()
        {
            var catRow = UiFactory.Row(_content, 58, new Color(0, 0, 0, 0));
            string[] cats = { "Food", "PC", "Monitor", "Furniture", "Room", "Clothing", "Phone" };
            for (int i = 0; i < cats.Length; i++)
            {
                string cat = cats[i];
                var b = UiFactory.Btn(catRow.transform, cat,
                    _shopCategory == cat ? Theme.Accent : Theme.PanelLight,
                    () => { _shopCategory = cat; Refresh(); }, 19);
                UiFactory.Place(UiFactory.Rect(b.gameObject), i / (float)cats.Length, 0, (i + 1) / (float)cats.Length - 0.008f, 1);
            }
            InfoRow("Money available: bank " + UiFactory.Money(S.Economy.Bank) + " + cash " + UiFactory.Money(S.Economy.Cash),
                    22, Theme.TextDim, 48);

            if (_shopCategory == "Food")
            {
                foreach (var food in LifeSimulation.Foods)
                {
                    var f = food;
                    int owned = S.Economy.FoodCount(f.Id);
                    var row = UiFactory.Row(_content, 84);
                    var t = UiFactory.Label(row.transform,
                        f.Emoji + " " + f.Name + "  $" + f.Price.ToString("F0") + (owned > 0 ? "   (in fridge: " + owned + ")" : "") +
                        "\nSatiety +" + f.Satiety.ToString("F0") + "  Mood " + (f.Mood >= 0 ? "+" : "") + f.Mood.ToString("F0") +
                        "  Energy +" + f.Energy.ToString("F0"), 22);
                    UiFactory.Place(UiFactory.Rect(t.gameObject), 0, 0, 0.68f, 1, 14, 4, 0, 4);
                    var buy1 = UiFactory.Btn(row.transform, "Buy x1", Theme.Green, () => BuyFood(f.Id, 1), 21);
                    UiFactory.Place(UiFactory.Rect(buy1.gameObject), 0.70f, 0.14f, 0.84f, 0.86f);
                    var buy5 = UiFactory.Btn(row.transform, "x5", Theme.Blue, () => BuyFood(f.Id, 5), 21);
                    UiFactory.Place(UiFactory.Rect(buy5.gameObject), 0.855f, 0.14f, 0.98f, 0.86f);
                }
                return;
            }

            foreach (var item in Economy.Catalog)
            {
                if (item.Category != _shopCategory) continue;
                var it = item;
                bool owned = S.Economy.Owns(it.Id);
                bool locked = it.RequiresId != null && !S.Economy.Owns(it.RequiresId);
                var row = UiFactory.Row(_content, 96);
                var t = UiFactory.Label(row.transform,
                    it.Name + "  $" + it.Price.ToString("N0") + "\n" + it.Description +
                    (locked ? "\n🔒 Requires " + Economy.GetItem(it.RequiresId).Name : ""),
                    21, owned ? Theme.Green : Theme.TextMain);
                UiFactory.Place(UiFactory.Rect(t.gameObject), 0, 0, 0.70f, 1, 14, 4, 0, 4);
                var buy = UiFactory.Btn(row.transform, owned ? "Owned ✓" : "Buy",
                    owned ? Theme.PanelLight : Theme.Accent, () => BuyUpgrade(it.Id), 23);
                buy.interactable = !owned;
                UiFactory.Place(UiFactory.Rect(buy.gameObject), 0.72f, 0.16f, 0.98f, 0.84f);
            }
        }

        private void BuyFood(string foodId, int qty)
        {
            string err;
            bool ok = S.Economy.BuyFood(foodId, qty, S.ClockMinutes, out err);
            _gm.Toast(ok ? "Groceries delivered to fridge 🧊" : "⚠️ " + err);
            _gm.SaveGame();
            Refresh();
        }

        private void BuyUpgrade(string id)
        {
            string err;
            bool ok = S.Economy.BuyUpgrade(id, S.ClockMinutes, out err);
            if (ok)
            {
                S.ApplyUpgradeEffects();
                _gm.Room.RefreshUpgrades(S);
                _gm.Toast("🎉 Bought " + Economy.GetItem(id).Name + "!");
                S.AddMessage("Upgrade", "You bought " + Economy.GetItem(id).Name + ". " + Economy.GetItem(id).Description, "System");
            }
            else _gm.Toast("⚠️ " + err);
            _gm.SaveGame();
            Refresh();
        }

        // ------------------------------------------------------------ messages / ledger
        private void BuildMessages()
        {
            if (S.Messages.Count == 0) { InfoRow("No messages yet.", 23, Theme.TextDim, 56); return; }
            foreach (var m in S.Messages)
            {
                Color color = m.Kind == "News" ? Theme.Accent :
                              m.Kind == "Bill" ? Theme.Red :
                              m.Kind == "Trade" ? Theme.Blue : Theme.TextMain;
                InfoRow("[" + FormatClock(m.TimeMinutes) + "] " + m.Title + "\n" + m.Body, 21, color, 84);
            }
        }

        private void BuildLedger()
        {
            var ledger = S.Economy.Ledger;
            if (ledger.Count == 0) { InfoRow("No transactions yet.", 23, Theme.TextDim, 56); return; }
            for (int i = ledger.Count - 1; i >= 0; i--)
            {
                var e = ledger[i];
                InfoRow("[" + FormatClock(e.TimeMinutes) + "] " + e.Label + "\n" + UiFactory.SignedMoney(e.Amount),
                        22, e.Amount >= 0 ? Theme.Green : Theme.Red, 66);
            }
        }

        private static string FormatClock(double clockMinutes)
        {
            int day = (int)(clockMinutes / 1440) + 1;
            int minute = (int)(clockMinutes % 1440);
            return "Day " + day + " " + (minute / 60).ToString("D2") + ":" + (minute % 60).ToString("D2");
        }
    }
}
