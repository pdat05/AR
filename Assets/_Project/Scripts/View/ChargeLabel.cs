using TMPro;
using UnityEngine;

namespace MoleculeAR.View
{
    /// <summary>Prefab 6 "ChargeLabel": nhãn điện tích ("+", "2−", "δ⁺", "δ⁻", "Sơ đồ ion").</summary>
    public sealed class ChargeLabel : MonoBehaviour
    {
        public TextMeshPro Text;

        public static ChargeLabel Create(Transform parent = null, float fontSize = DefaultSize)
        {
            var go = new GameObject("ChargeLabel");
            go.transform.SetParent(parent, false);
            var view = go.AddComponent<ChargeLabel>();
            view.Text = UIFactory.CreateWorldLabel(go.transform, "Text", fontSize);
            return view;
        }

        public const float DefaultSize = 3f;

        /// <summary>Luôn đặt lại cỡ chữ: nhãn lấy từ pool có thể đang giữ cỡ của lần dùng trước (tinh thể).</summary>
        public void Setup(string text, Vector3 localPosition, Color color, float fontSize = DefaultSize)
        {
            Text.fontSize = fontSize;
            Text.text = text;
            Text.color = color;
            transform.localPosition = localPosition;
        }

        public static readonly Color Positive = new Color(1f, 0.55f, 0.45f);
        public static readonly Color Negative = new Color(0.5f, 0.75f, 1f);

        /// <summary>"+", "2+", "−", "2−" theo cách ghi điện tích ion.</summary>
        public static string Format(int charge)
        {
            if (charge == 0) return "";
            string sign = charge > 0 ? "+" : "−";
            int n = Mathf.Abs(charge);
            return n == 1 ? sign : n + sign;
        }
    }
}
