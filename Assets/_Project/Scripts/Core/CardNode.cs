using System.Collections.Generic;
using System.Numerics;

namespace MoleculeAR.Core
{
    /// <summary>
    /// Một thẻ nguyên tử đang được theo dõi (mục 7.4).
    /// Dùng System.Numerics để thư mục Core không phụ thuộc UnityEngine;
    /// lớp AR đổi sang UnityEngine.Vector3 bằng <c>ToNumerics()</c>.
    /// </summary>
    public sealed class CardNode
    {
        public string CardId;       // "H-A"
        public Element Element;
        public Vector3 Position;    // mét, không gian Unity
        public Quaternion Rotation;
        public bool IsVisible;

        public CardNode() { Rotation = Quaternion.Identity; }

        public CardNode(string cardId, Element element, Vector3 position, bool visible = true)
        {
            CardId = cardId;
            Element = element;
            Position = position;
            Rotation = Quaternion.Identity;
            IsVisible = visible;
        }

        public override string ToString() => $"{CardId}({Elements.Symbol(Element)})";
    }

    /// <summary>Một thành phần liên thông của đồ thị khoảng cách (mục 8.2 bước 5).</summary>
    public sealed class CardGroup
    {
        public IReadOnlyList<CardNode> Nodes;
        /// <summary>Cạnh theo chỉ số cục bộ trong <see cref="Nodes"/>.</summary>
        public IReadOnlyList<(int A, int B)> Edges;
        public Vector3 Centroid;
        /// <summary>Nguyên tử không phải đầu mút, -1 nếu không có.</summary>
        public int CentralIndex;

        /// <summary>Khóa ổn định của nhóm: mã thẻ đã sắp xếp, nối bằng "|".</summary>
        public string Key
        {
            get
            {
                var ids = new List<string>();
                foreach (var n in Nodes) ids.Add(n.CardId);
                ids.Sort(System.StringComparer.Ordinal);
                return string.Join("|", ids);
            }
        }

        /// <summary>Thẻ dùng làm gốc xoay (mục 8.5): nguyên tử trung tâm, nếu không có thì thẻ đầu tiên.</summary>
        public CardNode AnchorNode => CentralIndex >= 0 ? Nodes[CentralIndex] : Nodes[0];

        public MoleculeGraph ToGraph()
        {
            var g = new MoleculeGraph();
            foreach (var n in Nodes) g.AddAtom(n.Element, n.CardId);
            foreach (var e in Edges) g.AddEdge(e.A, e.B);
            return g;
        }
    }

    /// <summary>
    /// Đồ thị nguyên tố đưa vào bộ kiểm tra: nút là nguyên tử (thật hoặc ảo từ mảnh đã khóa), cạnh là các cặp nối.
    /// </summary>
    public sealed class MoleculeGraph
    {
        public readonly List<Element> Atoms = new List<Element>();
        /// <summary>Mã thẻ của từng nút; null nếu là nguyên tử ảo trong mảnh đã khóa.</summary>
        public readonly List<string> CardIds = new List<string>();
        public readonly List<(int A, int B)> Edges = new List<(int A, int B)>();

        public int AddAtom(Element e, string cardId = null)
        {
            Atoms.Add(e);
            CardIds.Add(cardId);
            return Atoms.Count - 1;
        }

        public void AddEdge(int a, int b) => Edges.Add((a, b));

        public int Degree(int i)
        {
            int d = 0;
            foreach (var e in Edges) if (e.A == i || e.B == i) d++;
            return d;
        }

        public static MoleculeGraph Of(params Element[] atoms)
        {
            var g = new MoleculeGraph();
            foreach (var a in atoms) g.AddAtom(a);
            return g;
        }

        public MoleculeGraph Link(int a, int b) { AddEdge(a, b); return this; }
    }
}
