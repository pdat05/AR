using System.Collections.Generic;
using MoleculeAR.Core;
using UnityEngine;

namespace MoleculeAR.AR
{
    /// <summary>Chuyển đổi giữa vector Unity và System.Numerics dùng trong Core.</summary>
    public static class Conv
    {
        public static System.Numerics.Vector3 ToNumerics(this Vector3 v) => new System.Numerics.Vector3(v.x, v.y, v.z);
        public static Vector3 ToUnity(this System.Numerics.Vector3 v) => new Vector3(v.X, v.Y, v.Z);
        public static System.Numerics.Quaternion ToNumerics(this Quaternion q) => new System.Numerics.Quaternion(q.x, q.y, q.z, q.w);
        public static Quaternion ToUnity(this System.Numerics.Quaternion q) => new Quaternion(q.X, q.Y, q.Z, q.W);
        public static Color ToColor(this string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.magenta;
    }

    /// <summary>
    /// Danh sách thẻ đang thấy (mục 7.3). Mỗi thẻ Vuforia báo vị trí và trạng thái TRACKED;
    /// registry giữ vị trí cũ 0,3 giây khi mất thẻ (mục 8.6) và tách luồng thẻ nguyên tử với thẻ phân tử (A-702).
    /// </summary>
    public sealed class CardRegistry : MonoBehaviour
    {
        public static CardRegistry Instance { get; private set; }

        public sealed class Entry
        {
            public string CardId;
            public bool IsMoleculeCard;
            public Element Element;
            public string MoleculeId;
            public Vector3 Position;
            public Quaternion Rotation = Quaternion.identity;
            public bool Tracked;
            public float LastTrackedTime = -999f;
            public Transform Anchor;
            public CardNode Node;
        }

        readonly Dictionary<string, Entry> _entries = new Dictionary<string, Entry>();
        readonly List<CardNode> _atomNodes = new List<CardNode>();

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        public IEnumerable<Entry> Entries => _entries.Values;

        public Entry Get(string cardId) => _entries.TryGetValue(cardId, out var e) ? e : null;

        public Entry Register(string cardId, Transform anchor)
        {
            if (_entries.TryGetValue(cardId, out var e)) { e.Anchor = anchor; return e; }
            e = new Entry { CardId = cardId, Anchor = anchor };
            if (cardId.StartsWith("M-"))
            {
                e.IsMoleculeCard = true;
                e.MoleculeId = GameData.Db.MoleculeIdForCard(cardId);
            }
            else if (Elements.TryParseCardId(cardId, out var el))
            {
                e.Element = el;
                e.Node = new CardNode(cardId, el, System.Numerics.Vector3.Zero, false);
            }
            else
            {
                Debug.LogWarning("Mã thẻ không hợp lệ: " + cardId);
            }
            _entries[cardId] = e;
            return e;
        }

        /// <summary>Thẻ báo trạng thái mỗi khung hình.</summary>
        public void Report(string cardId, bool tracked, Vector3 position, Quaternion rotation)
        {
            if (!_entries.TryGetValue(cardId, out var e)) return;
            if (tracked)
            {
                e.Position = position;
                e.Rotation = rotation;
                e.LastTrackedTime = Time.time;
            }
            e.Tracked = tracked;
        }

        public float SecondsSinceLost(Entry e) => e.Tracked ? 0f : Time.time - e.LastTrackedTime;

        /// <summary>Thẻ nguyên tử cho đồ thị: TRACKED cộng thẻ vừa mất trong 0,3 giây (mục 8.2 bước 1).</summary>
        public IReadOnlyList<CardNode> AtomNodes()
        {
            _atomNodes.Clear();
            foreach (var e in _entries.Values)
            {
                if (e.IsMoleculeCard || e.Node == null) continue;
                e.Node.Position = e.Position.ToNumerics();
                e.Node.Rotation = e.Rotation.ToNumerics();
                e.Node.IsVisible = SecondsSinceLost(e) < LostCardPolicy.HoldSeconds;
                _atomNodes.Add(e.Node);
            }
            _atomNodes.Sort((a, b) => string.CompareOrdinal(a.CardId, b.CardId));
            return _atomNodes;
        }

        public List<Entry> VisibleMoleculeCards() => VisibleMoleculeCards(new List<Entry>());

        /// <summary>Điền thẻ phân tử đang thấy vào danh sách có sẵn (gọi mỗi khung hình, không cấp phát).</summary>
        public List<Entry> VisibleMoleculeCards(List<Entry> into)
        {
            into.Clear();
            foreach (var e in _entries.Values)
                if (e.IsMoleculeCard && e.MoleculeId != null && SecondsSinceLost(e) < LostCardPolicy.HoldSeconds) into.Add(e);
            into.Sort(ByCardId);
            return into;
        }

        static readonly System.Comparison<Entry> ByCardId = (a, b) => string.CompareOrdinal(a.CardId, b.CardId);

        public int TrackedCount()
        {
            int n = 0;
            foreach (var e in _entries.Values) if (e.Tracked) n++;
            return n;
        }
    }
}
