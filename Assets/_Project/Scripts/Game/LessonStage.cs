using System;
using System.Collections.Generic;
using MoleculeAR.Core;
using UnityEngine;

namespace MoleculeAR.Game
{
    /// <summary>Trạng thái hoạt động AR đang làm, để giao diện bài học (của Mạnh) vẽ khung đề, khung phản hồi và các nút.</summary>
    public sealed class StageStatus
    {
        public JudgeState State;                 // None, Ok, Partial, Wrong
        public string Title, Message;            // lời nhắn lấy nguyên từ JudgeResult
        public int Step, StepCount, Errors;
        public string MoleculeId;                // chất đang hiện, null nếu không có
        public Element? Element;                 // thẻ nguyên tử đứng riêng đang hiện
        public bool CanTransfer;                 // hiện nút "Nhường e" / "Nhận e"
        public bool CanOpenCrystal, CrystalOpen, CrystalSolid;
        public bool Completed;

        internal string Signature() =>
            $"{State}|{Title}|{Message}|{Step}|{StepCount}|{Errors}|{MoleculeId}|{Element}|{CanTransfer}|{CanOpenCrystal}|{CrystalOpen}|{CrystalSolid}|{Completed}";
    }

    /// <summary>Phần AR của một mục bài học: giao diện gọi, GameModeManager lo thẻ và mô hình.</summary>
    public interface ILessonStage
    {
        void Begin(LessonItem item);             // dọn bàn, bắt đầu một hoạt động AR
        void End();                              // tắt mô hình và khung khi sang màn đọc hoặc câu hỏi
        void TransferElectron();
        void OpenCrystal(bool open);
        void SetCrystalSolid(bool solid);
        bool IsDone(string moleculeId);          // chất đã ghép xong trong bài ghép nhiều chất
        StageStatus Status { get; }
        event Action<StageStatus> StatusChanged; // chỉ phát khi nội dung đổi
        event Action Completed;                  // đúng một lần mỗi hoạt động
    }

    /// <summary>
    /// Chế độ Bài học trong AR. Mỗi chu kỳ GameModeManager đổi các nhóm thẻ thành <see cref="JudgeInput"/> và gọi
    /// <see cref="Judge"/>; lớp này đưa cho <see cref="ActivitySession"/> (của Đạt) chấm, chọn nhóm báo ở khung dưới
    /// (đúng trước, rồi chưa đủ, sai, cuối cùng là chờ) và phát sự kiện cho giao diện. Luật chấm nằm hết trong ActivitySession.
    /// </summary>
    public sealed class LessonStage : MonoBehaviour, ILessonStage
    {
        GameModeManager _gm;
        ActivitySession _session;
        StageStatus _status = new StageStatus();
        string _lastSignature;
        bool _completedFired;
        /// <summary>Lời nhắn sau khi chạm một ion trong tinh thể; giữ tới lần chạm sau hoặc khi đóng tinh thể.</summary>
        StageStatus _note;

        public StageStatus Status => _status;
        public event Action<StageStatus> StatusChanged;
        public event Action Completed;

        /// <summary>Đang có hoạt động AR (đã Begin, chưa End).</summary>
        public bool Active => _session != null;
        public ActivitySession Session => _session;
        public LessonItem Item => _session?.Item;
        public ActivityKind Activity => _session != null ? _session.Item.Activity : ActivityKind.None;

        /// <summary>Hoạt động một thẻ xem mô hình lớp electron (quét thẻ, nhường, nhận electron).</summary>
        public bool UsesShells => Activity == ActivityKind.Shells || Activity == ActivityKind.Lose || Activity == ActivityKind.Gain;

        internal void Init(GameModeManager gm)
        {
            _gm = gm;
            gm.ViewControl.Tapped += OnTap;
        }

        public void Begin(LessonItem item)
        {
            if (item == null || !item.UsesAr) throw new ArgumentException("Mục này không dùng thẻ AR", nameof(item));
            _gm.ResetLessonTable();
            _session = new ActivitySession(GameData.Db, item);
            _completedFired = false;
            _note = null;
            _status = new StageStatus();
            Publish(Empty());
        }

        public void End()
        {
            _session = null;
            _note = null;
            _gm.ResetLessonTable();
            _status = new StageStatus();
            _completedFired = false;
            Publish(_status);
        }

        /// <summary>
        /// Nút "Nhường e" / "Nhận e": chỉ khi thẻ đúng đang nằm riêng trên bàn (session.Ready) và chưa có hiệu ứng nào chạy.
        /// Chạy xong thì báo ActivitySession là đã tạo ion; cất thẻ giữa chừng thì hiệu ứng mất theo thẻ, làm lại được từ đầu.
        /// </summary>
        public void TransferElectron()
        {
            if (!CanTransfer) return;
            var e = _session.NeededElement.Value;
            bool lose = Activity == ActivityKind.Lose;
            IonData ion = null;
            foreach (var i in GameData.Db.Ions.Values)
                if (i.El == e && (lose ? i.Charge > 0 : i.Charge < 0)) { ion = i; break; }
            if (ion == null) { Debug.LogError($"[Bài học] Không có ion của {Elements.Symbol(e)}"); return; }
            var session = _session;
            if (_gm.PlayTransfer(e, ion, () =>
                {
                    if (_session != session) return;   // đã sang hoạt động khác
                    session.MarkTransferred();
                    Refresh();
                }))
                Refresh();
        }

        bool CanTransfer => _session != null && !_session.Completed && _session.Ready
                            && (Activity == ActivityKind.Lose || Activity == ActivityKind.Gain) && !_gm.TransferPlaying;

        /// <summary>Nút "Mở tinh thể": chỉ mở khi đã ghép đúng NaCl (session.Ready). Đóng được lúc nào cũng được.</summary>
        public void OpenCrystal(bool open)
        {
            if (_session == null || Activity != ActivityKind.Crystal) return;
            if (open && !_gm.CrystalShown && !_session.Ready) return;
            _gm.ShowLessonCrystal(open);
            _note = null;
            Refresh();
        }

        public void SetCrystalSolid(bool solid)
        {
            if (_session == null || !_gm.CrystalShown) return;
            _gm.SetLessonCrystalSolid(solid);
            _note = null;
            Refresh();
        }

        /// <summary>
        /// Chạm vào tinh thể đang mở: chọn ion trúng tia từ camera. Ion ở tâm có đủ 6 ion trái dấu gần nhất thì xong hoạt động;
        /// ion ở mép thì nhắc chọn ion ở tâm. Mô hình đặc che kín ion ở tâm nên nhắc chuyển sang mô hình rỗng.
        /// </summary>
        void OnTap(Vector2 screen)
        {
            if (_session == null || Activity != ActivityKind.Crystal || !_gm.CrystalShown) return;
            if (!_gm.TrySelectCrystalIon(screen, out var sel)) return;
            var ions = GameData.Db.Ions;
            string title = $"Ion {ions[sel.IonId].Label}: {sel.Neighbors} ion {ions[sel.NeighborIonId].Label} gần nhất";
            if (_gm.CrystalSolid)
                _note = new StageStatus { State = JudgeState.None, Title = title, Message = "Mô hình đặc che kín ion ở tâm. Bấm “Mô hình rỗng” để chạm được ion ở tâm." };
            else if (sel.IsComplete)
            {
                _session.MarkCrystalCenter();
                _note = new StageStatus { State = JudgeState.Ok, Title = title, Message = "Trong tinh thể NaCl, mỗi ion được bao quanh bởi 6 ion trái dấu gần nhất." };
            }
            else
                _note = new StageStatus { State = JudgeState.None, Title = title, Message = "Ion này nằm ở mép mô hình; chọn ion ở tâm." };
            Refresh();
        }

        public bool IsDone(string moleculeId) => _session != null && _session.IsDone(moleculeId);

        /// <summary>Chấm mọi nhóm thẻ đang thấy (cùng thứ tự với đầu vào), cập nhật trạng thái. GameModeManager gọi mỗi chu kỳ.</summary>
        internal IReadOnlyList<JudgeResult> Judge(IReadOnlyList<JudgeInput> inputs)
        {
            if (_session == null) return Array.Empty<JudgeResult>();
            var results = _session.Judge(inputs);
            int best = -1;
            for (int i = 0; i < results.Count; i++)
                if (best < 0 || Rank(results[i]) > Rank(results[best])) best = i;

            var s = best >= 0 && results[best].Title != null ? FromResult(results[best], inputs[best]) : Empty();
            Publish(WithNote(s));
            return results;
        }

        /// <summary>Thứ tự chọn nhóm báo ở khung dưới: đúng, chưa đủ, sai, chờ có lời nhắn, chờ chưa ổn định.</summary>
        static int Rank(JudgeResult r)
        {
            switch (r.State)
            {
                case JudgeState.Ok: return 4;
                case JudgeState.Partial: return 3;
                case JudgeState.Wrong: return 2;
                default: return r.Title != null ? 1 : 0;
            }
        }

        StageStatus FromResult(JudgeResult r, JudgeInput input)
        {
            var s = Base();
            s.State = r.State;
            s.Title = r.Title;
            s.Message = r.Message;
            s.MoleculeId = r.MoleculeId ?? input.MoleculeCard;
            s.Element = input.Single;
            return s;
        }

        /// <summary>Chưa có thẻ nào trên bàn: nhắc theo đề, như khung "Chờ thẻ" của bản demo.</summary>
        StageStatus Empty()
        {
            var s = Base();
            var item = _session.Item;
            if (item.Activity == ActivityKind.Shells && _session.NeededElement != null)
            {
                s.Title = $"Bước {_session.Step + 1}/{_session.StepCount}: đặt thẻ {Elements.Symbol(_session.NeededElement.Value)}";
                s.Message = _session.Step > 0 ? "Thẻ trước đã được cất. Đặt thẻ tiếp theo lên bàn." : "Đặt thẻ lên bàn để camera nhận thẻ.";
            }
            else
            {
                s.Title = "Chờ thẻ";
                s.Message = !string.IsNullOrEmpty(item.Hint) ? item.Hint : "Đặt các thẻ cần dùng lên bàn, rồi đưa chúng sát nhau.";
            }
            return s;
        }

        StageStatus Base() => new StageStatus
        {
            Step = _session.Step,
            StepCount = _session.StepCount,
            Errors = _session.Errors,
            Completed = _session.Completed,
            CanTransfer = CanTransfer,
            CrystalOpen = _gm.CrystalShown,
            CrystalSolid = _gm.CrystalSolid,
            CanOpenCrystal = Activity == ActivityKind.Crystal && !_gm.CrystalShown && _session.Ready,
        };

        /// <summary>Đang mở tinh thể và vừa chạm ion: khung dưới báo kết quả chạm thay cho lời chấm thẻ.</summary>
        StageStatus WithNote(StageStatus s)
        {
            if (_note == null) return s;
            if (!_gm.CrystalShown) { _note = null; return s; }
            s.State = _note.State;
            s.Title = _note.Title;
            s.Message = _note.Message;
            return s;
        }

        /// <summary>Phát lại trạng thái ngay khi bấm nút, không chờ chu kỳ chấm sau.</summary>
        void Refresh()
        {
            if (_session == null) return;
            var s = Base();
            s.State = _status.State;
            s.Title = _status.Title;
            s.Message = _status.Message;
            s.MoleculeId = _status.MoleculeId;
            s.Element = _status.Element;
            Publish(WithNote(s));
        }

        void Publish(StageStatus s)
        {
            _status = s;
            var sig = s.Signature();
            if (sig != _lastSignature)
            {
                _lastSignature = sig;
                StatusChanged?.Invoke(s);
            }
            if (_session != null && _session.Completed && !_completedFired)
            {
                _completedFired = true;
                Completed?.Invoke();
            }
        }
    }
}
