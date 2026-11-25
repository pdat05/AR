using System.Collections.Generic;
using UnityEngine;

namespace MoleculeAR.View
{
    /// <summary>
    /// Mesh dựng sẵn theo ngân sách hiệu năng (mục 4.4): cầu 320 tam giác (dưới 500), trụ 12 cạnh.
    /// Kích thước đơn vị: cầu bán kính 1, trụ bán kính 1 cao 1 theo trục Y từ 0 đến 1.
    /// </summary>
    public static class MeshLibrary
    {
        static Mesh _sphere, _cylinder, _cone, _ring;

        // Ưu tiên mesh đã lưu trong Resources/Meshes (Setup Project tạo, để prefab giữ được tham chiếu).
        public static Mesh Sphere => _sphere ? _sphere : (_sphere = LoadOr("AtomSphere", () => BuildIcosphere(2)));
        public static Mesh Cylinder => _cylinder ? _cylinder : (_cylinder = LoadOr("BondCylinder", () => BuildCylinder(12)));
        public static Mesh Cone => _cone ? _cone : (_cone = LoadOr("ArrowCone", () => BuildCone(12)));
        /// <summary>Vòng tròn mảnh bán kính 1, tiết diện 0,015.</summary>
        public static Mesh Ring => _ring ? _ring : (_ring = LoadOr("ShellRing", () => BuildTorus(1f, 0.015f, 64, 6)));

        static Mesh LoadOr(string name, System.Func<Mesh> build)
        {
            var m = Resources.Load<Mesh>("Meshes/" + name);
            return m != null ? m : build();
        }

        public static Mesh BuildIcosphere(int subdivisions)
        {
            float t = (1f + Mathf.Sqrt(5f)) / 2f;
            var v = new List<Vector3>
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
            };
            for (int i = 0; i < v.Count; i++) v[i] = v[i].normalized;
            var f = new List<int>
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
            };
            for (int s = 0; s < subdivisions; s++)
            {
                var cache = new Dictionary<long, int>();
                int Mid(int a, int b)
                {
                    long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    if (cache.TryGetValue(key, out int idx)) return idx;
                    v.Add(((v[a] + v[b]) * 0.5f).normalized);
                    cache[key] = v.Count - 1;
                    return v.Count - 1;
                }
                var nf = new List<int>(f.Count * 4);
                for (int i = 0; i < f.Count; i += 3)
                {
                    int a = f[i], b = f[i + 1], c = f[i + 2];
                    int ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                    nf.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }
                f = nf;
            }
            var mesh = new Mesh { name = "AtomSphere" };
            mesh.SetVertices(v);
            mesh.SetNormals(v);
            mesh.SetTriangles(f, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh BuildCylinder(int sides)
        {
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var tris = new List<int>();
            for (int i = 0; i <= sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                var n = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                verts.Add(n); normals.Add(n);
                verts.Add(n + Vector3.up); normals.Add(n);
            }
            for (int i = 0; i < sides; i++)
            {
                int b = i * 2;
                tris.AddRange(new[] { b, b + 1, b + 2, b + 2, b + 1, b + 3 });
            }
            var mesh = new Mesh { name = "BondCylinder" };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh BuildCone(int sides)
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides;
                int b = verts.Count;
                verts.Add(new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)));
                verts.Add(Vector3.up);
                verts.Add(new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)));
                tris.AddRange(new[] { b, b + 1, b + 2 });
                int c = verts.Count;
                verts.Add(Vector3.zero);
                verts.Add(new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)));
                verts.Add(new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)));
                tris.AddRange(new[] { c, c + 1, c + 2 });
            }
            var mesh = new Mesh { name = "ArrowCone" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh BuildTorus(float radius, float tube, int segments, int sides)
        {
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var tris = new List<int>();
            for (int i = 0; i <= segments; i++)
            {
                float u = i * Mathf.PI * 2f / segments;
                var center = new Vector3(Mathf.Cos(u), 0, Mathf.Sin(u)) * radius;
                for (int j = 0; j <= sides; j++)
                {
                    float w = j * Mathf.PI * 2f / sides;
                    var n = new Vector3(Mathf.Cos(u) * Mathf.Cos(w), Mathf.Sin(w), Mathf.Sin(u) * Mathf.Cos(w));
                    verts.Add(center + n * tube);
                    normals.Add(n);
                }
            }
            int row = sides + 1;
            for (int i = 0; i < segments; i++)
            for (int j = 0; j < sides; j++)
            {
                int a = i * row + j, b = (i + 1) * row + j;
                tris.AddRange(new[] { a, a + 1, b, b, a + 1, b + 1 });
            }
            var mesh = new Mesh { name = "ShellRing" };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
