using UnityEngine;

namespace MoleculeAR.View
{
    /// <summary>Prefab 5 "DativeArrow": thân trụ, đầu nón, chỉ từ nguyên tử cho sang nguyên tử nhận.</summary>
    public sealed class DativeArrow : MonoBehaviour
    {
        public MeshRenderer Shaft, Head;
        public static readonly Color ArrowColor = new Color(1f, 0.75f, 0.1f);

        public static DativeArrow Create(Transform parent = null)
        {
            var go = new GameObject("DativeArrow");
            go.transform.SetParent(parent, false);
            var view = go.AddComponent<DativeArrow>();

            var shaft = new GameObject("Shaft");
            shaft.transform.SetParent(go.transform, false);
            shaft.AddComponent<MeshFilter>().sharedMesh = MeshLibrary.Cylinder;
            view.Shaft = shaft.AddComponent<MeshRenderer>();
            view.Shaft.sharedMaterial = MaterialLibrary.Unlit;

            var head = new GameObject("Head");
            head.transform.SetParent(go.transform, false);
            head.AddComponent<MeshFilter>().sharedMesh = MeshLibrary.Cone;
            view.Head = head.AddComponent<MeshRenderer>();
            view.Head.sharedMaterial = MaterialLibrary.Unlit;
            return view;
        }

        /// <summary>Đặt mũi tên song song liên kết, lệch ra một bên để không che trụ liên kết.</summary>
        public void Setup(Vector3 donor, Vector3 acceptor, float donorRadius, float acceptorRadius, Vector3 sideOffset)
        {
            var dir = (acceptor - donor).normalized;
            var start = donor + dir * donorRadius * 0.6f + sideOffset;
            var end = acceptor - dir * acceptorRadius * 0.6f + sideOffset;
            float len = Vector3.Distance(start, end);
            float headLen = Mathf.Min(0.18f, len * 0.35f);
            var rot = Quaternion.FromToRotation(Vector3.up, dir);

            Shaft.transform.localPosition = start;
            Shaft.transform.localRotation = rot;
            Shaft.transform.localScale = new Vector3(0.03f, len - headLen, 0.03f);
            Head.transform.localPosition = end - dir * headLen;
            Head.transform.localRotation = rot;
            Head.transform.localScale = new Vector3(0.08f, headLen, 0.08f);
            MaterialLibrary.SetColor(Shaft, ArrowColor);
            MaterialLibrary.SetColor(Head, ArrowColor);
        }
    }
}
