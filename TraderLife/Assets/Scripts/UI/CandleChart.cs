// TRADER LIFE - Candlestick chart as a custom UGUI Graphic.
// Draws grid, candles, last-price line, SMA/EMA overlays, RSI subplot,
// position entry/SL/TP lines, user trendlines (drag to draw) and a crosshair.
using System;
using System.Collections.Generic;
using TraderLife.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TraderLife.UI
{
    public class TrendLine
    {
        public int IndexA, IndexB;
        public double PriceA, PriceB;
    }

    public class PriceLine
    {
        public double Price;
        public Color Color;
        public PriceLine(double price, Color color) { Price = price; Color = color; }
    }

    public class CandleChart : Graphic, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public List<Candle> Candles = new List<Candle>();
        public double[] Sma, Ema, Rsi;
        public bool ShowSma, ShowEma, ShowRsi;
        public readonly List<TrendLine> TrendLines = new List<TrendLine>();
        public readonly List<PriceLine> PriceLines = new List<PriceLine>();
        public bool DrawMode;
        public Action<string> OnCrosshair; // formatted price readout

        private double _minPrice, _maxPrice;
        private bool _drawing;
        private TrendLine _tempLine;
        private Vector2 _crosshair;
        private bool _hasCrosshair;

        private static readonly Color Up = new Color(0.15f, 0.78f, 0.45f);
        private static readonly Color Down = new Color(0.92f, 0.32f, 0.35f);
        private static readonly Color Grid = new Color(1f, 1f, 1f, 0.08f);
        private static readonly Color SmaColor = new Color(1f, 0.72f, 0.2f);
        private static readonly Color EmaColor = new Color(0.35f, 0.65f, 1f);
        private static readonly Color RsiColor = new Color(0.75f, 0.5f, 1f);

        public void SetData(List<Candle> candles, double[] sma, double[] ema, double[] rsi)
        {
            Candles = candles; Sma = sma; Ema = ema; Rsi = rsi;
            ComputeRange();
            SetVerticesDirty();
        }

        private float ChartHeight { get { return rectTransform.rect.height * (ShowRsi ? 0.80f : 1f); } }

        private void ComputeRange()
        {
            _minPrice = double.MaxValue; _maxPrice = double.MinValue;
            foreach (var c in Candles)
            {
                if (c.Low < _minPrice) _minPrice = c.Low;
                if (c.High > _maxPrice) _maxPrice = c.High;
            }
            if (Candles.Count == 0) { _minPrice = 0; _maxPrice = 1; return; }
            double pad = (_maxPrice - _minPrice) * 0.08 + 1e-9;
            _minPrice -= pad; _maxPrice += pad;
        }

        private float XForIndex(int i)
        {
            var r = rectTransform.rect;
            if (Candles.Count <= 1) return r.xMin + r.width / 2f;
            return r.xMin + r.width * (i + 0.5f) / Candles.Count;
        }

        private float YForPrice(double price)
        {
            var r = rectTransform.rect;
            float top = r.yMax;
            float h = ChartHeight;
            double t = (price - _minPrice) / Math.Max(1e-9, _maxPrice - _minPrice);
            return top - h + (float)t * h;
        }

        private double PriceForY(float y)
        {
            var r = rectTransform.rect;
            float top = r.yMax; float h = ChartHeight;
            double t = (y - (top - h)) / Math.Max(1f, h);
            return _minPrice + t * (_maxPrice - _minPrice);
        }

        private int IndexForX(float x)
        {
            var r = rectTransform.rect;
            int i = (int)((x - r.xMin) / Math.Max(1f, r.width) * Candles.Count);
            return Mathf.Clamp(i, 0, Math.Max(0, Candles.Count - 1));
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (Candles.Count == 0) return;
            var r = rectTransform.rect;

            // Grid
            for (int i = 0; i <= 4; i++)
            {
                float y = r.yMax - ChartHeight * i / 4f;
                Quad(vh, r.xMin, y - 0.5f, r.xMax, y + 0.5f, Grid);
            }
            for (int i = 0; i <= 6; i++)
            {
                float x = r.xMin + r.width * i / 6f;
                Quad(vh, x - 0.5f, r.yMax - ChartHeight, x + 0.5f, r.yMax, Grid);
            }

            // Candles
            float slot = r.width / Candles.Count;
            float bodyW = Mathf.Max(2f, slot * 0.68f);
            for (int i = 0; i < Candles.Count; i++)
            {
                var c = Candles[i];
                Color col = c.Close >= c.Open ? Up : Down;
                float x = XForIndex(i);
                Quad(vh, x - 0.75f, YForPrice(c.Low), x + 0.75f, YForPrice(c.High), col); // wick
                float yO = YForPrice(c.Open), yC = YForPrice(c.Close);
                Quad(vh, x - bodyW / 2f, Mathf.Min(yO, yC), x + bodyW / 2f, Mathf.Max(yO, yC) + 1f, col); // body
            }

            // Indicators
            if (ShowSma && Sma != null) Polyline(vh, Sma, SmaColor, 2f);
            if (ShowEma && Ema != null) Polyline(vh, Ema, EmaColor, 2f);

            // Position / SL / TP lines
            foreach (var pl in PriceLines)
            {
                float y = YForPrice(pl.Price);
                if (y < r.yMax - ChartHeight || y > r.yMax) continue;
                DashedLine(vh, r.xMin, r.xMax, y, pl.Color);
            }

            // Last price line
            float lastY = YForPrice(Candles[Candles.Count - 1].Close);
            DashedLine(vh, r.xMin, r.xMax, lastY, new Color(1f, 1f, 1f, 0.55f));

            // Trendlines
            foreach (var tl in TrendLines) DrawTrendLine(vh, tl, Theme.Accent);
            if (_tempLine != null) DrawTrendLine(vh, _tempLine, Color.white);

            // RSI subplot
            if (ShowRsi && Rsi != null)
            {
                float rsiTop = r.yMax - ChartHeight - 6f;
                float rsiH = r.height * 0.16f;
                Quad(vh, r.xMin, rsiTop - rsiH, r.xMax, rsiTop, new Color(1f, 1f, 1f, 0.04f));
                foreach (double level in new[] { 30.0, 70.0 })
                {
                    float y = rsiTop - rsiH + (float)(level / 100.0) * rsiH;
                    DashedLine(vh, r.xMin, r.xMax, y, new Color(1f, 1f, 1f, 0.25f));
                }
                Vector2 prev = Vector2.zero; bool hasPrev = false;
                for (int i = 0; i < Rsi.Length && i < Candles.Count; i++)
                {
                    if (double.IsNaN(Rsi[i])) { hasPrev = false; continue; }
                    var p = new Vector2(XForIndex(i), rsiTop - rsiH + (float)(Rsi[i] / 100.0) * rsiH);
                    if (hasPrev) Segment(vh, prev, p, 2f, RsiColor);
                    prev = p; hasPrev = true;
                }
            }

            // Crosshair
            if (_hasCrosshair && !DrawMode)
            {
                Quad(vh, _crosshair.x - 0.5f, r.yMin, _crosshair.x + 0.5f, r.yMax, new Color(1f, 1f, 1f, 0.3f));
                Quad(vh, r.xMin, _crosshair.y - 0.5f, r.xMax, _crosshair.y + 0.5f, new Color(1f, 1f, 1f, 0.3f));
            }
        }

        private void DrawTrendLine(VertexHelper vh, TrendLine tl, Color col)
        {
            var a = new Vector2(XForIndex(tl.IndexA), YForPrice(tl.PriceA));
            var b = new Vector2(XForIndex(tl.IndexB), YForPrice(tl.PriceB));
            Segment(vh, a, b, 2.5f, col);
        }

        private void Polyline(VertexHelper vh, double[] values, Color col, float width)
        {
            Vector2 prev = Vector2.zero; bool hasPrev = false;
            for (int i = 0; i < values.Length && i < Candles.Count; i++)
            {
                if (double.IsNaN(values[i])) { hasPrev = false; continue; }
                var p = new Vector2(XForIndex(i), YForPrice(values[i]));
                if (hasPrev) Segment(vh, prev, p, width, col);
                prev = p; hasPrev = true;
            }
        }

        private void DashedLine(VertexHelper vh, float x0, float x1, float y, Color col)
        {
            for (float x = x0; x < x1; x += 14f)
                Quad(vh, x, y - 0.75f, Mathf.Min(x + 8f, x1), y + 0.75f, col);
        }

        private void Quad(VertexHelper vh, float x0, float y0, float x1, float y1, Color col)
        {
            int start = vh.currentVertCount;
            vh.AddVert(new Vector3(x0, y0), col, Vector2.zero);
            vh.AddVert(new Vector3(x0, y1), col, Vector2.zero);
            vh.AddVert(new Vector3(x1, y1), col, Vector2.zero);
            vh.AddVert(new Vector3(x1, y0), col, Vector2.zero);
            vh.AddTriangle(start, start + 1, start + 2);
            vh.AddTriangle(start, start + 2, start + 3);
        }

        private void Segment(VertexHelper vh, Vector2 a, Vector2 b, float width, Color col)
        {
            Vector2 dir = (b - a).normalized;
            Vector2 n = new Vector2(-dir.y, dir.x) * width * 0.5f;
            int start = vh.currentVertCount;
            vh.AddVert(a - n, col, Vector2.zero);
            vh.AddVert(a + n, col, Vector2.zero);
            vh.AddVert(b + n, col, Vector2.zero);
            vh.AddVert(b - n, col, Vector2.zero);
            vh.AddTriangle(start, start + 1, start + 2);
            vh.AddTriangle(start, start + 2, start + 3);
        }

        // ------------------------------------------------------------ input
        private Vector2 LocalPoint(PointerEventData e)
        {
            Vector2 local;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, e.position, e.pressEventCamera, out local);
            return local;
        }

        public void OnPointerDown(PointerEventData e)
        {
            var p = LocalPoint(e);
            if (DrawMode)
            {
                _drawing = true;
                _tempLine = new TrendLine { IndexA = IndexForX(p.x), PriceA = PriceForY(p.y), IndexB = IndexForX(p.x), PriceB = PriceForY(p.y) };
            }
            else
            {
                _hasCrosshair = true; _crosshair = p;
                ReportCrosshair(p);
            }
            SetVerticesDirty();
        }

        public void OnDrag(PointerEventData e)
        {
            var p = LocalPoint(e);
            if (_drawing && _tempLine != null)
            {
                _tempLine.IndexB = IndexForX(p.x);
                _tempLine.PriceB = PriceForY(p.y);
            }
            else { _hasCrosshair = true; _crosshair = p; ReportCrosshair(p); }
            SetVerticesDirty();
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (_drawing && _tempLine != null)
            {
                if (_tempLine.IndexA != _tempLine.IndexB) TrendLines.Add(_tempLine);
                _tempLine = null;
                _drawing = false;
            }
            SetVerticesDirty();
        }

        private void ReportCrosshair(Vector2 p)
        {
            if (OnCrosshair == null || Candles.Count == 0) return;
            int i = IndexForX(p.x);
            var c = Candles[i];
            OnCrosshair("O " + c.Open.ToString("F2") + "  H " + c.High.ToString("F2") +
                        "  L " + c.Low.ToString("F2") + "  C " + c.Close.ToString("F2"));
        }
    }
}
