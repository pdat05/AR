using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MoleculeAR.View
{
    /// <summary>Độ đậm chữ (Nunito Regular / Bold / Black).</summary>
    public enum Weight { Regular, Bold, Black }

    /// <summary>Kiểu nút: màu mặt nút và màu đáy đổ bóng.</summary>
    public enum ButtonStyle { Primary, Green, Red, Yellow, White, Ghost }

    /// <summary>
    /// Hệ thống giao diện dùng chung: nền sáng, thẻ trắng bo tròn, nút "bấm được" có đáy đậm,
    /// chữ Nunito cỡ lớn. Canvas tham chiếu 1080 × 1920.
    /// </summary>
    public static class UIFactory
    {
        // ---------- Bảng màu ----------
        public static readonly Color Bg = Hex("#f6f7fb");
        public static readonly Color Surface = Color.white;
        public static readonly Color Line = Hex("#e6e8ef");
        public static readonly Color Line2 = Hex("#d3d7e2");
        public static readonly Color Text = Hex("#1f2433");
        public static readonly Color Text2 = Hex("#5d6578");
        public static readonly Color Text3 = Hex("#8d94a6");
        public static readonly Color Primary = Hex("#1f8fff"), PrimaryDark = Hex("#1673d6"), PrimarySoft = Hex("#e6f2ff");
        public static readonly Color Green = Hex("#3cc13b"), GreenDark = Hex("#2f9e2e"), GreenSoft = Hex("#e3f8e1");
        public static readonly Color Yellow = Hex("#ffc31f"), YellowDark = Hex("#e0a400"), YellowSoft = Hex("#fff5d6");
        public static readonly Color Red = Hex("#ff5a5f"), RedDark = Hex("#e0393f"), RedSoft = Hex("#ffe7e8");
        public static readonly Color Purple = Hex("#8b5cf6"), PurpleDark = Hex("#6f42d8"), PurpleSoft = Hex("#f0eaff");
        public static readonly Color Orange = Hex("#ff8a3d"), OrangeDark = Hex("#e86f1f"), OrangeSoft = Hex("#fff0e5");

        public static Color Warn => YellowDark;

        // ---------- Cỡ chữ (đơn vị canvas 1080 × 1920) ----------
        public const float FontTitle = 72, FontH2 = 56, FontH3 = 50, FontBody = 44, FontSmall = 38, FontTiny = 32, FontButton = 46;

        const string FontKey = "set.font";
        static float _fontScale;

        /// <summary>Hệ số cỡ chữ người học chọn ở Cài đặt (Vừa 1, Lớn 1,15), lưu trên máy. Đổi xong phải dựng lại màn hình đang mở.</summary>
        public static float FontScale
        {
            get
            {
                if (_fontScale <= 0f) _fontScale = Mathf.Clamp(PlayerPrefs.GetFloat(FontKey, 1f), 1f, 1.15f);
                return _fontScale;
            }
            set
            {
                _fontScale = value;
                PlayerPrefs.SetFloat(FontKey, value);
                PlayerPrefs.Save();
            }
        }

        public static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.magenta;

        // ---------- Canvas ----------

        public static Canvas CreateCanvas(string name, int sortOrder = 0)
        {
            EnsureEventSystem();
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortOrder;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.matchWidthOrHeight = 0f; // theo chiều rộng: chữ luôn to như nhau trên mọi điện thoại dọc
            go.AddComponent<SafeArea>();
            return canvas;
        }

        public static void EnsureEventSystem()
        {
            if (UnityEngine.Object.FindAnyObjectByType<EventSystem>() != null) return;
            var es = new GameObject("EventSystem", typeof(EventSystem));
#if INPUT_SYSTEM
            es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
            es.AddComponent<StandaloneInputModule>();
#endif
        }

        // ---------- Bố cục ----------

        public static RectTransform Rect(GameObject go)
        {
            var rt = go.GetComponent<RectTransform>();
            return rt != null ? rt : go.AddComponent<RectTransform>();
        }

        public static RectTransform Anchor(RectTransform rt, float xMin, float yMin, float xMax, float yMax, float pad = 0)
        {
            rt.anchorMin = new Vector2(xMin, yMin);
            rt.anchorMax = new Vector2(xMax, yMax);
            rt.offsetMin = new Vector2(pad, pad);
            rt.offsetMax = new Vector2(-pad, -pad);
            return rt;
        }

        public static RectTransform Empty(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return Rect(go);
        }

        public static VerticalLayoutGroup Vertical(RectTransform rt, float spacing = 24, int pad = 0, bool expandHeight = false, TextAnchor align = TextAnchor.UpperLeft)
        {
            if (!rt.TryGetComponent<VerticalLayoutGroup>(out var v)) v = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = spacing;
            v.padding = new RectOffset(pad, pad, pad, pad);
            v.childControlWidth = true;
            v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = expandHeight;
            v.childAlignment = align;
            return v;
        }

        public static HorizontalLayoutGroup Horizontal(RectTransform rt, float spacing = 20, int pad = 0, bool expandWidth = true)
        {
            var h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = spacing;
            h.padding = new RectOffset(pad, pad, pad, pad);
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = expandWidth;
            h.childForceExpandHeight = true;
            h.childAlignment = TextAnchor.MiddleCenter;
            return h;
        }

        public static LayoutElement Size(Component c, float minHeight = -1, float preferredHeight = -1, float flexibleHeight = -1)
        {
            if (!c.TryGetComponent<LayoutElement>(out var le)) le = c.gameObject.AddComponent<LayoutElement>();
            le.minHeight = minHeight;
            le.preferredHeight = preferredHeight;
            le.flexibleHeight = flexibleHeight;
            return le;
        }

        public static LayoutElement Width(Component c, float preferred, float flexible = -1)
        {
            if (!c.TryGetComponent<LayoutElement>(out var le)) le = c.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = preferred;
            le.minWidth = preferred;
            le.flexibleWidth = flexible;
            return le;
        }

        /// <summary>Đặt padding cho layout group có sẵn (trái, phải, trên, dưới).</summary>
        public static void Pad(LayoutGroup g, int left, int right, int top, int bottom) => g.padding = new RectOffset(left, right, top, bottom);

        // ---------- Khối hình ----------

        /// <summary>Khối màu bo tròn (radius theo đơn vị canvas).</summary>
        public static Image Box(Transform parent, string name, Color color, float radius = 48)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = Rounded(radius);
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 1f;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>Thẻ trắng có viền xám nhạt, chứa một cột dọc.</summary>
        public static RectTransform CardBox(Transform parent, string name, int pad = 40, float spacing = 16, Color? fill = null, bool border = true)
        {
            var img = Box(parent, name, fill ?? Surface, 48);
            if (border)
            {
                var o = img.gameObject.AddComponent<Outline>();
                o.effectColor = Line;
                o.effectDistance = new Vector2(4, -4);
                var o2 = img.gameObject.AddComponent<Outline>();
                o2.effectColor = Line;
                o2.effectDistance = new Vector2(-4, 4);
            }
            var rt = img.rectTransform;
            Vertical(rt, spacing, pad);
            return rt;
        }

        /// <summary>Đổ bóng mềm phía dưới (thẻ nổi trên camera).</summary>
        public static void Float(Graphic g)
        {
            var s = g.gameObject.AddComponent<Shadow>();
            s.effectColor = new Color(0, 0, 0, 0.18f);
            s.effectDistance = new Vector2(0, -10);
        }

        // ---------- Chữ ----------

        sealed class LineBreaks : ITextPreprocessor
        {
            public static readonly LineBreaks Shared = new LineBreaks();
            public string PreprocessText(string text) => Core.TextFlow.Tidy(text);
        }

        public static TextMeshProUGUI Label(Transform parent, string text, float size = FontBody, Weight weight = Weight.Regular,
            TextAlignmentOptions align = TextAlignmentOptions.TopLeft, Color? color = null)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<TextMeshProUGUI>();
            t.font = FontLibrary.Get(weight);
            t.textPreprocessor = LineBreaks.Shared; // áp cho cả chữ gán lại sau này
            t.text = text;
            t.fontSize = size * FontScale;
            t.alignment = align;
            t.color = color ?? Text;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.lineSpacing = -4;
            t.raycastTarget = false;
            return t;
        }

        /// <summary>Tên cũ: Label(parent, text, size, bold, align, color).</summary>
        public static TextMeshProUGUI Label(Transform parent, string text, float size, bool bold,
            TextAlignmentOptions align = TextAlignmentOptions.TopLeft, Color? color = null) =>
            Label(parent, text, size, bold ? Weight.Bold : Weight.Regular, align, color);

        // ---------- Icon ----------

        static readonly Dictionary<string, Sprite> _icons = new Dictionary<string, Sprite>();

        public static Sprite IconSprite(string name)
        {
            if (_icons.TryGetValue(name, out var s) && s != null) return s;
            s = Resources.Load<Sprite>("Icons/" + name);
            if (s == null)
            {
                var tex = Resources.Load<Texture2D>("Icons/" + name);
                if (tex != null) s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
            }
            _icons[name] = s;
            return s;
        }

        public static Image Icon(Transform parent, string name, float size, Color color)
        {
            var go = new GameObject("Icon " + name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = IconSprite(name);
            img.preserveAspect = true;
            img.color = color;
            img.raycastTarget = false;
            var le = go.AddComponent<LayoutElement>();
            le.preferredWidth = le.minWidth = size;
            le.preferredHeight = le.minHeight = size;
            le.flexibleWidth = 0;
            ((RectTransform)go.transform).sizeDelta = new Vector2(size, size);
            return img;
        }

        /// <summary>Ô vuông bo tròn có icon ở giữa (dùng cho ô chế độ học).</summary>
        public static Image IconTile(Transform parent, string icon, Color bg, Color fg, float size = 130)
        {
            var box = Box(parent, "IconTile", bg, 40);
            var le = box.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = le.minWidth = size;
            le.preferredHeight = le.minHeight = size;
            le.flexibleWidth = 0;
            var img = Icon(box.transform, icon, size * 0.6f, fg);
            Anchor((RectTransform)img.transform, 0.2f, 0.2f, 0.8f, 0.8f);
            return box;
        }

        // ---------- Nút ----------

        public static (Color face, Color bottom, Color text) Colors(ButtonStyle s)
        {
            switch (s)
            {
                case ButtonStyle.Primary: return (Primary, PrimaryDark, Color.white);
                case ButtonStyle.Green: return (Green, GreenDark, Color.white);
                case ButtonStyle.Red: return (Red, RedDark, Color.white);
                case ButtonStyle.Yellow: return (Yellow, YellowDark, Text);
                case ButtonStyle.Ghost: return (new Color(1, 1, 1, 0), new Color(0, 0, 0, 0), Primary);
                default: return (Surface, Line2, Text);
            }
        }

        /// <summary>Nút "bấm được": mặt nút màu đặc, đáy đậm hơn; khi bấm mặt nút lún xuống.</summary>
        public static Button Button(Transform parent, string text, Action onClick, ButtonStyle style = ButtonStyle.Primary,
            float fontSize = FontButton, float height = 150, bool upper = false)
        {
            var (face, bottom, textColor) = Colors(style);
            var img = Box(parent, "Button: " + text, face, 44);
            img.raycastTarget = true;
            var btn = img.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            if (onClick != null) btn.onClick.AddListener(() => onClick());
            var depth = img.gameObject.AddComponent<Shadow>();
            depth.effectColor = bottom;
            depth.effectDistance = new Vector2(0, -12);
            if (style == ButtonStyle.White)
            {
                var o = img.gameObject.AddComponent<Outline>();
                o.effectColor = Line2;
                o.effectDistance = new Vector2(4, 4);
            }
            img.gameObject.AddComponent<PressEffect>().Depth = depth;
            var label = Label(img.transform, upper ? text.ToUpperInvariant() : text, fontSize, Weight.Black, TextAlignmentOptions.Center, textColor);
            label.name = "Label";
            Anchor(label.rectTransform, 0, 0, 1, 1, 12);
            var le = img.gameObject.AddComponent<LayoutElement>();
            le.minHeight = height;
            le.preferredHeight = height;
            return btn;
        }

        /// <summary>Tên cũ: Button(parent, text, onClick, color, fontSize).</summary>
        public static Button Button(Transform parent, string text, Action onClick, Color? color, float fontSize = FontButton)
        {
            var style = color == null ? ButtonStyle.Primary
                : color.Value == Red ? ButtonStyle.Red
                : color.Value == Green ? ButtonStyle.Green
                : color.Value == Primary ? ButtonStyle.Primary
                : color.Value == Yellow || color.Value == YellowDark ? ButtonStyle.Yellow
                : ButtonStyle.White;
            return Button(parent, text, onClick, style, fontSize, fontSize * 3f);
        }

        static TextMeshProUGUI ButtonLabel(Button b)
        {
            var tr = b.transform.Find("Label");
            if (tr != null && tr.TryGetComponent<TextMeshProUGUI>(out var t)) return t;
            return b.GetComponentInChildren<TextMeshProUGUI>(true);
        }

        public static void SetButtonText(Button b, string text)
        {
            var t = ButtonLabel(b);
            if (t != null) t.text = text;
        }

        public static void SetButtonStyle(Button b, ButtonStyle style)
        {
            var (face, bottom, textColor) = Colors(style);
            b.GetComponent<Image>().color = face;
            if (b.TryGetComponent<PressEffect>(out var press) && press.Depth != null) press.Depth.effectColor = bottom;
            var t = ButtonLabel(b);
            if (t != null) t.color = textColor;
        }

        /// <summary>Nút tròn trắng nổi trên camera (đóng, đồ thị, xoay…).</summary>
        public static Button RoundButton(Transform parent, string icon, Action onClick, float size = 130, string text = null)
        {
            var img = Box(parent, "Round " + icon, new Color(1, 1, 1, 0.97f), size / 2);
            img.raycastTarget = true;
            Float(img);
            var btn = img.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            if (onClick != null) btn.onClick.AddListener(() => onClick());
            img.gameObject.AddComponent<PressEffect>();
            var le = img.gameObject.AddComponent<LayoutElement>();
            le.minHeight = le.preferredHeight = size;
            if (text == null)
            {
                le.minWidth = le.preferredWidth = size;
                le.flexibleWidth = 0;
                var ic = Icon(img.transform, icon, size * 0.46f, Text);
                Anchor((RectTransform)ic.transform, 0.27f, 0.27f, 0.73f, 0.73f);
            }
            else
            {
                le.flexibleWidth = 0;
                var row = img.rectTransform;
                var h = Horizontal(row, 14, 0, false);
                Pad(h, 36, 36, 0, 0);
                if (!string.IsNullOrEmpty(icon)) Icon(row, icon, size * 0.4f, Text);
                var t = Label(row, text, FontSmall, Weight.Black, TextAlignmentOptions.Center);
                t.name = "Label";
                t.textWrappingMode = TextWrappingModes.NoWrap;
                var fit = img.gameObject.AddComponent<ContentSizeFitter>();
                fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            }
            return btn;
        }

        // ---------- Thanh tiến độ, nhập liệu, cuộn ----------

        /// <summary>Thanh tiến độ bo tròn; trả về Image phần đã đạt (đặt fillAmount 0..1).</summary>
        public static Image ProgressBar(Transform parent, Color track, Color fill, float height = 34)
        {
            var bg = Box(parent, "Progress", track, height / 2);
            Size(bg, height, height);
            var f = Box(bg.transform, "Fill", fill, height / 2);
            f.type = Image.Type.Filled;
            f.fillMethod = Image.FillMethod.Horizontal;
            f.sprite = Rounded(height / 2);
            f.fillAmount = 0f;
            Anchor(f.rectTransform, 0, 0, 1, 1);
            return f;
        }

        public static RectTransform ScrollList(Transform parent, string name, float spacing = 32, int pad = 0)
        {
            var root = Empty(parent, name);
            root.gameObject.AddComponent<RectMask2D>();
            var hit = root.gameObject.AddComponent<Image>();
            hit.color = new Color(0, 0, 0, 0);
            var scroll = root.gameObject.AddComponent<ScrollRect>();
            var content = Empty(root, "Content");
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(0.5f, 1);
            content.offsetMin = content.offsetMax = Vector2.zero;
            Vertical(content, spacing, pad);
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.viewport = root;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.scrollSensitivity = 40;
            return content;
        }

        // ---------- Nhắc nhanh ----------

        /// <summary>Khung tối ở đầu màn hình, tự tắt; câu dài hiện lâu hơn để kịp đọc.</summary>
        public static GameObject Toast(Transform parent, string message, float side)
        {
            var box = Box(parent, "Toast", Text, 40);
            var rt = box.rectTransform;
            Anchor(rt, 0, 1, 1, 1);
            rt.pivot = new Vector2(0.5f, 1);
            rt.offsetMin = new Vector2(side, 0);
            rt.offsetMax = new Vector2(-side, -40);
            Vertical(rt, 0, 40);
            box.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            Label(rt, message, FontSmall, Weight.Bold, TextAlignmentOptions.TopLeft, Color.white);
            UnityEngine.Object.Destroy(box.gameObject, Mathf.Clamp(message.Length * 0.05f, 2.4f, 8f));
            return box.gameObject;
        }

        // ---------- Hộp hỏi ----------

        /// <summary>Hộp trắng giữa màn hình trên nền mờ, các nút xếp dọc. Bấm nút nào cũng đóng hộp rồi mới chạy việc của nút.</summary>
        /// <param name="parent">Nên là canvas để nền mờ phủ kín màn hình.</param>
        /// <param name="body">Dựng nội dung nằm giữa tiêu đề và các nút.</param>
        public static GameObject Dialog(Transform parent, string title, Action<RectTransform> body,
            params (string Text, ButtonStyle Style, Action OnClick)[] buttons)
        {
            const float side = 54;
            var shade = Box(parent, "Dialog", new Color(0.06f, 0.08f, 0.12f, 0.5f), 4);
            shade.type = Image.Type.Simple;
            shade.sprite = null;
            shade.raycastTarget = true; // chặn chạm xuống trang phía sau
            Anchor(shade.rectTransform, 0, 0, 1, 1);
            var sheet = CardBox(shade.transform, "Sheet", 54, 30, null, false);
            Anchor(sheet, 0, 0.5f, 1, 0.5f);
            sheet.offsetMin = new Vector2(side, 0);
            sheet.offsetMax = new Vector2(-side, 0);
            sheet.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            Label(sheet, title, FontH2, Weight.Black);
            body(sheet);
            foreach (var (text, style, onClick) in buttons)
            {
                var run = onClick;
                Button(sheet, text, () => { UnityEngine.Object.Destroy(shade.gameObject); run?.Invoke(); }, style).name = "Dialog " + text;
            }
            return shade.gameObject;
        }

        // ---------- Nhãn 3D ----------

        /// <summary>Nhãn 3D trong không gian thế giới, luôn quay về camera.</summary>
        public static TextMeshPro CreateWorldLabel(Transform parent, string name, float fontSize)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TextMeshPro>();
            t.font = FontLibrary.Black;
            t.fontSize = fontSize;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.outlineWidth = 0.22f;
            t.outlineColor = new Color32(0, 0, 0, 210);
            t.rectTransform.sizeDelta = new Vector2(fontSize * 4f, fontSize * 0.6f);
            go.AddComponent<Billboard>();
            return t;
        }

        // ---------- Sprite bo góc tạo bằng code ----------

        static readonly Dictionary<int, Sprite> _rounded = new Dictionary<int, Sprite>();

        /// <summary>Sprite bo góc kiểu Sliced; radius tính theo đơn vị canvas.</summary>
        public static Sprite Rounded(float radius)
        {
            int r = Mathf.Clamp(Mathf.RoundToInt(radius), 4, 128);
            if (_rounded.TryGetValue(r, out var s) && s != null) return s;
            int size = r * 2 + 4;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Rounded" + r, filterMode = FilterMode.Bilinear };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Max(0, Mathf.Max(r - x, x - (size - 1 - r)));
                float dy = Mathf.Max(0, Mathf.Max(r - y, y - (size - 1 - r)));
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.Clamp01(r - d + 0.5f)));
            }
            tex.SetPixels32(px);
            tex.Apply();
            s = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, new Vector4(r + 1, r + 1, r + 1, r + 1));
            _rounded[r] = s;
            return s;
        }

        /// <summary>Tên cũ.</summary>
    }

    /// <summary>Hiệu ứng nút lún xuống khi bấm (đáy đổ bóng ngắn lại).</summary>
    public sealed class PressEffect : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public Shadow Depth;
        Vector2 _depth;
        bool _down;

        void Awake()
        {
            if (Depth != null) _depth = Depth.effectDistance;
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (_down) return;
            _down = true;
            transform.localScale = Vector3.one * 0.97f;
            if (Depth != null) { _depth = Depth.effectDistance; Depth.effectDistance = _depth * 0.35f; }
        }

        public void OnPointerUp(PointerEventData e) => Release();
        public void OnPointerExit(PointerEventData e) => Release();

        void Release()
        {
            if (!_down) return;
            _down = false;
            transform.localScale = Vector3.one;
            if (Depth != null) Depth.effectDistance = _depth;
        }
    }

    /// <summary>Giữ giao diện trong vùng an toàn (tai thỏ, thanh điều hướng).</summary>
    public sealed class SafeArea : MonoBehaviour
    {
        Rect _last;

        /// <summary>
        /// Áp vùng an toàn cho con trực tiếp tên "SafeRoot" (nếu có). App chạy dọc nên chỉ chừa trên/dưới
        /// (tai thỏ, thanh gạt), giữ full chiều ngang để thanh điều hướng không bị kéo lệch sang một bên.
        /// </summary>
        void Update()
        {
            var area = Screen.safeArea;
            if (area == _last || Screen.width == 0 || Screen.height == 0) return;
            var root = transform.Find("SafeRoot") as RectTransform;
            if (root == null) return;
            _last = area;
            root.anchorMin = new Vector2(0f, area.yMin / Screen.height);
            root.anchorMax = new Vector2(1f, area.yMax / Screen.height);
            root.offsetMin = root.offsetMax = Vector2.zero;
        }
    }
}
