using System.Collections.Generic;
using MoleculeAR.Core;
using UnityEngine;

namespace MoleculeAR.View
{
    /// <summary>
    /// Prefab 8 "CardHighlight": khung 4 góc quanh thẻ như Figma, màu theo trạng thái nhóm.
    /// Đặt làm con của thẻ (mặt thẻ là mặt phẳng XZ cục bộ).
    /// </summary>
    public sealed class CardHighlight : MonoBehaviour
    {
        [SerializeField] List<MeshRenderer> _bars = new List<MeshRenderer>();

        public static CardHighlight Create(Transform parent = null)
        {
            var go = new GameObject("CardHighlight");
            go.transform.SetParent(parent, false);
            var view = go.AddComponent<CardHighlight>();
            float half = CardCatalog.FaceSizeMeters * 0.5f + 0.004f;   // ngoài mép mặt thẻ ảo
            float arm = 0.018f, thick = 0.0025f;
            var corners = new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(1, 1), new Vector2(-1, 1) };
            foreach (var c in corners)
            {
                // Mỗi góc gồm một thanh ngang và một thanh dọc.
                view.AddBar(go.transform, new Vector3(c.x * (half - arm / 2), 0.001f, c.y * half), new Vector3(arm, 0.001f, thick));
                view.AddBar(go.transform, new Vector3(c.x * half, 0.001f, c.y * (half - arm / 2)), new Vector3(thick, 0.001f, arm));
            }
            return view;
        }

        void AddBar(Transform parent, Vector3 pos, Vector3 size)
        {
            var bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bar.name = "Corner";
            var col = bar.GetComponent<Collider>();
            if (Application.isPlaying) Destroy(col); else DestroyImmediate(col);
            bar.transform.SetParent(parent, false);
            bar.transform.localPosition = pos;
            bar.transform.localScale = size;
            var r = bar.GetComponent<MeshRenderer>();
            r.sharedMaterial = MaterialLibrary.Unlit;
            _bars.Add(r);
        }

        public void SetState(ValidationState state)
        {
            var c = ColorFor(state);
            foreach (var r in _bars) MaterialLibrary.SetColor(r, c);
        }

        public static Color ColorFor(ValidationState state)
        {
            switch (state)
            {
                case ValidationState.Valid: return new Color(0.2f, 0.9f, 0.4f);
                case ValidationState.Incomplete: return new Color(1f, 0.8f, 0.2f);
                case ValidationState.WrongStructure:
                case ValidationState.OverBonded: return new Color(1f, 0.3f, 0.3f);
                case ValidationState.Unsupported: return new Color(0.7f, 0.7f, 0.75f);
                default: return new Color(1f, 1f, 1f, 0.8f);
            }
        }
    }
}
