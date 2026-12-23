// TRADER LIFE - Computer workstation: Quick Trade + Pro Terminal.
// Pro Terminal: live candlestick chart, timeframes, SMA/EMA/RSI (PC2+),
// trendline drawing (PC2+), pending orders, SL/TP, depth, positions/history.
using System;
using System.Collections.Generic;
using TraderLife.Core;
using UnityEngine;
using UnityEngine.UI;

namespace TraderLife.UI
{
    public class ComputerPanel : MonoBehaviour
    {
        private GameManager _gm;
        private GameObject _root;
        private GameObject _quickRoot, _proRoot;
        private Button _quickTab, _proTab;

        private string _symbol = "XAUUSD";
        private double _lots = 0.05;
        private Timeframe _tf = Timeframe.M5;
        private bool _showSma = true, _showEma, _showRsi;
        private PendingType _pendingType = PendingType.BuyLimit;
        private bool _historyTab;

        // Quick trade widgets
        private readonly Dictionary<string, Text> _quickSymbolLabels = new Dictionary<string, Text>();
        private Text _quickPrice, _quickAccount, _quickLots;
        private InputField _quickSlDist, _quickTpDist;
        private RectTransform _quickPositions;

        // Pro widgets
        private CandleChart _chart;
        private Text _proPrice, _proCrosshair, _proLots, _proAccount, _proLockNote;
        private InputField _proSl, _proTp, _proPendingPrice;
        private Button _pendingTypeBtn, _drawBtn;
        private RectTransform _proPositions, _proDepth, _proWatchlist;
        private readonly Dictionary<string, Text> _watchLabels = new Dictionary<string, Text>();
        private Text _chartMinMax;

        public bool IsOpen { get { return _root != null && _root.activeSelf; } }

        public void Build(GameManager gm, Transform parent)
        {
            _gm = gm;
            _root = UiFactory.Panel(parent, "ComputerPanel", Theme.Panel);
            UiFactory.Place(UiFactory.Rect(_root), 0.03f, 0.06f, 0.97f, 0.94f);
            _root.SetActive(false);

            var title = UiFactory.Label(_root.transform, "💻  TRADING WORKSTATION", 34, Theme.Accent, TextAnchor.MiddleLeft, true);
            UiFactory.Place(UiFactory.Rect(title.gameObject), 0, 1, 0.5f, 1, 24, -64, 0, 10);

            _quickTab = UiFactory.Btn(_root.transform, "⚡ Quick Trade", Theme.Blue, () => ShowTab(false));
            UiFactory.Place(UiFactory.Rect(_quickTab.gameObject), 0.42f, 1, 0.58f, 1, 6, -64, 6, 12);
            _proTab = UiFactory.Btn(_root.transform, "📈 Pro Terminal", Theme.PanelLight, () => ShowTab(true));
            UiFactory.Place(UiFactory.Rect(_proTab.gameObject), 0.59f, 1, 0.75f, 1, 6, -64, 6, 12);
            var close = UiFactory.Btn(_root.transform, "✕ Close", Theme.Red, Hide);
            UiFactory.Place(UiFactory.Rect(close.gameObject), 0.88f, 1, 1f, 1, 6, -64, 16, 12);

            BuildQuick();
            BuildPro();
            ShowTab(false);
        }

        public void Show() { _root.SetActive(true); Refresh(); }
        public void Hide() { _root.SetActive(false); }

        private void ShowTab(bool pro)
        {
            _quickRoot.SetActive(!pro);
            _proRoot.SetActive(pro);
            _quickTab.GetComponent<Image>().color = pro ? Theme.PanelLight : Theme.Blue;
            _proTab.GetComponent<Image>().color = pro ? Theme.Blue : Theme.PanelLight;
            Refresh();
        }

        private GameSession S { get { return _gm.Session; } }
        private SymbolState Cur { get { return S.Market.Get(_symbol); } }

        // ------------------------------------------------------------ QUICK
        private void BuildQuick()
        {
            _quickRoot = UiFactory.Panel(_root.transform, "Quick", new Color(0, 0, 0, 0));
            UiFactory.Place(UiFactory.Rect(_quickRoot), 0, 0, 1, 1, 0, 0, 0, 76);

            // Symbol list (left)
            var listLabel = UiFactory.Label(_quickRoot.transform, "MARKETS", 24, Theme.TextDim, TextAnchor.MiddleLeft, true);
            UiFactory.Place(UiFactory.Rect(listLabel.gameObject), 0.015f, 0.90f, 0.30f, 0.97f);
            float y = 0.885f;
            foreach (var s in S.Market.Symbols)
            {
                string sym = s.Def.Symbol;
                var btn = UiFactory.Btn(_quickRoot.transform, sym, Theme.PanelLight, () => { _symbol = sym; Refresh(); }, 24);
                UiFactory.Place(UiFactory.Rect(btn.gameObject), 0.015f, y - 0.105f, 0.30f, y);
                var label = btn.GetComponentInChildren<Text>();
                label.alignment = TextAnchor.MiddleLeft;
                _quickSymbolLabels[sym] = label;
                y -= 0.118f;
            }

            // Trade box (center)
            _quickPrice = UiFactory.Label(_quickRoot.transform, "", 40, Theme.TextMain, TextAnchor.MiddleCenter, true);
            UiFactory.Place(UiFactory.Rect(_quickPrice.gameObject), 0.32f, 0.80f, 0.66f, 0.97f);

            var lotLabel = UiFactory.Label(_quickRoot.transform, "Lot size", 24, Theme.TextDim, TextAnchor.MiddleCenter);
            UiFactory.Place(UiFactory.Rect(lotLabel.gameObject), 0.32f, 0.73f, 0.66f, 0.79f);
            var minus = UiFactory.Btn(_quickRoot.transform, "−", Theme.PanelLight, () => { _lots = Math.Max(0.01, _lots - 0.01); Refresh(); }, 34);
            UiFactory.Place(UiFactory.Rect(minus.gameObject), 0.35f, 0.63f, 0.42f, 0.72f);
            _quickLots = UiFactory.Label(_quickRoot.transform, "0.05", 38, Theme.Accent, TextAnchor.MiddleCenter, true);
            UiFactory.Place(UiFactory.Rect(_quickLots.gameObject), 0.42f, 0.63f, 0.56f, 0.72f);
            var plus = UiFactory.Btn(_quickRoot.transform, "+", Theme.PanelLight, () => { _lots = Math.Min(50, _lots + 0.01); Refresh(); }, 34);
            UiFactory.Place(UiFactory.Rect(plus.gameObject), 0.56f, 0.63f, 0.63f, 0.72f);
            double[] presets = { 0.01, 0.05, 0.10, 0.50, 1.00 };
            for (int i = 0; i < presets.Length; i++)
            {
                double p = presets[i];
                var pb = UiFactory.Btn(_quickRoot.transform, p.ToString("F2"), Theme.PanelLight, () => { _lots = p; Refresh(); }, 22);
                UiFactory.Place(UiFactory.Rect(pb.gameObject), 0.33f + i * 0.066f, 0.55f, 0.33f + (i + 1) * 0.066f - 0.006f, 0.615f);
            }

            var slLabel = UiFactory.Label(_quickRoot.transform, "SL distance (price, 0=none)", 21, Theme.TextDim);
            UiFactory.Place(UiFactory.Rect(slLabel.gameObject), 0.33f, 0.485f, 0.49f, 0.54f);
            _quickSlDist = UiFactory.Input(_quickRoot.transform, "e.g. 5", "0");
            UiFactory.Place(UiFactory.Rect(_quickSlDist.gameObject), 0.33f, 0.415f, 0.49f, 0.48f);
            var tpLabel = UiFactory.Label(_quickRoot.transform, "TP distance (price, 0=none)", 21, Theme.TextDim);
            UiFactory.Place(UiFactory.Rect(tpLabel.gameObject), 0.50f, 0.485f, 0.66f, 0.54f);
            _quickTpDist = UiFactory.Input(_quickRoot.transform, "e.g. 10", "0");
            UiFactory.Place(UiFactory.Rect(_quickTpDist.gameObject), 0.50f, 0.415f, 0.66f, 0.48f);

            var buy = UiFactory.Btn(_quickRoot.transform, "BUY ▲", Theme.Green, () => QuickTrade(Side.Buy), 36);
            UiFactory.Place(UiFactory.Rect(buy.gameObject), 0.33f, 0.27f, 0.49f, 0.40f);
            var sell = UiFactory.Btn(_quickRoot.transform, "SELL ▼", Theme.Red, () => QuickTrade(Side.Sell), 36);
            UiFactory.Place(UiFactory.Rect(sell.gameObject), 0.50f, 0.27f, 0.66f, 0.40f);

            _quickAccount = UiFactory.Label(_quickRoot.transform, "", 24, Theme.TextMain, TextAnchor.UpperLeft);
            UiFactory.Place(UiFactory.Rect(_quickAccount.gameObject), 0.33f, 0.02f, 0.66f, 0.26f);

            // Positions (right)
            var posLabel = UiFactory.Label(_quickRoot.transform, "OPEN POSITIONS", 24, Theme.TextDim, TextAnchor.MiddleLeft, true);
            UiFactory.Place(UiFactory.Rect(posLabel.gameObject), 0.68f, 0.90f, 0.99f, 0.97f);
            var scroll = UiFactory.ScrollList(_quickRoot.transform);
            UiFactory.Place(UiFactory.Rect(scroll.parent.parent.gameObject), 0.68f, 0.02f, 0.99f, 0.90f);
            _quickPositions = scroll;
        }

        private void QuickTrade(Side side)
        {
            double slDist = Parse(_quickSlDist.text), tpDist = Parse(_quickTpDist.text);
            double entry = side == Side.Buy ? Cur.Ask : Cur.Bid;
            double sl = slDist > 0 ? entry - (int)side * slDist : 0;
            double tp = tpDist > 0 ? entry + (int)side * tpDist : 0;
            string err;
            var pos = S.Trading.OpenMarket(S.Market, _symbol, side, _lots, sl, tp, out err);
            if (pos != null) SoundFx.Coin(); else SoundFx.Error();
            _gm.Toast(pos != null ? (side == Side.Buy ? "BUY " : "SELL ") + _lots.ToString("F2") + " " + _symbol + " opened" : "⚠️ " + err);
            _gm.SaveGame();
            Refresh();
        }

        // ------------------------------------------------------------ PRO
        private void BuildPro()
        {
            _proRoot = UiFactory.Panel(_root.transform, "Pro", new Color(0, 0, 0, 0));
            UiFactory.Place(UiFactory.Rect(_proRoot), 0, 0, 1, 1, 0, 0, 0, 76);
            _proRoot.SetActive(false);

            // Symbol selector row
            float x = 0.012f;
            foreach (var s in S.Market.Symbols)
            {
                string sym = s.Def.Symbol;
                var btn = UiFactory.Btn(_proRoot.transform, sym, Theme.PanelLight, () => { _symbol = sym; _chart.TrendLines.Clear(); Refresh(); }, 21);
                UiFactory.Place(UiFactory.Rect(btn.gameObject), x, 0.925f, x + 0.082f, 0.985f);
                x += 0.086f;
            }
            _proPrice = UiFactory.Label(_proRoot.transform, "", 27, Theme.Accent, TextAnchor.MiddleRight, true);
            UiFactory.Place(UiFactory.Rect(_proPrice.gameObject), 0.62f, 0.925f, 0.99f, 0.985f);

            // Watchlist (2nd monitor unlock) - thin strip under symbols
            var watchScroll = UiFactory.ScrollList(_proRoot.transform, 4);
            UiFactory.Place(UiFactory.Rect(watchScroll.parent.parent.gameObject), 0.012f, 0.845f, 0.20f, 0.92f);
            _proWatchlist = watchScroll;
            foreach (var s in S.Market.Symbols)
            {
                string sym = s.Def.Symbol;
                var row = UiFactory.Row(_proWatchlist, 34, Theme.PanelLight);
                var btn = row.AddComponent<Button>();
                btn.onClick.AddListener(() => { _symbol = sym; Refresh(); });
                var t = UiFactory.Label(row.transform, sym, 20);
                UiFactory.Place(UiFactory.Rect(t.gameObject), 0, 0, 1, 1, 8, 0, 8, 0);
                _watchLabels[sym] = t;
            }

            // Chart
            var chartBg = UiFactory.Panel(_proRoot.transform, "ChartBg", Theme.ChartBg);
            UiFactory.Place(UiFactory.Rect(chartBg), 0.21f, 0.30f, 0.79f, 0.92f);
            var chartGo = new GameObject("CandleChart", typeof(RectTransform), typeof(CandleChart));
            chartGo.transform.SetParent(chartBg.transform, false);
            UiFactory.Place(UiFactory.Rect(chartGo), 0, 0, 1, 1, 8, 8, 8, 8);
            _chart = chartGo.GetComponent<CandleChart>();
            _chart.OnCrosshair = text => { if (_proCrosshair != null) _proCrosshair.text = text; };
            _chartMinMax = UiFactory.Label(chartBg.transform, "", 19, Theme.TextDim, TextAnchor.UpperRight);
            UiFactory.Place(UiFactory.Rect(_chartMinMax.gameObject), 0.55f, 0.90f, 0.99f, 0.99f);
            _proCrosshair = UiFactory.Label(_proRoot.transform, "Tap chart for OHLC • drag in Draw mode for trendlines", 20, Theme.TextDim);
            UiFactory.Place(UiFactory.Rect(_proCrosshair.gameObject), 0.21f, 0.255f, 0.79f, 0.295f);

            // Timeframes + indicators + drawing (left column)
            var tfLabel = UiFactory.Label(_proRoot.transform, "TIMEFRAME", 21, Theme.TextDim, TextAnchor.MiddleLeft, true);
            UiFactory.Place(UiFactory.Rect(tfLabel.gameObject), 0.012f, 0.79f, 0.20f, 0.84f);
            var tfs = new[] { Timeframe.M1, Timeframe.M5, Timeframe.M15, Timeframe.H1, Timeframe.D1 };
            for (int i = 0; i < tfs.Length; i++)
            {
                var tf = tfs[i];
                var b = UiFactory.Btn(_proRoot.transform, tf.ToString(), Theme.PanelLight, () => { _tf = tf; Refresh(); }, 21);
                UiFactory.Place(UiFactory.Rect(b.gameObject), 0.012f + (i % 3) * 0.064f, 0.715f - (i / 3) * 0.07f,
                                0.012f + (i % 3 + 1) * 0.064f - 0.006f, 0.775f - (i / 3) * 0.07f);
            }
            var indLabel = UiFactory.Label(_proRoot.transform, "INDICATORS", 21, Theme.TextDim, TextAnchor.MiddleLeft, true);
            UiFactory.Place(UiFactory.Rect(indLabel.gameObject), 0.012f, 0.565f, 0.20f, 0.615f);
            var smaBtn = UiFactory.Btn(_proRoot.transform, "SMA 20", Theme.PanelLight, () => { _showSma = !_showSma; Refresh(); }, 21);
            UiFactory.Place(UiFactory.Rect(smaBtn.gameObject), 0.012f, 0.495f, 0.20f, 0.56f);
            var emaBtn = UiFactory.Btn(_proRoot.transform, "EMA 20", Theme.PanelLight, () => { _showEma = !_showEma; Refresh(); }, 21);
            UiFactory.Place(UiFactory.Rect(emaBtn.gameObject), 0.012f, 0.425f, 0.20f, 0.49f);
            var rsiBtn = UiFactory.Btn(_proRoot.transform, "RSI 14", Theme.PanelLight, () => { _showRsi = !_showRsi; Refresh(); }, 21);
            UiFactory.Place(UiFactory.Rect(rsiBtn.gameObject), 0.012f, 0.355f, 0.20f, 0.42f);
            _drawBtn = UiFactory.Btn(_proRoot.transform, "✏ Draw trendline", Theme.PanelLight, () =>
            {
                _chart.DrawMode = !_chart.DrawMode;
                _drawBtn.GetComponent<Image>().color = _chart.DrawMode ? Theme.Accent : Theme.PanelLight;
            }, 20);
            UiFactory.Place(UiFactory.Rect(_drawBtn.gameObject), 0.012f, 0.285f, 0.20f, 0.35f);
            var clearBtn = UiFactory.Btn(_proRoot.transform, "Clear lines", Theme.PanelLight, () => { _chart.TrendLines.Clear(); Refresh(); }, 20);
            UiFactory.Place(UiFactory.Rect(clearBtn.gameObject), 0.012f, 0.215f, 0.20f, 0.28f);
            _proLockNote = UiFactory.Label(_proRoot.transform, "", 19, Theme.Accent);
            UiFactory.Place(UiFactory.Rect(_proLockNote.gameObject), 0.012f, 0.02f, 0.20f, 0.21f);

            // Order panel (right)
            var ordLabel = UiFactory.Label(_proRoot.transform, "ORDER", 21, Theme.TextDim, TextAnchor.MiddleLeft, true);
            UiFactory.Place(UiFactory.Rect(ordLabel.gameObject), 0.80f, 0.87f, 0.99f, 0.92f);
            var lotMinus = UiFactory.Btn(_proRoot.transform, "−", Theme.PanelLight, () => { _lots = Math.Max(0.01, _lots - 0.01); Refresh(); }, 30);
            UiFactory.Place(UiFactory.Rect(lotMinus.gameObject), 0.80f, 0.795f, 0.855f, 0.865f);
            _proLots = UiFactory.Label(_proRoot.transform, "0.05 lot", 27, Theme.Accent, TextAnchor.MiddleCenter, true);
            UiFactory.Place(UiFactory.Rect(_proLots.gameObject), 0.855f, 0.795f, 0.935f, 0.865f);
            var lotPlus = UiFactory.Btn(_proRoot.transform, "+", Theme.PanelLight, () => { _lots = Math.Min(50, _lots + 0.01); Refresh(); }, 30);
            UiFactory.Place(UiFactory.Rect(lotPlus.gameObject), 0.935f, 0.795f, 0.99f, 0.865f);

            _proSl = UiFactory.Input(_proRoot.transform, "Stop Loss price (0=none)", "0");
            UiFactory.Place(UiFactory.Rect(_proSl.gameObject), 0.80f, 0.72f, 0.99f, 0.785f);
            _proTp = UiFactory.Input(_proRoot.transform, "Take Profit price (0=none)", "0");
            UiFactory.Place(UiFactory.Rect(_proTp.gameObject), 0.80f, 0.65f, 0.99f, 0.715f);
            var buy = UiFactory.Btn(_proRoot.transform, "BUY MARKET", Theme.Green, () => ProTrade(Side.Buy), 25);
            UiFactory.Place(UiFactory.Rect(buy.gameObject), 0.80f, 0.575f, 0.99f, 0.64f);
            var sell = UiFactory.Btn(_proRoot.transform, "SELL MARKET", Theme.Red, () => ProTrade(Side.Sell), 25);
            UiFactory.Place(UiFactory.Rect(sell.gameObject), 0.80f, 0.505f, 0.99f, 0.57f);

            _pendingTypeBtn = UiFactory.Btn(_proRoot.transform, "Buy Limit ▾", Theme.Blue, CyclePendingType, 23);
            UiFactory.Place(UiFactory.Rect(_pendingTypeBtn.gameObject), 0.80f, 0.43f, 0.99f, 0.495f);
            _proPendingPrice = UiFactory.Input(_proRoot.transform, "Pending price", "");
            UiFactory.Place(UiFactory.Rect(_proPendingPrice.gameObject), 0.80f, 0.36f, 0.99f, 0.425f);
            var place = UiFactory.Btn(_proRoot.transform, "Place pending order", Theme.PanelLight, PlacePending, 22);
            UiFactory.Place(UiFactory.Rect(place.gameObject), 0.80f, 0.29f, 0.99f, 0.355f);

            var depthLabel = UiFactory.Label(_proRoot.transform, "DEPTH (indicative)", 19, Theme.TextDim, TextAnchor.MiddleLeft, true);
            UiFactory.Place(UiFactory.Rect(depthLabel.gameObject), 0.80f, 0.245f, 0.99f, 0.285f);
            var depthScroll = UiFactory.ScrollList(_proRoot.transform, 2);
            UiFactory.Place(UiFactory.Rect(depthScroll.parent.parent.gameObject), 0.80f, 0.02f, 0.99f, 0.24f);
            _proDepth = depthScroll;

            // Positions / history tabs (bottom center)
            var posTab = UiFactory.Btn(_proRoot.transform, "Positions", Theme.Blue, () => { _historyTab = false; Refresh(); }, 21);
            UiFactory.Place(UiFactory.Rect(posTab.gameObject), 0.21f, 0.195f, 0.32f, 0.25f);
            var histTab = UiFactory.Btn(_proRoot.transform, "History", Theme.PanelLight, () => { _historyTab = true; Refresh(); }, 21);
            UiFactory.Place(UiFactory.Rect(histTab.gameObject), 0.325f, 0.195f, 0.435f, 0.25f);
            _proAccount = UiFactory.Label(_proRoot.transform, "", 22, Theme.TextMain, TextAnchor.MiddleRight);
            UiFactory.Place(UiFactory.Rect(_proAccount.gameObject), 0.44f, 0.195f, 0.79f, 0.25f);
            var posScroll = UiFactory.ScrollList(_proRoot.transform, 5);
            UiFactory.Place(UiFactory.Rect(posScroll.parent.parent.gameObject), 0.21f, 0.02f, 0.79f, 0.19f);
            _proPositions = posScroll;
        }

        private void CyclePendingType()
        {
            _pendingType = (PendingType)(((int)_pendingType + 1) % 4);
            _pendingTypeBtn.GetComponentInChildren<Text>().text = PendingName(_pendingType) + " ▾";
        }

        private static string PendingName(PendingType t)
        {
            switch (t)
            {
                case PendingType.BuyLimit: return "Buy Limit";
                case PendingType.SellLimit: return "Sell Limit";
                case PendingType.BuyStop: return "Buy Stop";
                default: return "Sell Stop";
            }
        }

        private void ProTrade(Side side)
        {
            string err;
            var pos = S.Trading.OpenMarket(S.Market, _symbol, side, _lots, Parse(_proSl.text), Parse(_proTp.text), out err);
            _gm.Toast(pos != null ? (side == Side.Buy ? "BUY " : "SELL ") + _lots.ToString("F2") + " " + _symbol + " @ " + TradingEngine.Fmt(Cur, pos.EntryPrice) : "⚠️ " + err);
            _gm.SaveGame();
            Refresh();
        }

        private void PlacePending()
        {
            string err;
            var order = S.Trading.PlacePending(S.Market, _symbol, _pendingType, _lots,
                                               Parse(_proPendingPrice.text), Parse(_proSl.text), Parse(_proTp.text), out err);
            _gm.Toast(order != null ? PendingName(_pendingType) + " placed @ " + _proPendingPrice.text : "⚠️ " + err);
            _gm.SaveGame();
            Refresh();
        }

        private static double Parse(string text)
        {
            double v;
            return double.TryParse(text, System.Globalization.NumberStyles.Any,
                                   System.Globalization.CultureInfo.InvariantCulture, out v) ? v : 0;
        }

        // ------------------------------------------------------------ refresh
        public void Refresh()
        {
            if (!IsOpen) return;
            RefreshQuick();
            if (_proRoot.activeSelf) RefreshPro();
        }

        private string AccountText()
        {
            var t = S.Trading;
            double level = t.MarginLevel(S.Market);
            return "Balance " + UiFactory.Money(t.Balance) +
                   "   Equity " + UiFactory.Money(t.Equity(S.Market)) +
                   "\nFloating " + UiFactory.SignedMoney(t.FloatingProfit(S.Market)) +
                   "   Free margin " + UiFactory.Money(t.FreeMargin(S.Market)) +
                   "\nMargin level " + (double.IsInfinity(level) ? "—" : level.ToString("F0") + "%") +
                   "   Leverage 1:" + t.Leverage.ToString("F0") +
                   "   Win rate " + t.WinRate.ToString("F0") + "% (" + t.TotalTrades + " trades)";
        }

        private void RefreshQuick()
        {
            foreach (var s in S.Market.Symbols)
            {
                Text label;
                if (!_quickSymbolLabels.TryGetValue(s.Def.Symbol, out label)) continue;
                string arrow = s.ChangePct >= 0 ? "▲" : "▼";
                label.text = "  " + s.Def.Symbol + "  " + TradingEngine.Fmt(s, s.Mid) + "  " + arrow + Math.Abs(s.ChangePct).ToString("F2") + "%";
                label.color = s.Def.Symbol == _symbol ? Theme.Accent : Theme.TextMain;
            }
            _quickPrice.text = _symbol + "  " + TradingEngine.Fmt(Cur, Cur.Mid) +
                               "\nBid " + TradingEngine.Fmt(Cur, Cur.Bid) + "   Ask " + TradingEngine.Fmt(Cur, Cur.Ask) +
                               "   Spread " + Cur.Spread.ToString("F" + Cur.Def.Digits);
            _quickLots.text = _lots.ToString("F2");
            _quickAccount.text = AccountText();
            BuildPositionRows(_quickPositions, true);
        }

        private void RefreshPro()
        {
            bool unlocked = S.Economy.ProIndicatorsUnlocked;
            _proLockNote.text = unlocked ? "" :
                "🔒 Indicators + trendline drawing need a Gaming PC (Phone → Shop → PC).";
            _chart.ShowSma = unlocked && _showSma;
            _chart.ShowEma = unlocked && _showEma;
            _chart.ShowRsi = unlocked && _showRsi;
            if (!unlocked) _chart.DrawMode = false;

            _proPrice.text = _symbol + " " + TradingEngine.Fmt(Cur, Cur.Mid) +
                             "  (" + (Cur.ChangePct >= 0 ? "+" : "") + Cur.ChangePct.ToString("F2") + "%)";
            _proLots.text = _lots.ToString("F2") + " lot";
            _proAccount.text = AccountText().Replace("\n", "   ");

            foreach (var s in S.Market.Symbols)
            {
                Text label;
                if (_watchLabels.TryGetValue(s.Def.Symbol, out label))
                {
                    label.text = s.Def.Symbol + "  " + TradingEngine.Fmt(s, s.Mid) + "  " +
                                 (s.ChangePct >= 0 ? "+" : "") + s.ChangePct.ToString("F2") + "%";
                    label.color = s.Def.Symbol == _symbol ? Theme.Accent :
                                  s.ChangePct >= 0 ? Theme.Green : Theme.Red;
                }
            }
            _proWatchlist.parent.parent.gameObject.SetActive(S.Economy.MonitorCount >= 2);

            int count = _tf == Timeframe.D1 ? 60 : _tf == Timeframe.H1 ? 96 : 110;
            var candles = S.Market.GetCandles(_symbol, _tf, count);
            _chart.PriceLines.Clear();
            foreach (var p in S.Trading.Positions)
            {
                if (p.Symbol != _symbol) continue;
                _chart.PriceLines.Add(new PriceLine(p.EntryPrice, Theme.Blue));
                if (p.StopLoss > 0) _chart.PriceLines.Add(new PriceLine(p.StopLoss, Theme.Red));
                if (p.TakeProfit > 0) _chart.PriceLines.Add(new PriceLine(p.TakeProfit, Theme.Green));
            }
            _chart.SetData(candles, Indicators.Sma(candles, 20), Indicators.Ema(candles, 20), Indicators.Rsi(candles, 14));
            if (candles.Count > 0)
            {
                double hi = double.MinValue, lo = double.MaxValue;
                foreach (var c in candles) { hi = Math.Max(hi, c.High); lo = Math.Min(lo, c.Low); }
                _chartMinMax.text = "H " + hi.ToString("F" + Cur.Def.Digits) + "   L " + lo.ToString("F" + Cur.Def.Digits);
            }

            BuildDepth();
            if (_historyTab) BuildHistoryRows(_proPositions);
            else BuildPositionRows(_proPositions, true);
        }

        private void BuildDepth()
        {
            UiFactory.ClearChildren(_proDepth);
            var s = Cur;
            for (int i = 5; i >= 1; i--)
            {
                double price = s.Ask + s.Spread * i * 0.6;
                double size = 0.4 + ((i * 37) % 10) / 3.0;
                DepthRow(price, size, Theme.Red);
            }
            var midRow = UiFactory.Row(_proDepth, 30, Theme.Panel);
            var midText = UiFactory.Label(midRow.transform, "— " + TradingEngine.Fmt(s, s.Mid) + " —", 19, Theme.Accent, TextAnchor.MiddleCenter, true);
            UiFactory.Place(UiFactory.Rect(midText.gameObject), 0, 0, 1, 1);
            for (int i = 1; i <= 5; i++)
            {
                double price = s.Bid - s.Spread * i * 0.6;
                double size = 0.4 + ((i * 53) % 10) / 3.0;
                DepthRow(price, size, Theme.Green);
            }
        }

        private void DepthRow(double price, double size, Color color)
        {
            var row = UiFactory.Row(_proDepth, 30, new Color(0, 0, 0, 0.15f));
            var t = UiFactory.Label(row.transform,
                TradingEngine.Fmt(Cur, price) + "    " + size.ToString("F1") + " lot", 19, color, TextAnchor.MiddleCenter);
            UiFactory.Place(UiFactory.Rect(t.gameObject), 0, 0, 1, 1);
        }

        private void BuildPositionRows(RectTransform content, bool withPending)
        {
            UiFactory.ClearChildren(content);
            if (S.Trading.Positions.Count == 0 && (!withPending || S.Trading.Pending.Count == 0))
            {
                var row = UiFactory.Row(content, 52, new Color(0, 0, 0, 0.15f));
                var t = UiFactory.Label(row.transform, "No open positions. Pick a market and BUY or SELL.", 22, Theme.TextDim, TextAnchor.MiddleCenter);
                UiFactory.Place(UiFactory.Rect(t.gameObject), 0, 0, 1, 1, 10, 0, 10, 0);
                return;
            }
            foreach (var p in S.Trading.Positions)
            {
                var pos = p;
                double profit = S.Trading.ProfitOf(pos, S.Market);
                var row = UiFactory.Row(content, 62);
                string sltp = (pos.StopLoss > 0 ? " SL " + pos.StopLoss.ToString("F2") : "") +
                              (pos.TakeProfit > 0 ? " TP " + pos.TakeProfit.ToString("F2") : "");
                var t = UiFactory.Label(row.transform,
                    (pos.IsBuy ? "▲ BUY " : "▼ SELL ") + pos.Lots.ToString("F2") + " " + pos.Symbol +
                    " @ " + pos.EntryPrice.ToString("F2") + sltp + "\n" + UiFactory.SignedMoney(profit),
                    22, profit >= 0 ? Theme.Green : Theme.Red);
                UiFactory.Place(UiFactory.Rect(t.gameObject), 0, 0, 0.72f, 1, 12, 2, 0, 2);
                var closeBtn = UiFactory.Btn(row.transform, "Close", Theme.Red, () =>
                {
                    double realized = S.Trading.ClosePosition(S.Market, pos.Id);
                    _gm.Toast("Closed " + pos.Symbol + " " + UiFactory.SignedMoney(realized));
                    _gm.SaveGame();
                    Refresh();
                }, 22);
                UiFactory.Place(UiFactory.Rect(closeBtn.gameObject), 0.74f, 0.12f, 0.98f, 0.88f);
            }
            if (!withPending) return;
            foreach (var o in S.Trading.Pending)
            {
                var order = o;
                var row = UiFactory.Row(content, 54, Theme.Panel);
                var t = UiFactory.Label(row.transform,
                    "⏳ " + PendingName(order.OrderType) + " " + order.Lots.ToString("F2") + " " + order.Symbol +
                    " @ " + order.Price.ToString("F2"), 22, Theme.Accent);
                UiFactory.Place(UiFactory.Rect(t.gameObject), 0, 0, 0.72f, 1, 12, 2, 0, 2);
                var cancelBtn = UiFactory.Btn(row.transform, "Cancel", Theme.PanelLight, () =>
                {
                    S.Trading.CancelPending(order.Id);
                    _gm.Toast("Pending order cancelled");
                    _gm.SaveGame();
                    Refresh();
                }, 22);
                UiFactory.Place(UiFactory.Rect(cancelBtn.gameObject), 0.74f, 0.12f, 0.98f, 0.88f);
            }
        }

        private void BuildHistoryRows(RectTransform content)
        {
            UiFactory.ClearChildren(content);
            if (S.Trading.History.Count == 0)
            {
                var row = UiFactory.Row(content, 52, new Color(0, 0, 0, 0.15f));
                var t = UiFactory.Label(row.transform, "No closed trades yet.", 22, Theme.TextDim, TextAnchor.MiddleCenter);
                UiFactory.Place(UiFactory.Rect(t.gameObject), 0, 0, 1, 1);
                return;
            }
            for (int i = S.Trading.History.Count - 1; i >= 0; i--)
            {
                var h = S.Trading.History[i];
                var row = UiFactory.Row(content, 46, new Color(0, 0, 0, 0.15f));
                var t = UiFactory.Label(row.transform,
                    (h.Direction > 0 ? "BUY " : "SELL ") + h.Lots.ToString("F2") + " " + h.Symbol +
                    "  " + h.EntryPrice.ToString("F2") + " → " + h.ExitPrice.ToString("F2") +
                    "  (" + h.CloseReason + ")   " + UiFactory.SignedMoney(h.Profit),
                    21, h.Profit >= 0 ? Theme.Green : Theme.Red);
                UiFactory.Place(UiFactory.Rect(t.gameObject), 0, 0, 1, 1, 12, 0, 12, 0);
            }
        }
    }
}
