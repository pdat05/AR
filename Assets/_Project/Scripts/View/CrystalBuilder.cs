using System.Collections.Generic;
using MoleculeAR.Core;
using UnityEngine;

namespace MoleculeAR.View
{
    /// <summary>
    /// Tinh thể NaCl CR-01: lưới 3 × 3 × 3, 14 Na⁺ và 13 Cl⁻ xen kẽ. Tỉ lệ 1 Å = 0,015 m.
    /// Mô hình rỗng: bán kính ion nhân 0,5 và có các thanh mảnh nối ion lân cận để thấy mạng (mục 4.2).
    /// Mô hình đặc: đúng bán kính ion nên các ion trái dấu chạm nhau, không có thanh nối.
    /// Chạm một ion thì ion đó và các ion trái dấu gần nhất sáng lên, phần còn lại mờ đi.
    /// </summary>
    public sealed class CrystalBuilder : MonoBehaviour
    {
        public const float RadiusFactor = 0.5f;
        const float SolidFactor = 1f;
        /// <summary>Nghiêng sẵn để nhìn từ trên xuống 45° vẫn thấy ion ở tâm, không bị ion phía trước che.</summary>
        static readonly Quaternion Tilt = Quaternion.Euler(12f, 27f, 0f);

        public bool ShowLattice = true;

        sealed class Ion
        {
            public CrystalLayout.Site Site;
            public AtomView View;
            public float Radius;
        }

        /// <summary>Ion vừa chọn và số ion trái dấu gần nhất của nó.</summary>
        public struct Selection
        {
            public string IonId, NeighborIonId;
            public int Neighbors;
            /// <summary>Đủ 6 ion gần nhất: chỉ có ở ion giữa mô hình.</summary>
            public bool IsComplete => Neighbors == 6;
        }

        readonly List<Ion> _ions = new List<Ion>();
        readonly List<(BondView View, int A, int B)> _bonds = new List<(BondView, int, int)>();
        MoleculeDatabase _db;
        Transform _content;

        public bool IsShown => _content != null;
        public bool Solid { get; private set; }

        public void Build(MoleculeDatabase db)
        {
            Clear();
            _db = db;
            _content = new GameObject("Crystal").transform;
            _content.SetParent(transform, false);
            ApplyView();
            var f = ViewFactory.Ensure();
            foreach (var s in CrystalLayout.Generate(db.Crystal))
            {
                var v = f.Atom(_content);
                v.transform.localPosition = new Vector3(s.Position.X, s.Position.Y, s.Position.Z);
                _ions.Add(new Ion { Site = s, View = v });
            }
            if (ShowLattice)
            {
                var grey = new Color(0.8f, 0.8f, 0.8f);
                for (int a = 0; a < _ions.Count; a++)
                for (int b = a + 1; b < _ions.Count; b++)
                {
                    if (!Adjacent(_ions[a].Site, _ions[b].Site)) continue;
                    var bond = f.Bond(_content);
                    bond.Setup(_ions[a].View.transform.localPosition, _ions[b].View.transform.localPosition, 1, grey, grey, Vector3.up);
                    _bonds.Add((bond, a, b));
                }
            }
            var label = f.Charge(_content);
            label.Setup("Tinh thể NaCl: 14 Na⁺, 13 Cl⁻", new Vector3(0, 5.6f, 0), Color.white, 6f);
            SetSolid(false);
        }

        static bool Adjacent(CrystalLayout.Site a, CrystalLayout.Site b) =>
            Mathf.Abs(a.I - b.I) + Mathf.Abs(a.J - b.J) + Mathf.Abs(a.K - b.K) == 1;

        /// <summary>Đổi giữa mô hình đặc và mô hình rỗng. Bỏ chọn ion đang chọn.</summary>
        public void SetSolid(bool solid)
        {
            if (_content == null) return;
            Solid = solid;
            foreach (var ion in _ions)
            {
                var data = _db.Ions[ion.Site.IonId];
                ion.Radius = data.Radius * (solid ? SolidFactor : RadiusFactor);
                ion.View.Setup(data.El, ion.Radius, data.Label);
            }
            foreach (var b in _bonds) b.View.gameObject.SetActive(!solid);
            ClearSelection();
        }

        /// <summary>Chọn ion bị tia (từ camera qua ngón tay) chạm vào trước nhất. False nếu không chạm ion nào.</summary>
        public bool TrySelect(Ray worldRay, out Selection selection)
        {
            selection = default;
            if (_content == null) return false;
            // Đưa tia về hệ trục của tinh thể (Å) rồi cắt với từng khối cầu: ion không có collider.
            var o = _content.InverseTransformPoint(worldRay.origin);
            var d = _content.InverseTransformVector(worldRay.direction).normalized;
            int best = -1;
            float bestT = float.MaxValue;
            for (int i = 0; i < _ions.Count; i++)
            {
                var to = _ions[i].View.transform.localPosition - o;
                float along = Vector3.Dot(to, d);
                float off2 = to.sqrMagnitude - along * along, r = _ions[i].Radius;
                if (along <= 0f || off2 > r * r) continue;
                float t = along - Mathf.Sqrt(r * r - off2);
                if (t < bestT) { bestT = t; best = i; }
            }
            if (best < 0) return false;
            selection = Select(best);
            return true;
        }

        Selection Select(int index)
        {
            var chosen = _ions[index];
            int neighbors = 0;
            foreach (var ion in _ions)
            {
                bool near = Adjacent(ion.Site, chosen.Site);
                if (near) neighbors++;
                ion.View.SetAlpha(near || ion == chosen ? 1f : 0.12f);
                ion.View.SetLabelVisible(near || ion == chosen);
            }
            foreach (var b in _bonds) b.View.SetAlpha(b.A == index || b.B == index ? 1f : 0.12f);
            bool even = chosen.Site.IonId == _db.Crystal.EvenIon;
            return new Selection
            {
                IonId = chosen.Site.IonId, Neighbors = neighbors, NeighborIonId = even ? _db.Crystal.OddIon : _db.Crystal.EvenIon,
            };
        }

        public void ClearSelection()
        {
            foreach (var ion in _ions) { ion.View.SetAlpha(1f); ion.View.SetLabelVisible(false); }
            foreach (var b in _bonds) b.View.SetAlpha(1f);
        }

        void LateUpdate()
        {
            if (_content != null) ApplyView();
        }

        void ApplyView()
        {
            _content.localRotation = MoleculeRenderer.UserRotation * Tilt;
            _content.localScale = Vector3.one * (MoleculeRenderer.CrystalScale * MoleculeRenderer.UserZoom);
        }

        public void Clear()
        {
            _ions.Clear();
            foreach (var b in _bonds) b.View.gameObject.SetActive(true);
            _bonds.Clear();
            if (_content == null) return;
            ViewFactory.Ensure().ReleaseTree(_content);
            Destroy(_content.gameObject);
            _content = null;
        }
    }
}
