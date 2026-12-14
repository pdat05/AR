using MoleculeAR.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MoleculeAR.View
{
    /// <summary>
    /// Thanh hiệu độ âm điện từ 0 đến 3, vạch chia ở 0,4 và 1,7 (dchiBar trong demo/che-do-hoc.html, Bảng 12.1 SGK):
    /// dưới 0,4 là cộng hoá trị không phân cực, tới 1,7 là cộng hoá trị phân cực, từ 1,7 là ion.
    /// </summary>
    public sealed class DeltaChiBar : MonoBehaviour
    {
        const float Polar = 0.4f, Ionic = 1.7f, Max = 3f;

        TextMeshProUGUI _value, _kind, _note;
        RectTransform _marker;

        /// <summary>
        /// HF có Δχ ≈ 1,78 nhưng vẫn là liên kết cộng hoá trị, nên thanh này sẽ báo sai loại liên kết: chất cộng hoá trị vượt 1,7 thì không hiện.
        /// </summary>
        public static bool Fits(MoleculeData m) => m.MaxDeltaChi < Ionic;

        public static DeltaChiBar Create(Transform parent)
        {
            var root = UIFactory.Empty(parent, "DeltaChiBar");
            UIFactory.Vertical(root, 12);
            var b = root.gameObject.AddComponent<DeltaChiBar>();
            b.Build(root);
            return b;
        }

        void Build(RectTransform root)
        {
            var head = UIFactory.Empty(root, "Head");
            UIFactory.Horizontal(head, 16, 0, false).childForceExpandHeight = false;
            _value = UIFactory.Label(head, "", UIFactory.FontSmall, Weight.Black, TextAlignmentOptions.Left);
            _value.textWrappingMode = TextWrappingModes.NoWrap;
            _kind = UIFactory.Label(head, "", UIFactory.FontSmall, Weight.Black, TextAlignmentOptions.Right);
            UIFactory.Width(_kind, 0, 1);

            var bar = UIFactory.Empty(root, "Bar");
            UIFactory.Size(bar, 44, 44);
            Zone(bar, "Nonpolar", 0, Polar, UIFactory.Green);
            Zone(bar, "Polar", Polar, Ionic, UIFactory.Yellow);
            Zone(bar, "Ionic", Ionic, Max, UIFactory.Red);
            var marker = UIFactory.Box(bar, "Marker", UIFactory.Text, 8);
            _marker = marker.rectTransform;
            _marker.sizeDelta = new Vector2(16, 44);

            var ticks = UIFactory.Empty(root, "Ticks");
            float tickHeight = 46 * UIFactory.FontScale;
            UIFactory.Size(ticks, tickHeight, tickHeight);
            foreach (float v in new[] { 0f, Polar, Ionic, Max })
            {
                var t = UIFactory.Label(ticks, v.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ','), UIFactory.FontTiny, Weight.Bold,
                    v == 0f ? TextAlignmentOptions.Left : v == Max ? TextAlignmentOptions.Right : TextAlignmentOptions.Center, UIFactory.Text2);
                var rt = t.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(v / Max, 0.5f);
                rt.pivot = new Vector2(v == 0f ? 0f : v == Max ? 1f : 0.5f, 0.5f);
                rt.sizeDelta = new Vector2(100, tickHeight);
                rt.anchoredPosition = Vector2.zero;
            }
            _note = UIFactory.Label(root, "", UIFactory.FontTiny, Weight.Bold, TextAlignmentOptions.TopLeft, UIFactory.OrangeDark);
        }

        static void Zone(RectTransform bar, string name, float from, float to, Color color)
        {
            var z = UIFactory.Box(bar, name, color, 6).rectTransform;
            UIFactory.Anchor(z, from / Max, 0.25f, to / Max, 0.75f);
        }

        /// <param name="note">Dòng giải thích thêm dưới thanh, null nếu không có.</param>
        public void Show(float deltaChi, string note = null)
        {
            _value.text = "Δχ = " + Number(deltaChi);
            _kind.text = deltaChi >= Ionic ? "Liên kết ion" : deltaChi >= Polar ? "Cộng hoá trị phân cực" : "Cộng hoá trị không phân cực";
            _kind.color = deltaChi >= Ionic ? UIFactory.RedDark : deltaChi >= Polar ? UIFactory.YellowDark : UIFactory.GreenDark;
            float x = Mathf.Clamp01(deltaChi / Max);
            _marker.anchorMin = _marker.anchorMax = new Vector2(x, 0.5f);
            _marker.anchoredPosition = Vector2.zero;
            _note.text = note ?? "";
            _note.gameObject.SetActive(!string.IsNullOrEmpty(note));
        }

        /// <summary>"0,96": hai chữ số thập phân, dấu phẩy kiểu Việt.</summary>
        public static string Number(float v) => v.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',');
    }
}
