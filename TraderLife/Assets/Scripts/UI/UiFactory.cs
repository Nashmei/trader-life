// TRADER LIFE - Code-built UGUI helpers. No prefabs, no TextMeshPro:
// everything is constructed at runtime so the project needs zero scene setup.
using System;
using UnityEngine;
using UnityEngine.UI;

namespace TraderLife.UI
{
    public static class Theme
    {
        public static readonly Color Ink = new Color(0.10f, 0.11f, 0.16f, 1f);
        public static readonly Color Panel = new Color(0.13f, 0.15f, 0.22f, 0.97f);
        public static readonly Color PanelLight = new Color(0.19f, 0.22f, 0.32f, 1f);
        public static readonly Color Accent = new Color(1.00f, 0.72f, 0.20f, 1f);   // gold
        public static readonly Color Green = new Color(0.16f, 0.72f, 0.42f, 1f);
        public static readonly Color Red = new Color(0.88f, 0.30f, 0.32f, 1f);
        public static readonly Color Blue = new Color(0.25f, 0.55f, 0.95f, 1f);
        public static readonly Color TextMain = new Color(0.96f, 0.97f, 1f, 1f);
        public static readonly Color TextDim = new Color(0.68f, 0.72f, 0.82f, 1f);
        public static readonly Color ChartBg = new Color(0.07f, 0.08f, 0.12f, 1f);
    }

    public static class UiFactory
    {
        private static Font _font;
        public static Font Font
        {
            get
            {
                if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return _font;
            }
        }

        public static RectTransform Rect(GameObject go) { return go.GetComponent<RectTransform>(); }

        /// <summary>Anchor + offset placement in one call. Offsets are left,bottom,right,top insets.</summary>
        public static RectTransform Place(RectTransform rt, float minX, float minY, float maxX, float maxY,
                                          float left = 0, float bottom = 0, float right = 0, float top = 0)
        {
            rt.anchorMin = new Vector2(minX, minY);
            rt.anchorMax = new Vector2(maxX, maxY);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        public static GameObject Panel(Transform parent, string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            go.GetComponent<Image>().color = color;
            return go;
        }

        public static Text Label(Transform parent, string text, int size = 28, Color? color = null,
                                 TextAnchor align = TextAnchor.MiddleLeft, bool bold = false)
        {
            var go = new GameObject("Label", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.font = Font;
            t.text = text;
            t.fontSize = size;
            t.color = color ?? Theme.TextMain;
            t.alignment = align;
            t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        public static Button Btn(Transform parent, string label, Color color, Action onClick, int fontSize = 26)
        {
            var go = new GameObject("Btn_" + label, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            go.GetComponent<Image>().color = color;
            var btn = go.GetComponent<Button>();
            var colors = btn.colors;
            colors.highlightedColor = Color.Lerp(color, Color.white, 0.18f);
            colors.pressedColor = Color.Lerp(color, Color.black, 0.18f);
            colors.disabledColor = new Color(0.35f, 0.37f, 0.42f, 0.7f);
            btn.colors = colors;
            if (onClick != null) btn.onClick.AddListener(() => onClick());
            var t = Label(go.transform, label, fontSize, Color.white, TextAnchor.MiddleCenter, true);
            Place(Rect(t.gameObject), 0, 0, 1, 1, 6, 2, 6, 2);
            return btn;
        }

        public static InputField Input(Transform parent, string placeholder, string initial = "")
        {
            var go = new GameObject("Input", typeof(RectTransform), typeof(Image), typeof(InputField));
            go.transform.SetParent(parent, false);
            go.GetComponent<Image>().color = new Color(0.08f, 0.09f, 0.14f, 1f);
            var field = go.GetComponent<InputField>();
            var text = Label(go.transform, initial, 26, Theme.TextMain, TextAnchor.MiddleLeft);
            Place(Rect(text.gameObject), 0, 0, 1, 1, 12, 2, 12, 2);
            var ph = Label(go.transform, placeholder, 24, Theme.TextDim, TextAnchor.MiddleLeft);
            Place(Rect(ph.gameObject), 0, 0, 1, 1, 12, 2, 12, 2);
            field.textComponent = text;
            field.placeholder = ph;
            field.text = initial;
            return field;
        }

        /// <summary>Horizontal stat bar. Returns the fill Image (set fillAmount 0..1).</summary>
        public static Image Bar(Transform parent, Color fillColor)
        {
            var bg = Panel(parent, "BarBg", new Color(0.05f, 0.06f, 0.09f, 0.9f));
            var fillGo = new GameObject("BarFill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(bg.transform, false);
            var fill = fillGo.GetComponent<Image>();
            fill.color = fillColor;
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillAmount = 1f;
            Place(Rect(fillGo), 0, 0, 1, 1, 2, 2, 2, 2);
            return fill;
        }

        /// <summary>Vertical scroll list. Add rows to the returned content transform.</summary>
        public static RectTransform ScrollList(Transform parent, float spacing = 8)
        {
            var go = new GameObject("Scroll", typeof(RectTransform), typeof(Image), typeof(ScrollRect));
            go.transform.SetParent(parent, false);
            go.GetComponent<Image>().color = new Color(0, 0, 0, 0.18f);
            var viewport = Panel(go.transform, "Viewport", new Color(0, 0, 0, 0));
            viewport.AddComponent<Mask>().showMaskGraphic = false;
            Place(Rect(viewport), 0, 0, 1, 1);
            var content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            content.transform.SetParent(viewport.transform, false);
            var crt = Rect(content);
            crt.anchorMin = new Vector2(0, 1); crt.anchorMax = new Vector2(1, 1);
            crt.pivot = new Vector2(0.5f, 1f);
            crt.offsetMin = new Vector2(0, 0); crt.offsetMax = new Vector2(0, 0);
            var layout = content.GetComponent<VerticalLayoutGroup>();
            layout.spacing = spacing;
            layout.padding = new RectOffset(10, 10, 10, 10);
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = go.GetComponent<ScrollRect>();
            scroll.content = crt;
            scroll.viewport = Rect(viewport);
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            return crt;
        }

        /// <summary>Fixed-height row inside a ScrollList content.</summary>
        public static GameObject Row(Transform content, float height, Color? color = null)
        {
            var go = Panel(content, "Row", color ?? Theme.PanelLight);
            var le = go.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            le.minHeight = height;
            return go;
        }

        public static void ClearChildren(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--)
                UnityEngine.Object.Destroy(t.GetChild(i).gameObject);
        }

        public static string Money(double v)
        {
            return (v < 0 ? "-$" : "$") + Math.Abs(v).ToString("N2");
        }

        public static string SignedMoney(double v)
        {
            return (v >= 0 ? "+$" : "-$") + Math.Abs(v).ToString("N2");
        }
    }
}
