using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace MoleculeAR.Core
{
    /// <summary>
    /// Dựng đồ thị khoảng cách giữa các thẻ nguyên tử (mục 8.2).
    /// Có trạng thái: nhớ các cạnh đã nhận để áp dụng hai ngưỡng (nối 8,5 cm, tách 10,5 cm).
    /// </summary>
    public sealed class ProximityGraph
    {
        /// <summary>Ngưỡng nối, mét (mục 8.1).</summary>
        public float ConnectThreshold = 0.085f;
        /// <summary>Ngưỡng tách, mét. Đặt bằng ConnectThreshold để tắt trễ (thí nghiệm TR-2).</summary>
        public float DisconnectThreshold = 0.105f;

        readonly HashSet<string> _previousEdges = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Số cạnh vừa được thêm hoặc xóa ở lần dựng gần nhất (dùng đo nhấp nháy, TR-2).</summary>
        public int LastEdgeChanges { get; private set; }

        public void Reset() => _previousEdges.Clear();

        static string EdgeKey(string a, string b) =>
            string.CompareOrdinal(a, b) < 0 ? a + "~" + b : b + "~" + a;

        struct Candidate
        {
            public int I, J;
            public float Distance;
            public bool HasCentral;
        }

        /// <summary>
        /// Dựng nhóm từ danh sách thẻ. Chỉ thẻ <c>IsVisible</c> được tính (lớp AR đã giữ thẻ vừa mất trong 0,3 giây).
        /// Thứ tự nhóm trả về theo thẻ có chỉ số nhỏ nhất trong danh sách đầu vào.
        /// </summary>
        public List<CardGroup> Build(IReadOnlyList<CardNode> allNodes)
        {
            // Bước 1: chỉ lấy thẻ đang thấy.
            var nodes = new List<CardNode>();
            foreach (var n in allNodes) if (n != null && n.IsVisible) nodes.Add(n);

            // Bước 2: cạnh ứng viên với hai ngưỡng.
            var candidates = new List<Candidate>();
            for (int i = 0; i < nodes.Count; i++)
            {
                for (int j = i + 1; j < nodes.Count; j++)
                {
                    float d = Vector3.Distance(nodes[i].Position, nodes[j].Position);
                    bool existed = _previousEdges.Contains(EdgeKey(nodes[i].CardId, nodes[j].CardId));
                    if (d < ConnectThreshold || (existed && d < DisconnectThreshold))
                    {
                        candidates.Add(new Candidate
                        {
                            I = i, J = j, Distance = d,
                            HasCentral = !Elements.IsTerminal(nodes[i].Element) || !Elements.IsTerminal(nodes[j].Element),
                        });
                    }
                }
            }

            // Bước 3: cạnh có nguyên tử trung tâm trước, rồi khoảng cách tăng dần (sắp xếp ổn định).
            var ordered = candidates
                .OrderBy(c => c.HasCentral ? 0 : 1)
                .ThenBy(c => c.Distance)
                .ToList();

            // Bước 4: mỗi đầu mút (H, H⁺, Cl, Na, F) chỉ nhận một cạnh.
            var terminalUsed = new bool[nodes.Count];
            var accepted = new List<(int A, int B)>();
            foreach (var c in ordered)
            {
                bool ti = Elements.IsTerminal(nodes[c.I].Element);
                bool tj = Elements.IsTerminal(nodes[c.J].Element);
                if ((ti && terminalUsed[c.I]) || (tj && terminalUsed[c.J])) continue;
                if (ti) terminalUsed[c.I] = true;
                if (tj) terminalUsed[c.J] = true;
                accepted.Add((c.I, c.J));
            }

            // Ghi nhớ cạnh cho lần sau, đếm thay đổi.
            var nowEdges = new HashSet<string>(StringComparer.Ordinal);
            foreach (var e in accepted) nowEdges.Add(EdgeKey(nodes[e.A].CardId, nodes[e.B].CardId));
            int changes = 0;
            foreach (var k in nowEdges) if (!_previousEdges.Contains(k)) changes++;
            foreach (var k in _previousEdges) if (!nowEdges.Contains(k)) changes++;
            LastEdgeChanges = changes;
            _previousEdges.Clear();
            _previousEdges.UnionWith(nowEdges);

            // Bước 5: BFS tách thành phần liên thông.
            var adjacency = new List<int>[nodes.Count];
            for (int i = 0; i < nodes.Count; i++) adjacency[i] = new List<int>();
            foreach (var e in accepted) { adjacency[e.A].Add(e.B); adjacency[e.B].Add(e.A); }

            var groups = new List<CardGroup>();
            var visited = new bool[nodes.Count];
            for (int start = 0; start < nodes.Count; start++)
            {
                if (visited[start]) continue;
                var members = new List<int>();
                var queue = new Queue<int>();
                queue.Enqueue(start);
                visited[start] = true;
                while (queue.Count > 0)
                {
                    int u = queue.Dequeue();
                    members.Add(u);
                    foreach (int v in adjacency[u])
                        if (!visited[v]) { visited[v] = true; queue.Enqueue(v); }
                }
                members.Sort();
                groups.Add(MakeGroup(nodes, members, accepted));
            }
            return groups;
        }

        static CardGroup MakeGroup(List<CardNode> nodes, List<int> members, List<(int A, int B)> accepted)
        {
            var local = new Dictionary<int, int>();
            var groupNodes = new List<CardNode>();
            foreach (int m in members) { local[m] = groupNodes.Count; groupNodes.Add(nodes[m]); }

            var edges = new List<(int A, int B)>();
            foreach (var e in accepted)
                if (local.ContainsKey(e.A) && local.ContainsKey(e.B))
                    edges.Add((local[e.A], local[e.B]));

            var centroid = Vector3.Zero;
            foreach (var n in groupNodes) centroid += n.Position;
            centroid /= groupNodes.Count;

            // Nguyên tử trung tâm: không phải đầu mút, ưu tiên nhiều cạnh nhất.
            int central = -1, bestDegree = -1;
            for (int i = 0; i < groupNodes.Count; i++)
            {
                if (Elements.IsTerminal(groupNodes[i].Element)) continue;
                int deg = edges.Count(e => e.A == i || e.B == i);
                if (deg > bestDegree) { bestDegree = deg; central = i; }
            }

            return new CardGroup { Nodes = groupNodes, Edges = edges, Centroid = centroid, CentralIndex = central };
        }
    }
}
