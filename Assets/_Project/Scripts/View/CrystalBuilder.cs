using MoleculeAR.Core;
using UnityEngine;

namespace MoleculeAR.View
{
    /// <summary>
    /// Tinh thể NaCl CR-01: lưới 3 × 3 × 3, 14 Na⁺ và 13 Cl⁻ xen kẽ.
    /// Tỉ lệ 1 Å = 0,015 m, bán kính ion nhân 0,5 (mục 4.2). Có các thanh mảnh nối ion lân cận để thấy mạng.
    /// </summary>
    public sealed class CrystalBuilder : MonoBehaviour
    {
        public const float RadiusFactor = 0.5f;
        public bool ShowLattice = true;

        Transform _content;

        public void Build(MoleculeDatabase db)
        {
            Clear();
            _content = new GameObject("Crystal").transform;
            _content.SetParent(transform, false);
            _content.localScale = Vector3.one * MoleculeRenderer.CrystalScale;
            var f = ViewFactory.Ensure();
            var sites = CrystalLayout.Generate(db.Crystal);
            foreach (var s in sites)
            {
                var ion = db.Ions[s.IonId];
                var v = f.Atom(_content);
                v.Setup(ion.El, ion.Radius * RadiusFactor, ion.Label);
                v.SetLabelVisible(false);
                v.transform.localPosition = new Vector3(s.Position.X, s.Position.Y, s.Position.Z);
            }
            if (!ShowLattice) return;
            var grey = new Color(0.8f, 0.8f, 0.8f);
            foreach (var a in sites)
            foreach (var b in sites)
            {
                // Nối mỗi ion với láng giềng gần nhất theo +x, +y, +z.
                int di = b.I - a.I, dj = b.J - a.J, dk = b.K - a.K;
                if (di + dj + dk != 1 || di < 0 || dj < 0 || dk < 0) continue;
                var bond = f.Bond(_content);
                bond.Setup(new Vector3(a.Position.X, a.Position.Y, a.Position.Z), new Vector3(b.Position.X, b.Position.Y, b.Position.Z), 1, grey, grey, Vector3.up);
            }
            var label = f.Charge(_content);
            label.Text.fontSize = 6f;
            label.Setup("Tinh thể NaCl: 14 Na⁺, 13 Cl⁻", new Vector3(0, 4.3f, 0), Color.white);
        }

        public bool IsShown => _content != null;

        public void Clear()
        {
            if (_content == null) return;
            ViewFactory.Ensure().ReleaseTree(_content);
            Destroy(_content.gameObject);
            _content = null;
        }
    }
}
