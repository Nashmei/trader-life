// TRADER LIFE - HUD, toasts, and context action menus for room objects.
using System.Collections;
using System.Collections.Generic;
using TraderLife.Core;
using UnityEngine;
using UnityEngine.UI;

namespace TraderLife.UI
{
    public class UIManager : MonoBehaviour
    {
        private GameManager _gm;
        public ComputerPanel Computer;
        public PhonePanel Phone;

        private Text _moneyText, _clockText, _hintText;
        private Image _energyBar, _foodBar, _moodBar;
        private Text _energyText, _foodText, _moodText;
        private GameObject _actionMenu;
        private Text _actionTitle;
        private RectTransform _actionButtons;
        private GameObject _toastRoot;
        private readonly Queue<string> _toastQueue = new Queue<string>();
        private bool _toastShowing;

        public bool AnyPanelOpen
        {
            get { return Computer.IsOpen || Phone.IsOpen || (_actionMenu != null && _actionMenu.activeSelf); }
        }

        public void Build(GameManager gm, Transform canvasRoot)
        {
            _gm = gm;
            BuildHud(canvasRoot);

            Computer = new GameObject("ComputerPanelHost").AddComponent<ComputerPanel>();
            Computer.transform.SetParent(canvasRoot, false);
            Computer.Build(gm, canvasRoot);

            Phone = new GameObject("PhonePanelHost").AddComponent<PhonePanel>();
            Phone.transform.SetParent(canvasRoot, false);
            Phone.Build(gm, canvasRoot);

            BuildActionMenu(canvasRoot);
            BuildToast(canvasRoot);
            RefreshHud();
        }

        private void BuildHud(Transform root)
        {
            var top = UiFactory.Panel(root, "HudTop", new Color(0.08f, 0.09f, 0.14f, 0.88f));
            UiFactory.Place(UiFactory.Rect(top), 0, 1, 1, 1, 0, -86, 0, 0);

            _moneyText = UiFactory.Label(top.transform, "", 27, Theme.TextMain, TextAnchor.MiddleLeft, true);
            UiFactory.Place(UiFactory.Rect(_moneyText.gameObject), 0.01f, 0, 0.46f, 1, 16, 0, 0, 0);
            _clockText = UiFactory.Label(top.transform, "", 27, Theme.Accent, TextAnchor.MiddleCenter, true);
            UiFactory.Place(UiFactory.Rect(_clockText.gameObject), 0.46f, 0, 0.63f, 1);

            // Speed controls
            string[] speeds = { "II", "1x", "4x", "16x" };
            double[] values = { 0, 1, 4, 16 };
            for (int i = 0; i < speeds.Length; i++)
            {
                double v = values[i];
                var b = UiFactory.Btn(top.transform, speeds[i], Theme.PanelLight,
                                      () => { _gm.Session.SpeedMultiplier = v; RefreshHud(); }, 22);
                UiFactory.Place(UiFactory.Rect(b.gameObject), 0.635f + i * 0.062f, 0.16f, 0.635f + (i + 1) * 0.062f - 0.006f, 0.84f);
            }
            var phoneBtn = UiFactory.Btn(top.transform, "Phone", Theme.Blue, () => Phone.Show(), 24);
            UiFactory.Place(UiFactory.Rect(phoneBtn.gameObject), 0.89f, 0.14f, 0.99f, 0.86f);

            // Stat bars (left, under HUD)
            var stats = UiFactory.Panel(root, "Stats", new Color(0.08f, 0.09f, 0.14f, 0.78f));
            UiFactory.Place(UiFactory.Rect(stats), 0, 1, 0.245f, 1, 10, -86 - 150, 0, 96);
            _energyBar = StatRow(stats.transform, 0, "Energy", new Color(1f, 0.78f, 0.25f), out _energyText);
            _foodBar = StatRow(stats.transform, 1, "Food", new Color(0.45f, 0.85f, 0.45f), out _foodText);
            _moodBar = StatRow(stats.transform, 2, "Mood", new Color(0.55f, 0.70f, 1f), out _moodText);

            var hintPanel = UiFactory.Panel(root, "Hint", new Color(0.08f, 0.09f, 0.14f, 0.72f));
            UiFactory.Place(UiFactory.Rect(hintPanel), 0.24f, 0.008f, 0.76f, 0.058f);
            _hintText = UiFactory.Label(hintPanel.transform, "Tap the computer to trade - phone for bank/shop - bed to sleep - fridge to eat",
                                        22, new Color(1f, 1f, 1f, 0.95f), TextAnchor.MiddleCenter, true);
            UiFactory.Place(UiFactory.Rect(_hintText.gameObject), 0, 0, 1, 1);
        }

        private Image StatRow(Transform parent, int index, string label, Color color, out Text valueText)
        {
            float top = 1f - index * 0.333f;
            var t = UiFactory.Label(parent, label, 21, Theme.TextMain, TextAnchor.MiddleLeft, true);
            UiFactory.Place(UiFactory.Rect(t.gameObject), 0.04f, top - 0.30f, 0.42f, top);
            var bar = UiFactory.Bar(parent, color);
            UiFactory.Place(UiFactory.Rect(bar.transform.parent.gameObject), 0.42f, top - 0.24f, 0.82f, top - 0.06f);
            valueText = UiFactory.Label(parent, "100", 20, Theme.TextMain, TextAnchor.MiddleRight, true);
            UiFactory.Place(UiFactory.Rect(valueText.gameObject), 0.82f, top - 0.30f, 0.98f, top);
            return bar;
        }

        public void RefreshHud()
        {
            var s = _gm.Session;
            double equity = s.Trading.Equity(s.Market);
            _moneyText.text = "💰 Net " + UiFactory.Money(s.NetWorth) + " (" + s.Rank + ")" +
                              "   🏦 " + UiFactory.Money(s.Economy.Bank + s.Economy.Cash) +
                              "   📈 " + UiFactory.Money(equity);
            _clockText.text = s.ClockText + (s.SpeedMultiplier == 0 ? "  ⏸" : "  " + s.SpeedMultiplier.ToString("F0") + "x");
            _energyBar.fillAmount = (float)(s.Life.Energy / 100.0);
            _foodBar.fillAmount = (float)(s.Life.Satiety / 100.0);
            _moodBar.fillAmount = (float)(s.Life.Mood / 100.0);
            _energyText.text = s.Life.Energy.ToString("F0");
            _foodText.text = s.Life.Satiety.ToString("F0");
            _moodText.text = s.Life.Mood.ToString("F0");
        }

        // ------------------------------------------------------------ toasts
        private void BuildToast(Transform root)
        {
            _toastRoot = UiFactory.Panel(root, "Toast", new Color(0.05f, 0.06f, 0.10f, 0.92f));
            UiFactory.Place(UiFactory.Rect(_toastRoot), 0.28f, 0.075f, 0.72f, 0.145f);
            var t = UiFactory.Label(_toastRoot.transform, "", 24, Theme.TextMain, TextAnchor.MiddleCenter, true);
            t.name = "ToastText";
            UiFactory.Place(UiFactory.Rect(t.gameObject), 0, 0, 1, 1, 16, 4, 16, 4);
            _toastRoot.SetActive(false);
        }

        public void ShowToast(string message)
        {
            _toastQueue.Enqueue(message);
            if (!_toastShowing) StartCoroutine(ToastLoop());
        }

        private IEnumerator ToastLoop()
        {
            _toastShowing = true;
            var text = _toastRoot.transform.Find("ToastText").GetComponent<Text>();
            while (_toastQueue.Count > 0)
            {
                text.text = _toastQueue.Dequeue();
                _toastRoot.SetActive(true);
                yield return new WaitForSeconds(2.6f);
            }
            _toastRoot.SetActive(false);
            _toastShowing = false;
        }

        // ------------------------------------------------------------ actions
        private void BuildActionMenu(Transform root)
        {
            _actionMenu = UiFactory.Panel(root, "ActionMenu", Theme.Panel);
            UiFactory.Place(UiFactory.Rect(_actionMenu), 0.30f, 0.18f, 0.70f, 0.82f);
            _actionMenu.SetActive(false);
            _actionTitle = UiFactory.Label(_actionMenu.transform, "", 32, Theme.Accent, TextAnchor.MiddleLeft, true);
            UiFactory.Place(UiFactory.Rect(_actionTitle.gameObject), 0, 1, 0.8f, 1, 24, -66, 0, 8);
            var close = UiFactory.Btn(_actionMenu.transform, "✕", Theme.Red, () => _actionMenu.SetActive(false), 28);
            UiFactory.Place(UiFactory.Rect(close.gameObject), 0.88f, 1, 1f, 1, 0, -66, 14, 10);
            var scroll = UiFactory.ScrollList(_actionMenu.transform, 10);
            UiFactory.Place(UiFactory.Rect(scroll.parent.parent.gameObject), 0.03f, 0.03f, 0.97f, 0.86f);
            _actionButtons = scroll;
        }

        private void ActionButton(string label, Color color, System.Action onClick)
        {
            var row = UiFactory.Row(_actionButtons, 68, new Color(0, 0, 0, 0));
            var b = UiFactory.Btn(row.transform, label, color, () =>
            {
                _actionMenu.SetActive(false);
                onClick();
            }, 25);
            UiFactory.Place(UiFactory.Rect(b.gameObject), 0, 0, 1, 1);
        }

        private void InfoLine(string text)
        {
            var row = UiFactory.Row(_actionButtons, 58, Theme.PanelLight);
            var t = UiFactory.Label(row.transform, text, 23, Theme.TextMain, TextAnchor.MiddleLeft);
            UiFactory.Place(UiFactory.Rect(t.gameObject), 0, 0, 1, 1, 16, 4, 16, 4);
        }

        /// <summary>Open the right UI for a tapped room object.</summary>
        public void OpenObject(string id)
        {
            var s = _gm.Session;
            switch (id)
            {
                case "computer": Computer.Show(); return;
                case "phone": Phone.Show(); return;
            }
            UiFactory.ClearChildren(_actionButtons);
            switch (id)
            {
                case "bed":
                    _actionTitle.text = "🛏 Bed";
                    InfoLine("Energy " + s.Life.Energy.ToString("F0") + "% — sleeping advances time; open trades keep running (SL/TP can trigger).");
                    ActionButton("Sleep 4 hours", Theme.Blue, () => DoLife(() => s.Sleep(4)));
                    ActionButton("Sleep 8 hours (full night)", Theme.Green, () => DoLife(() => s.Sleep(8)));
                    ActionButton("Nap 1 hour", Theme.PanelLight, () => DoLife(() => s.Sleep(1)));
                    break;
                case "fridge":
                    _actionTitle.text = "🧊 Fridge";
                    InfoLine("Food level " + s.Life.Satiety.ToString("F0") + "% — eat something:");
                    bool any = false;
                    foreach (var food in LifeSimulation.Foods)
                    {
                        int count = s.Economy.FoodCount(food.Id);
                        if (count <= 0) continue;
                        any = true;
                        string foodId = food.Id;
                        ActionButton(food.Emoji + " Eat " + food.Name + " (x" + count + ")", Theme.Green,
                                     () => DoLife(() => s.Eat(foodId)));
                    }
                    if (!any) InfoLine("Fridge is empty! Buy groceries on your phone.");
                    ActionButton("🛒 Buy groceries (Phone → Shop)", Theme.Blue, () => Phone.Show("Shop"));
                    break;
                case "tv":
                    _actionTitle.text = "📺 TV";
                    InfoLine("Mood " + s.Life.Mood.ToString("F0") + "% — market news channel is on.");
                    ActionButton("Watch TV 1 hour", Theme.Blue, () => DoLife(() => s.WatchTv(1)));
                    ActionButton("Watch TV 2 hours", Theme.Green, () => DoLife(() => s.WatchTv(2)));
                    break;
                case "desk":
                    _actionTitle.text = "📚 Desk";
                    InfoLine("Trading skill Lv." + s.Life.SkillLevel + " — study to level up, freelance for cash.");
                    ActionButton("Study charts 2h (skill XP)", Theme.Blue, () => DoLife(() => s.Study(2)));
                    ActionButton("Freelance work 2h (earn $)", Theme.Green, () => DoLife(() => s.FreelanceWork(2)));
                    ActionButton("Exercise 1h (mood up)", Theme.PanelLight, () => DoLife(() => s.Exercise(1)));
                    break;
                case "wardrobe":
                    _actionTitle.text = "👔 Wardrobe";
                    InfoLine(s.Economy.Owns("clothes3") ? "Luxury suit + watch. Tycoon look. 💎" :
                             s.Economy.Owns("clothes2") ? "Designer outfit. Looking sharp." :
                             "Basic clothes. Upgrade your look in the shop for a mood boost.");
                    ActionButton("🛒 Clothing shop (Phone)", Theme.Blue, () => Phone.Show("Shop"));
                    break;
                default:
                    _actionTitle.text = id;
                    InfoLine("Nothing to do here yet.");
                    break;
            }
            _actionMenu.SetActive(true);
        }

        private void DoLife(System.Func<string> action)
        {
            string result = action();
            ShowToast(result);
            _gm.SaveGame();
            RefreshHud();
        }

        public void TickPanels()
        {
            if (Computer.IsOpen) Computer.Refresh();
            // Phone refreshes on interaction; messages tab benefits from live updates.
            if (Phone.IsOpen) Phone.Refresh();
        }
    }
}
