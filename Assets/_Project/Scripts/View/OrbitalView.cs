using MoleculeAR.Core;
using UnityEngine;

namespace MoleculeAR.View
{
    /// <summary>
    /// Xen phủ orbital của bài 12 mục III: hai orbital trượt lại gần nhau tới khi xen phủ.
    /// "ss" (H₂), "sp" (HF), "pp" (Cl₂) xen phủ trục tạo σ; "pi" (N₂) hai orbital p song song xen phủ bên tạo π.
    /// Nhận góc xoay và phóng to của người dùng như MoleculeRenderer.
    /// </summary>
    public sealed class OrbitalView : MonoBehaviour
    {
        public const float Scale = 0.014f;
        /// <summary>Thứ tự vẽ của orbital, lớn hơn mọi phần của mặt thẻ.</summary>
        const int LobeOrder = 50;
        const float StartGap = 1.3f;
        public float SlideSeconds = 1.4f;

        static readonly Color LobeA = new Color(0.31f, 0.56f, 0.88f, 0.55f), LobeADark = new Color(0.16f, 0.36f, 0.72f, 0.55f);
        static readonly Color LobeB = new Color(0.98f, 0.62f, 0.25f, 0.55f), LobeBDark = new Color(0.80f, 0.40f, 0.12f, 0.55f);

        Transform _content, _left, _right;
        float _distance, _time;

        /// <summary>Mã phân tử đang hiện, null nếu không hiện.</summary>
        public string CurrentId { get; private set; }

        public void Show(MoleculeData m)
        {
            if (m == null || m.Overlap == null) { Clear(); return; }
            if (CurrentId == m.Id) return;
            Clear();
            CurrentId = m.Id;
            _content = new GameObject("Orbital").transform;
            _content.SetParent(transform, false);
            _left = Side("Left", m.Atoms[0].El);
            _right = Side("Right", m.Atoms[1].El);
            switch (m.Overlap)
            {
                case "ss":
                    Lobe(_left, Vector3.zero, Vector3.one * 0.8f, LobeA);
                    Lobe(_right, Vector3.zero, Vector3.one * 0.8f, LobeB);
                    _distance = 1.1f;
                    break;
                case "sp":
                    Lobe(_left, Vector3.zero, Vector3.one * 0.8f, LobeA);
                    POrbital(_right, Vector3.right, LobeB, LobeBDark);
                    _distance = 1.9f;
                    break;
                case "pp":
                    POrbital(_left, Vector3.right, LobeA, LobeADark);
                    POrbital(_right, Vector3.right, LobeB, LobeBDark);
                    _distance = 2.5f;
                    break;
                default: // "pi"
                    POrbital(_left, Vector3.up, LobeA, LobeADark);
                    POrbital(_right, Vector3.up, LobeB, LobeBDark);
                    _distance = 0.85f;
                    break;
            }
            var label = ViewFactory.Ensure().Charge(_content);
            label.Setup(m.Overlap == "pi" ? "liên kết π" : "liên kết σ", new Vector3(0f, m.Overlap == "pi" ? 2.0f : 1.5f, 0f), Color.white, 5f);
            _time = 0f;
            ApplyView();
            Apply(0f);
        }

        public void Clear()
        {
            CurrentId = null;
            if (_content == null) return;
            var f = ViewFactory.Ensure();
            f.ReleaseTree(_left);
            f.ReleaseTree(_right);
            f.ReleaseTree(_content);
            Destroy(_content.gameObject);
            _content = null;
        }

        Transform Side(string name, Element e)
        {
            var t = new GameObject(name).transform;
            t.SetParent(_content, false);
            var nucleus = ViewFactory.Ensure().Atom(t);
            nucleus.Setup(e, 0.12f);
            return t;
        }

        /// <summary>Orbital p: hai thuỳ hai bên hạt nhân, hai sắc độ.</summary>
        static void POrbital(Transform side, Vector3 axis, Color a, Color b)
        {
            var size = Vector3.one * 0.5f + new Vector3(Mathf.Abs(axis.x), Mathf.Abs(axis.y), Mathf.Abs(axis.z)) * 0.32f;
            Lobe(side, -axis * 0.8f, size, a);
            Lobe(side, axis * 0.8f, size, b);
        }

        static void Lobe(Transform parent, Vector3 center, Vector3 radius, Color color)
        {
            var go = new GameObject("Lobe");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            go.transform.localScale = radius;
            go.AddComponent<MeshFilter>().sharedMesh = MeshLibrary.Sphere;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = MaterialLibrary.Fade;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // Orbital trong suốt, không ghi độ sâu: vẽ sau mặt thẻ (thẻ đơn 0, thẻ ghép 10 trở lên) để mặt thẻ không đè lên vùng xen phủ.
            r.sortingOrder = LobeOrder;
            MaterialLibrary.SetColor(r, color);
        }

        void Update()
        {
            if (_content == null || _time >= SlideSeconds) return;
            _time += Time.deltaTime;
            Apply(Mathf.Clamp01(_time / SlideSeconds));
        }

        void LateUpdate()
        {
            if (_content != null) ApplyView();
        }

        void ApplyView()
        {
            _content.localRotation = MoleculeRenderer.UserRotation;
            _content.localScale = Vector3.one * (Scale * MoleculeRenderer.UserZoom);
        }

        void Apply(float t)
        {
            float half = (_distance + StartGap * (1f - Mathf.SmoothStep(0f, 1f, t))) * 0.5f;
            _left.localPosition = Vector3.left * half;
            _right.localPosition = Vector3.right * half;
        }
    }
}
