using MoleculeAR.AR;
using MoleculeAR.Core;
using TMPro;
using UnityEngine;

namespace MoleculeAR.View
{
    /// <summary>Prefab 1 "Atom": khối cầu và nhãn hướng về camera. Tham số: nguyên tố, màu, bán kính (Å).</summary>
    public sealed class AtomView : MonoBehaviour
    {
        public MeshRenderer Sphere;
        public TextMeshPro Label;

        public Element Element { get; private set; }

        Color _color = Color.white;
        float _alpha = 1f;

        public static AtomView Create(Transform parent = null)
        {
            var go = new GameObject("Atom");
            go.transform.SetParent(parent, false);
            var view = go.AddComponent<AtomView>();

            var sphere = new GameObject("Sphere");
            sphere.transform.SetParent(go.transform, false);
            sphere.AddComponent<MeshFilter>().sharedMesh = MeshLibrary.Sphere;
            view.Sphere = sphere.AddComponent<MeshRenderer>();
            view.Sphere.sharedMaterial = MaterialLibrary.Opaque;
            view.Sphere.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            view.Label = UIFactory.CreateWorldLabel(go.transform, "Label", 3f);
            return view;
        }

        public void Setup(Element e, float radiusAngstrom, string labelOverride = null, string colorOverride = null)
        {
            Element = e;
            var info = Elements.Info(e);
            Sphere.transform.localScale = Vector3.one * radiusAngstrom;
            _color = (colorOverride ?? info.ColorHex).ToColor();
            ApplyColor();
            SetLabelVisible(true); // view lấy lại từ pool có thể đang tắt nhãn (tinh thể)
            if (Label != null)
            {
                Label.text = labelOverride ?? info.Symbol;
                Label.transform.localPosition = new Vector3(0, radiusAngstrom + 0.22f, 0);
                Label.color = Color.white;
            }
        }

        public void SetAlpha(float a)
        {
            if (Mathf.Approximately(a, _alpha)) return;
            _alpha = a;
            Sphere.sharedMaterial = a < 0.999f ? MaterialLibrary.Fade : MaterialLibrary.Opaque;
            ApplyColor();
            if (Label != null) Label.alpha = a;
        }

        public void SetLabelVisible(bool v) { if (Label != null) Label.gameObject.SetActive(v); }

        void ApplyColor()
        {
            var c = _color;
            c.a = _alpha;
            MaterialLibrary.SetColor(Sphere, c);
        }
    }
}
