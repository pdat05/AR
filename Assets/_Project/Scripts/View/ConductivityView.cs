using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MoleculeAR.View
{
    /// <summary>
    /// Hoạt động thử tính dẫn điện (bài 11 mục III, SAMPLES / conductUI / testSample trong demo): bóng đèn và 3 mẫu.
    /// Bấm một mẫu thì đèn sáng nếu mẫu dẫn điện, kèm lời giải thích. Thử đủ 3 mẫu thì gọi onFinished đúng một lần.
    /// Không dùng thẻ AR.
    /// </summary>
    public sealed class ConductivityView : MonoBehaviour
    {
        static readonly (string Name, bool Conducts, string Why)[] Samples =
        {
            ("Dung dịch nước đường", false, "Phân tử đường không phân li thành ion."),
            ("Muối ăn khan", false, "Ở thể rắn, các ion không di chuyển tự do."),
            ("Dung dịch muối ăn bão hoà", true, "Các ion Na⁺ và Cl⁻ chuyển động tự do trong nước."),
        };

        /// <summary>Tỉ lệ từ khung SVG 90 × 110 của demo sang đơn vị canvas.</summary>
        const float S = 2.6f;
        static readonly Color GlowColor = UIFactory.Hex("#ffd84d");
        static readonly Color LitGlass = UIFactory.Hex("#fff3a8");
        static readonly Color SelBorder = UIFactory.Hex("#84c2f8");

        sealed class Option
        {
            public Image Row, Key;
            public Outline[] RowLines, KeyLines;
            public TextMeshProUGUI KeyText;
        }

        Image _glow, _glass;
        TextMeshProUGUI _result, _why;
        readonly List<Option> _options = new List<Option>();
        readonly HashSet<int> _tested = new HashSet<int>();
        Action _onFinished;

        /// <summary>Đã thử đủ 3 mẫu.</summary>
        public bool Finished { get; private set; }

        public static ConductivityView Create(RectTransform parent, Action onFinished)
        {
            var card = UIFactory.CardBox(parent, "Conductivity", 40, 18);
            card.GetComponent<VerticalLayoutGroup>().childAlignment = TextAnchor.UpperCenter;
            var view = card.gameObject.AddComponent<ConductivityView>();
            view._onFinished = onFinished;
            view.BuildBulb(card);
            view._result = UIFactory.Label(card, "Chọn một mẫu để thử", UIFactory.FontBody, Weight.Black, TextAlignmentOptions.Center);
            view._why = UIFactory.Label(card, "", UIFactory.FontTiny, Weight.Bold, TextAlignmentOptions.Center, UIFactory.Text3);
            view._why.gameObject.SetActive(false);
            for (int k = 0; k < Samples.Length; k++) view.AddOption(card, k);
            return view;
        }

        void BuildBulb(RectTransform card)
        {
            var bulb = UIFactory.Empty(card, "Bulb");
            UIFactory.Size(bulb, 110 * S, 110 * S);
            var circle = UIFactory.IconSprite("circle");
            _glow = Shape(bulb, "Glow", 45, 42, 80, 80, GlowColor, circle);
            SetAlpha(_glow, 0f);
            Shape(bulb, "GlassRim", 45, 42, 58, 58, UIFactory.Hex("#c9cfdb"), circle);
            _glass = Shape(bulb, "Glass", 45, 42, 52, 52, Color.white, circle);
            Shape(bulb, "Base", 45, 77, 24, 18, UIFactory.Hex("#9aa3b5"), UIFactory.Rounded(3 * S));
            Shape(bulb, "LegL", 40, 97, 4, 22, UIFactory.Hex("#6b7387"), null);
            Shape(bulb, "LegR", 50, 97, 4, 22, UIFactory.Hex("#6b7387"), null);
        }

        /// <summary>Đặt hình theo toạ độ SVG của demo (tâm cx, cy tính từ góc trên trái khung 90 × 110).</summary>
        static Image Shape(RectTransform parent, string name, float cx, float cy, float w, float h, Color color, Sprite sprite)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            if (sprite != null && sprite.border != Vector4.zero) img.type = Image.Type.Sliced;
            img.color = color;
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            rt.sizeDelta = new Vector2(w, h) * S;
            rt.anchoredPosition = new Vector2((cx - 45) * S, -cy * S);
            return img;
        }

        void AddOption(RectTransform card, int k)
        {
            var o = new Option();
            o.Row = UIFactory.Box(card, "Sample " + (k + 1), UIFactory.Surface, 44);
            o.Row.raycastTarget = true;
            o.RowLines = Border(o.Row, UIFactory.Line);
            var btn = o.Row.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => Test(k));
            var h = UIFactory.Horizontal(o.Row.rectTransform, 30, 0, false);
            UIFactory.Pad(h, 36, 36, 30, 30);
            h.childAlignment = TextAnchor.MiddleLeft;
            h.childForceExpandHeight = false;

            o.Key = UIFactory.Box(o.Row.transform, "Key", UIFactory.Surface, 24);
            o.KeyLines = Border(o.Key, UIFactory.Line);
            var kl = o.Key.gameObject.AddComponent<LayoutElement>();
            kl.minWidth = kl.preferredWidth = 80;
            kl.minHeight = kl.preferredHeight = 80;
            o.KeyText = UIFactory.Label(o.Key.transform, (k + 1).ToString(), UIFactory.FontSmall, Weight.Black, TextAlignmentOptions.Center, UIFactory.Text3);
            UIFactory.Anchor(o.KeyText.rectTransform, 0, 0, 1, 1);

            var text = UIFactory.Label(o.Row.transform, Samples[k].Name, UIFactory.FontBody, Weight.Bold, TextAlignmentOptions.Left);
            var tl = text.gameObject.AddComponent<LayoutElement>();
            tl.flexibleWidth = 1;
            _options.Add(o);
        }

        static Outline[] Border(Image img, Color c)
        {
            var a = img.gameObject.AddComponent<Outline>();
            a.effectDistance = new Vector2(4, -4);
            var b = img.gameObject.AddComponent<Outline>();
            b.effectDistance = new Vector2(-4, 4);
            a.effectColor = b.effectColor = c;
            return new[] { a, b };
        }

        /// <summary>Thử một mẫu: đèn sáng nếu dẫn điện, mẫu đã thử đổi màu (xanh lá nếu dẫn điện, xanh dương nếu không).</summary>
        public void Test(int k)
        {
            var s = Samples[k];
            _tested.Add(k);
            SetAlpha(_glow, s.Conducts ? 0.7f : 0f);
            _glass.color = s.Conducts ? LitGlass : Color.white;
            _result.text = s.Conducts ? "Đèn sáng: dẫn điện" : "Đèn không sáng: không dẫn điện";
            _result.color = s.Conducts ? UIFactory.GreenDark : UIFactory.Text3;
            _why.text = s.Why;
            _why.gameObject.SetActive(true);

            var o = _options[k];
            o.Row.color = s.Conducts ? UIFactory.GreenSoft : UIFactory.PrimarySoft;
            foreach (var l in o.RowLines) l.effectColor = s.Conducts ? UIFactory.Green : SelBorder;
            foreach (var l in o.KeyLines) l.effectColor = s.Conducts ? UIFactory.Green : UIFactory.Primary;
            o.KeyText.color = s.Conducts ? UIFactory.GreenDark : UIFactory.Primary;

            if (_tested.Count == Samples.Length && !Finished)
            {
                Finished = true;
                _onFinished?.Invoke();
            }
        }

        static void SetAlpha(Graphic g, float a)
        {
            var c = g.color;
            c.a = a;
            g.color = c;
        }
    }
}
