using System.Collections.Generic;
using UnityEngine;

namespace MoleculeAR.View
{
    /// <summary>Prefab 7 "HBondDash": các đoạn trụ ngắn nối H cho với nguyên tử nhận (không gian thế giới).</summary>
    public sealed class HBondDash : MonoBehaviour
    {
        [SerializeField] List<MeshRenderer> _segments = new List<MeshRenderer>();
        public static readonly Color DashColor = new Color(0.4f, 0.85f, 1f);

        public static HBondDash Create(Transform parent = null)
        {
            var go = new GameObject("HBondDash");
            go.transform.SetParent(parent, false);
            return go.AddComponent<HBondDash>();
        }

        /// <summary>Vẽ nét đứt giữa hai điểm thế giới; dash và gap tính theo mét.</summary>
        public void Setup(Vector3 from, Vector3 to, float radius = 0.0015f, float dash = 0.006f, float gap = 0.004f)
        {
            var dir = to - from;
            float len = dir.magnitude;
            if (len < 1e-4f) { gameObject.SetActive(false); return; }
            gameObject.SetActive(true);
            dir /= len;
            int count = Mathf.Max(1, Mathf.FloorToInt((len + gap) / (dash + gap)));
            while (_segments.Count < count)
            {
                var c = new GameObject("Dash" + _segments.Count);
                c.transform.SetParent(transform, false);
                c.AddComponent<MeshFilter>().sharedMesh = MeshLibrary.Cylinder;
                var r = c.AddComponent<MeshRenderer>();
                r.sharedMaterial = MaterialLibrary.Unlit;
                _segments.Add(r);
            }
            var rot = Quaternion.FromToRotation(Vector3.up, dir);
            for (int i = 0; i < _segments.Count; i++)
            {
                bool active = i < count;
                _segments[i].gameObject.SetActive(active);
                if (!active) continue;
                var t = _segments[i].transform;
                t.position = from + dir * (i * (dash + gap));
                t.rotation = rot;
                t.localScale = Vector3.one;
                var lossy = transform.lossyScale;
                float s = lossy.x > 1e-6f ? 1f / lossy.x : 1f;
                t.localScale = new Vector3(radius * s, Mathf.Min(dash, len - i * (dash + gap)) * s, radius * s);
                MaterialLibrary.SetColor(_segments[i], DashColor);
            }
        }
    }
}
