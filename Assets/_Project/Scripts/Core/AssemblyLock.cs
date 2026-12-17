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
        /// <summary>Nguyên tố của từng thẻ đã góp, để biết thẻ vắng mặt nào cần thay bằng nguyên tử ảo.</summary>
        public readonly Dictionary<string, Element> Members = new Dictionary<string, Element>(StringComparer.Ordinal);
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
        /// Tạo đồ thị đầy đủ: mọi thẻ thật trong nhóm, cộng nguyên tử ảo thay cho những thẻ đã góp vào mảnh mà không còn trong nhóm.
        /// Thẻ đã góp vẫn nằm trong nhóm thì chỉ đếm một lần như thẻ thật, dù nó nằm cạnh thẻ trung tâm nào
        /// (trước đây thẻ chuyển sang cạnh thẻ C kia bị đếm hai lần: C₂H₄ nhận 3 H, báo sai khi đủ 4 H).
        /// </summary>
        public MoleculeGraph Augment(CardGroup group)
        {
            var g = new MoleculeGraph();
            var map = new int[group.Nodes.Count];
            var present = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < group.Nodes.Count; i++)
            {
                map[i] = g.AddAtom(group.Nodes[i].Element, group.Nodes[i].CardId);
                present.Add(group.Nodes[i].CardId);
            }
            foreach (var e in group.Edges) g.AddEdge(map[e.A], map[e.B]);

            if (!Enabled) return g;
            for (int i = 0; i < group.Nodes.Count; i++)
            {
                if (!_locks.TryGetValue(group.Nodes[i].CardId, out var frag)) continue;
                foreach (var m in frag.Members)
                    if (!present.Contains(m.Key))
                        g.AddEdge(map[i], g.AddAtom(m.Value));
            }
            return g;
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
                    frag.Members[t.CardId] = t.Element;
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
