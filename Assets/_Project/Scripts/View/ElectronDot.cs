using UnityEngine;

namespace MoleculeAR.View
{
    /// <summary>Prefab 3 "ElectronDot": khối cầu nhỏ phát sáng nhẹ. Tham số: vị trí, màu.</summary>
    public sealed class ElectronDot : MonoBehaviour
    {
        public const float DefaultRadius = 0.06f;
        public MeshRenderer Renderer;

        public static ElectronDot Create(Transform parent = null)
        {
            var go = new GameObject("ElectronDot");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = MeshLibrary.Sphere;
            var dot = go.AddComponent<ElectronDot>();
            dot.Renderer = go.AddComponent<MeshRenderer>();
            dot.Renderer.sharedMaterial = MaterialLibrary.Glow;
            dot.Renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.transform.localScale = Vector3.one * DefaultRadius;
            return dot;
        }

        public void Setup(Vector3 localPosition, Color color, float radius = DefaultRadius)
        {
            transform.localPosition = localPosition;
            transform.localScale = Vector3.one * radius;
            MaterialLibrary.SetColor(Renderer, color);
        }

        public static readonly Color Default = new Color(1f, 0.92f, 0.35f, 0.95f);
        public static readonly Color Shared = new Color(0.35f, 0.9f, 1f, 0.95f);
    }
}
