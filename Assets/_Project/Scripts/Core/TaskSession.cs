using System;
using System.Collections.Generic;
using System.Linq;

namespace MoleculeAR.Core
{
    /// <summary>Đề bài nhiệm vụ ghép thẻ (mục 7.4).</summary>
    public sealed class TaskSpec
    {
        public string TaskId;
        public string PromptKey;
        public IReadOnlyList<string> AcceptedIds;

        public static TaskSpec From(QuizTaskData d) =>
            new TaskSpec { TaskId = d.TaskId, PromptKey = d.PromptVi, AcceptedIds = d.AcceptedIds };
    }

    public enum TaskEventKind { None, Error, Success }

    public sealed class TaskEvent
    {
        public TaskEventKind Kind;
        public string ErrorType;   // tên ValidationState hoặc "WrongMolecule"
        public string MoleculeId;
        public static readonly TaskEvent None = new TaskEvent { Kind = TaskEventKind.None };
    }

    /// <summary>
    /// Chấm một nhiệm vụ (mục 8.3 "chất trung gian hợp lệ", mục 10.3).
    /// Chỉ chấm đúng khi chất khớp AcceptedIds và đã ổn định. Không báo sai với trạng thái Chưa đủ,
    /// cũng không báo sai với chất hợp lệ là phần con của một đáp án (ví dụ CO khi đang ghép CO₂).
    /// Mỗi lỗi khác nhau chỉ đếm một lần cho đến khi kết quả thay đổi.
    /// </summary>
    public sealed class TaskSession
    {
        readonly MoleculeDatabase _db;
        public readonly TaskSpec Spec;
        public readonly float StartTime;
        public readonly List<string> Errors = new List<string>();
        public bool Completed { get; private set; }
        public float EndTime { get; private set; }
        public string AcceptedId { get; private set; }

        string _lastErrorKey;

        public TaskSession(MoleculeDatabase db, TaskSpec spec, float now)
        {
            _db = db;
            Spec = spec;
            StartTime = now;
        }

        public int Attempts => Errors.Count + 1;
        public float Seconds(float now) => (Completed ? EndTime : now) - StartTime;

        /// <summary>Sao theo số lần sai: 0 → 3, 1 → 2, 2 → 1, từ 3 → 0 (mục 10.3).</summary>
        public int Stars => StarsFor(Errors.Count);

        public static int StarsFor(int errors) => errors <= 0 ? 3 : errors == 1 ? 2 : errors == 2 ? 1 : 0;

        /// <summary>Mức gợi ý 0..3: không, nhắc khái niệm, số nguyên tử, thẻ cần dùng.</summary>
        public int HintLevel => Math.Min(3, Errors.Count);

        /// <summary>Cứ mỗi khoảng này chưa xong thì mở thêm một mức gợi ý (không trừ sao).</summary>
        public const float HintSeconds = 45f;

        /// <summary>
        /// Mức gợi ý tính cả số lần sai lẫn thời gian: học sinh chưa đặt thẻ nào (không có lần sai)
        /// vẫn nhận gợi ý sau 45, 90, 135 giây thay vì bị kẹt.
        /// </summary>
        public int HintLevelAt(float now)
        {
            if (Completed) return HintLevel;
            int byTime = (int)((now - StartTime) / HintSeconds);
            return Math.Min(3, Math.Max(Errors.Count, byTime));
        }

        /// <summary>Đưa kết quả ổn định của một nhóm thẻ nguyên tử.</summary>
        public TaskEvent Observe(ValidationResult r, float now)
        {
            if (Completed || r == null) return TaskEvent.None;
            if (r.State == ValidationState.Idle || r.State == ValidationState.Incomplete)
            {
                _lastErrorKey = null;
                return TaskEvent.None;
            }
            if (r.State == ValidationState.Valid && Spec.AcceptedIds.Contains(r.MoleculeId))
                return Succeed(r.MoleculeId, now);

            if (r.State == ValidationState.Valid && IsIntermediate(r))
            {
                _lastErrorKey = null;
                return TaskEvent.None;
            }

            string type = r.State == ValidationState.Valid ? "WrongMolecule" : r.State.ToString();
            return Error(type, r.StableKey, r.MoleculeId);
        }

        /// <summary>Đưa kết quả cặp thẻ phân tử (nhiệm vụ liên kết hydrogen).</summary>
        public TaskEvent ObservePair(string pairId, float now)
        {
            if (Completed || pairId == null) return TaskEvent.None;
            if (Spec.AcceptedIds.Contains(pairId)) return Succeed(pairId, now);
            return Error("NoHBond", "pair:" + pairId, pairId);
        }

        TaskEvent Succeed(string id, float now)
        {
            Completed = true;
            EndTime = now;
            AcceptedId = id;
            return new TaskEvent { Kind = TaskEventKind.Success, MoleculeId = id };
        }

        TaskEvent Error(string type, string key, string moleculeId)
        {
            if (key == _lastErrorKey) return TaskEvent.None;
            _lastErrorKey = key;
            Errors.Add(type);
            return new TaskEvent { Kind = TaskEventKind.Error, ErrorType = type, MoleculeId = moleculeId };
        }

        bool IsIntermediate(ValidationResult r)
        {
            var mine = _db.Template(r.MoleculeId);
            if (mine == null) return false;
            foreach (var id in Spec.AcceptedIds)
            {
                var t = _db.Template(id);
                if (t != null && t.AtomCount > mine.AtomCount &&
                    Signature.IsSubset(mine.Composition, t.Composition) && Signature.IsSubset(mine.Pairs, t.Pairs))
                    return true;
            }
            return false;
        }
    }
}
