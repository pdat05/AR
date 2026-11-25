using System;
using System.Collections.Generic;
using System.Linq;

namespace MoleculeAR.Core
{
    public enum LockState { Idle, Building, Locked }

    /// <summary>Mảnh đã khóa, lưu trên thẻ trung tâm, ví dụ C-A: {H: 2} (mục 8.4).</summary>
    public sealed class LockedFragment
    {
        public string CenterCardId;
        public Element Center;
        /// <summary>Số nguyên tử ảo theo nguyên tố.</summary>
        public readonly Dictionary<Element, int> Counts = new Dictionary<Element, int>();
        /// <summary>Thẻ thật đã góp vào mảnh; nếu chúng quay lại thẻ trung tâm thì không đếm hai lần.</summary>
        public readonly HashSet<string> CardIds = new HashSet<string>(StringComparer.Ordinal);
        public float LastSeen;

        public int Total => Counts.Values.Sum();

        public override string ToString() =>
            CenterCardId + ": {" + string.Join(", ", Counts.Select(kv => Elements.Symbol(kv.Key) + ": " + kv.Value)) + "}";
    }

    /// <summary>
    /// Ghép dần để vượt giới hạn 5 thẻ (mục 8.4):
    /// Idle → Building khi có nhóm chứa nguyên tử trung tâm; Building → Locked khi mảnh giữ ổn định 1,0 giây;
    /// thẻ đầu mút được nhả, nguyên tử ảo bám theo thẻ trung tâm.
    /// Chỉ khóa khi ít nhất một mẫu ứng viên cần nhiều nguyên tử hơn số thẻ theo dõi được.
    /// </summary>
    public sealed class AssemblyLock
    {
        public float HoldSeconds = 1.0f;
        public float ForgetSeconds = 3.0f;
        public int MaxSimultaneousCards = 5;
        public bool Enabled = true;

        readonly MoleculeValidator _validator;
        readonly Dictionary<string, LockedFragment> _locks = new Dictionary<string, LockedFragment>(StringComparer.Ordinal);
        readonly Dictionary<string, (string Signature, float Since)> _pending = new Dictionary<string, (string, float)>(StringComparer.Ordinal);

        public event Action<LockedFragment> FragmentLocked;
        public event Action<string> FragmentCleared;

        public AssemblyLock(MoleculeValidator validator) { _validator = validator; }

        public IReadOnlyDictionary<string, LockedFragment> Locks => _locks;

        public LockedFragment GetLock(string centerCardId) =>
            _locks.TryGetValue(centerCardId, out var f) ? f : null;

        public LockState StateOf(string centerCardId)
        {
            if (_locks.ContainsKey(centerCardId)) return LockState.Locked;
            if (_pending.ContainsKey(centerCardId)) return LockState.Building;
            return LockState.Idle;
        }

        /// <summary>Tiến độ khóa 0..1 của thẻ trung tâm đang ở Building.</summary>
        public float Progress(string centerCardId, float now) =>
            _pending.TryGetValue(centerCardId, out var p) ? Math.Min(1f, (now - p.Since) / HoldSeconds) : 0f;

        /// <summary>Nút "Mở khóa".</summary>
        public void Unlock(string centerCardId)
        {
            if (_locks.Remove(centerCardId)) FragmentCleared?.Invoke(centerCardId);
            _pending.Remove(centerCardId);
        }

        public void UnlockAll()
        {
            foreach (var id in _locks.Keys.ToList()) Unlock(id);
            _pending.Clear();
        }

        /// <summary>
        /// Tạo đồ thị đầy đủ: thẻ thật (trừ thẻ đã góp vào mảnh của chính thẻ trung tâm) cộng nguyên tử ảo.
        /// </summary>
        public MoleculeGraph Augment(CardGroup group)
        {
            var g = new MoleculeGraph();
            var map = new int[group.Nodes.Count];
            var excluded = new bool[group.Nodes.Count];

            // Thẻ đầu mút đã nằm trong mảnh khóa của thẻ trung tâm kề nó thì bỏ qua.
            foreach (var e in group.Edges)
            {
                MarkExcluded(group, e.A, e.B, excluded);
                MarkExcluded(group, e.B, e.A, excluded);
            }

            for (int i = 0; i < group.Nodes.Count; i++)
                map[i] = excluded[i] ? -1 : g.AddAtom(group.Nodes[i].Element, group.Nodes[i].CardId);
            foreach (var e in group.Edges)
                if (map[e.A] >= 0 && map[e.B] >= 0) g.AddEdge(map[e.A], map[e.B]);

            if (!Enabled) return g;
            for (int i = 0; i < group.Nodes.Count; i++)
            {
                if (map[i] < 0 || !_locks.TryGetValue(group.Nodes[i].CardId, out var frag)) continue;
                foreach (var kv in frag.Counts)
                    for (int k = 0; k < kv.Value; k++)
                        g.AddEdge(map[i], g.AddAtom(kv.Key));
            }
            return g;
        }

        void MarkExcluded(CardGroup group, int center, int other, bool[] excluded)
        {
            if (!Enabled) return;
            if (_locks.TryGetValue(group.Nodes[center].CardId, out var frag) && frag.CardIds.Contains(group.Nodes[other].CardId))
                excluded[other] = true;
        }

        /// <summary>
        /// Gọi mỗi chu kỳ (0,1 giây) với các nhóm hiện tại và mã thẻ đang thấy.
        /// </summary>
        public void Update(IReadOnlyList<CardGroup> groups, ICollection<string> visibleCardIds, float now)
        {
            // Xóa mảnh khi thẻ trung tâm vắng quá ForgetSeconds.
            foreach (var kv in _locks.ToList())
            {
                if (visibleCardIds.Contains(kv.Key)) kv.Value.LastSeen = now;
                else if (now - kv.Value.LastSeen > ForgetSeconds) Unlock(kv.Key);
            }
            if (!Enabled) { _pending.Clear(); return; }

            var stillPending = new HashSet<string>(StringComparer.Ordinal);
            foreach (var group in groups)
            {
                if (group.Nodes.Count < 2) continue;
                var centers = Enumerable.Range(0, group.Nodes.Count).Where(i => !Elements.IsTerminal(group.Nodes[i].Element)).ToList();
                if (centers.Count != 1) continue; // chỉ khóa mảnh hình sao một tâm
                int c = centers[0];
                var center = group.Nodes[c];
                _locks.TryGetValue(center.CardId, out var existing);

                var newTerminals = group.Edges
                    .Where(e => e.A == c || e.B == c)
                    .Select(e => group.Nodes[e.A == c ? e.B : e.A])
                    .Where(n => existing == null || !existing.CardIds.Contains(n.CardId))
                    .ToList();
                if (newTerminals.Count == 0) continue;

                var result = _validator.Validate(Augment(group));
                if (result.State != ValidationState.Incomplete) continue;
                bool needsLock = result.Candidates.Any(id =>
                {
                    var t = _validator.Database.Template(id);
                    return t != null && t.AtomCount > MaxSimultaneousCards;
                });
                if (!needsLock) continue;

                string signature = string.Join(",", newTerminals.Select(n => n.CardId).OrderBy(s => s, StringComparer.Ordinal));
                stillPending.Add(center.CardId);
                if (!_pending.TryGetValue(center.CardId, out var p) || p.Signature != signature)
                {
                    _pending[center.CardId] = (signature, now);
                    continue;
                }
                if (now - p.Since + 1e-4f < HoldSeconds) continue;

                // Khóa: cộng thẻ mới vào mảnh.
                var frag = existing ?? new LockedFragment { CenterCardId = center.CardId, Center = center.Element };
                foreach (var t in newTerminals)
                {
                    frag.Counts[t.Element] = frag.Counts.TryGetValue(t.Element, out var n) ? n + 1 : 1;
                    frag.CardIds.Add(t.CardId);
                }
                frag.LastSeen = now;
                _locks[center.CardId] = frag;
                _pending.Remove(center.CardId);
                stillPending.Remove(center.CardId);
                FragmentLocked?.Invoke(frag);
            }
            foreach (var id in _pending.Keys.ToList())
                if (!stillPending.Contains(id)) _pending.Remove(id);
        }
    }
}
