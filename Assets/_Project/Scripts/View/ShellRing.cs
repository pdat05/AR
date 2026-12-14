using System.Collections.Generic;
using UnityEngine;

namespace MoleculeAR.View
{
    /// <summary>
    /// Prefab 4 "ShellRing": vòng tròn mảnh cho một lớp electron. Tham số: bán kính, số electron.
    /// Electron xếp đều trên vòng và quay chậm; lớp ngoài cùng có thể đánh dấu chỗ trống còn thiếu tới octet.
    /// </summary>
    public sealed class ShellRing : MonoBehaviour
    {
        public MeshRenderer Ring;
        [SerializeField] List<ElectronDot> _dots = new List<ElectronDot>();
        public const float DefaultSpeed = 20f;
        public float DegreesPerSecond = DefaultSpeed;
        static readonly Color RingColor = new Color(0.7f, 0.82f, 1f, 0.06f);

        public static ShellRing Create(Transform parent = null)
        {
            var go = new GameObject("ShellRing");
            go.transform.SetParent(parent, false);
            var view = go.AddComponent<ShellRing>();
            var ring = new GameObject("Ring");
            ring.transform.SetParent(go.transform, false);
            ring.AddComponent<MeshFilter>().sharedMesh = MeshLibrary.Ring;
            view.Ring = ring.AddComponent<MeshRenderer>();
            view.Ring.sharedMaterial = MaterialLibrary.Glow;   // trong suốt: vòng quỹ đạo chỉ hiện mờ, không át electron
            view.SetRingAlpha(1f);
            return view;
        }

        /// <param name="radius">Bán kính vòng (Å)</param>
        /// <param name="electrons">Số electron trên lớp</param>
        /// <param name="emptySlots">Số chỗ còn thiếu (vẽ chấm mờ), chỉ dùng cho lớp ngoài cùng</param>
        public void Setup(float radius, int electrons, int emptySlots = 0)
        {
            DegreesPerSecond = DefaultSpeed; // vòng lấy lại từ pool có thể đang dừng hoặc mờ
            SetRingAlpha(1f);
            Ring.transform.localScale = new Vector3(radius, radius, radius);
            int total = electrons + emptySlots;
            while (_dots.Count < total) _dots.Add(ElectronDot.Create(transform));
            for (int i = 0; i < _dots.Count; i++)
            {
                bool active = i < total;
                _dots[i].gameObject.SetActive(active);
                if (!active) continue;
                // Xếp theo cặp như sơ đồ Lewis khi có từ 5 electron, ngược lại xếp đều.
                float angle = total <= 4 ? i * 360f / total : (i / 2) * 360f / Mathf.Ceil(total / 2f) + (i % 2 == 0 ? -9f : 9f);
                var pos = Quaternion.Euler(0, angle, 0) * Vector3.right * radius;
                bool empty = i >= electrons;
                _dots[i].Setup(pos, empty ? new Color(1f, 1f, 1f, 0.25f) : ElectronDot.Default, empty ? 0.05f : 0.07f);
            }
        }

        /// <summary>Độ đậm của vòng quỹ đạo, 1 là bình thường.</summary>
        public void SetRingAlpha(float a) => MaterialLibrary.SetColor(Ring, new Color(RingColor.r, RingColor.g, RingColor.b, RingColor.a * a));

        /// <summary>Vị trí thế giới của chấm thứ i: electron trước, rồi tới các chỗ trống.</summary>
        public Vector3 DotPosition(int i) => _dots[i].transform.position;

        /// <summary>Ẩn hiện một chấm khi electron đó đang bay.</summary>
        public void SetDotVisible(int i, bool visible) => _dots[i].gameObject.SetActive(visible);

        void Update() => transform.Rotate(0f, DegreesPerSecond * Time.deltaTime, 0f, Space.Self);
    }
}
