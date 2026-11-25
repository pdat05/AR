using System.Collections.Generic;
using UnityEngine;

namespace MoleculeAR.View
{
    /// <summary>
    /// Prefab 2 "Bond": một trụ, nhân bản theo bậc liên kết (mục 4.2).
    /// Bán kính 0,08 Å; liên kết đôi lệch ±0,12 Å, liên kết ba 0 và ±0,16 Å, vuông góc trục.
    /// Mỗi nửa trụ lấy màu của nguyên tử ở đầu đó.
    /// </summary>
    public sealed class BondView : MonoBehaviour
    {
        public const float Radius = 0.08f;
        public const float DoubleOffset = 0.12f;
        public const float TripleOffset = 0.16f;

        [SerializeField] List<MeshRenderer> _halves = new List<MeshRenderer>();
        public int Order { get; private set; }

        public static BondView Create(Transform parent = null)
        {
            var go = new GameObject("Bond");
            go.transform.SetParent(parent, false);
            var view = go.AddComponent<BondView>();
            view.EnsureCylinders(6);
            return view;
        }

        void EnsureCylinders(int count)
        {
            while (_halves.Count < count)
            {
                var c = new GameObject("Cylinder" + _halves.Count);
                c.transform.SetParent(transform, false);
                c.AddComponent<MeshFilter>().sharedMesh = MeshLibrary.Cylinder;
                var r = c.AddComponent<MeshRenderer>();
                r.sharedMaterial = MaterialLibrary.Opaque;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _halves.Add(r);
            }
        }

        /// <param name="a">Đầu A, tọa độ cục bộ (Å)</param>
        /// <param name="b">Đầu B</param>
        /// <param name="order">Bậc liên kết 1..3</param>
        /// <param name="planeHint">Hướng gợi ý để đặt các trụ của liên kết bội (ví dụ trục Y của phân tử phẳng)</param>
        public void Setup(Vector3 a, Vector3 b, int order, Color colorA, Color colorB, Vector3 planeHint)
        {
            Order = Mathf.Clamp(order, 1, 3);
            EnsureCylinders(6);
            var axis = b - a;
            float len = axis.magnitude;
            var dir = len > 1e-5f ? axis / len : Vector3.up;
            var side = Vector3.Cross(dir, planeHint);
            if (side.sqrMagnitude < 1e-4f) side = Vector3.Cross(dir, Vector3.forward);
            if (side.sqrMagnitude < 1e-4f) side = Vector3.Cross(dir, Vector3.right);
            side = Vector3.Cross(side.normalized, dir).normalized; // trong mặt phẳng (dir, planeHint)

            float[] offsets = Order == 1 ? new[] { 0f } : Order == 2 ? new[] { -DoubleOffset, DoubleOffset } : new[] { -TripleOffset, 0f, TripleOffset };
            float radius = Order == 1 ? Radius : Radius * 0.7f;
            var rot = Quaternion.FromToRotation(Vector3.up, dir);
            var mid = (a + b) * 0.5f;
            for (int i = 0; i < _halves.Count; i++)
            {
                bool active = i < offsets.Length * 2;
                _halves[i].gameObject.SetActive(active);
                if (!active) continue;
                int k = i / 2;
                bool first = i % 2 == 0;
                var o = side * offsets[k];
                var t = _halves[i].transform;
                t.localPosition = (first ? a : mid) + o;
                t.localRotation = rot;
                t.localScale = new Vector3(radius, len * 0.5f, radius);
                MaterialLibrary.SetColor(_halves[i], first ? colorA : colorB);
            }
        }

        public void SetAlpha(float alpha)
        {
            foreach (var r in _halves)
            {
                r.sharedMaterial = alpha < 0.999f ? MaterialLibrary.Fade : MaterialLibrary.Opaque;
                var mpb = new MaterialPropertyBlock();
                r.GetPropertyBlock(mpb);
                var c = mpb.GetColor(MaterialLibrary.BaseColorId);
                c.a = alpha;
                mpb.SetColor(MaterialLibrary.BaseColorId, c);
                r.SetPropertyBlock(mpb);
            }
        }
    }
}
