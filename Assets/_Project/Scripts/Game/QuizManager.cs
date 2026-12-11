using System;
using System.Collections.Generic;
using System.Linq;
using MoleculeAR.Core;
using MoleculeAR.View;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MoleculeAR.Game
{
    /// <summary>
    /// Chế độ Nhiệm vụ (mục 9, 10): 12 nhiệm vụ ghép thẻ tự chấm, sao, gợi ý 3 mức, rồi 10 câu trắc nghiệm
    /// theo kiểu "Kiểm tra → Tiếp tục", ôn lại câu sai. Ghi kết quả qua ResultLogger, tiến độ qua ProgressStore.
    /// </summary>
    public sealed class QuizManager : MonoBehaviour
    {
        MoleculeDatabase _db;
        FeedbackUI _feedback;
        List<QuizTaskData> _tasks;
        LessonData _lesson;                     // null khi vào Ôn tập (không thuộc bài nào)
        bool _review;                           // chế độ Ôn tập: chỉ làm lại nhiệm vụ/câu từng sai
        List<QuizQuestionData> _lessonQuestions; // toàn bộ câu của bài, để xét đạt/chưa đạt
        int _index;
        TaskSession _session;

        // Thẻ nhiệm vụ.
        RectTransform _taskPanel;
        TextMeshProUGUI _taskTitle, _taskPrompt;
        Image _taskBar;
        readonly List<Image> _taskStars = new List<Image>();
        int _hintShown;                 // mức gợi ý đang hiện, để gợi ý theo thời gian chỉ mở thêm, không lặp
        InSituQuestion _inSitu;         // câu hỏi tại chỗ sau khi ghép đúng
        RectTransform _inSituBox;
        float _inSituStart;

        // Trắc nghiệm.
        RectTransform _mcqPanel, _qBody, _qFoot;
        Image _qBar;
        List<QuizQuestionData> _questions;
        int _qIndex, _qRight, _chosen;
        float _qStart;

        public event Action<string> TaskStarted;
        public bool InQuestions => _mcqPanel != null && _mcqPanel.gameObject.activeSelf;

        /// <param name="root">SafeRoot của HUD</param>
        /// <param name="topOffset">khoảng cách từ mép trên (dưới thanh trên cùng)</param>
        public void Init(MoleculeDatabase db, Transform root, FeedbackUI feedback, string lessonId, float topOffset = 210)
        {
            _db = db;
            _feedback = feedback;
            _review = lessonId == AppSession.ReviewLesson;
            var lesson = (!_review && lessonId != null) ? db.Lessons.FirstOrDefault(l => l.Id == lessonId) : null;
            if (_review)
            {
                // Ôn tập: chỉ làm lại nhiệm vụ chưa đạt 3 sao và câu trắc nghiệm từng trả lời sai.
                _tasks = db.Tasks.Where(t => ProgressStore.TaskNeedsReview(t.TaskId)).ToList();
                _questions = db.Questions.Where(q => ProgressStore.QuestionNeedsReview(q.Id)).ToList();
            }
            else
            {
                _tasks = lesson != null ? lesson.TaskIds.Select(db.Task).Where(t => t != null).ToList() : db.Tasks.ToList();
                _questions = lesson != null ? db.Questions.Where(q => lesson.QuestionIds.Contains(q.Id)).ToList() : db.Questions.ToList();
            }
            _lesson = lesson;
            _lessonQuestions = _questions;
            BuildTaskPanel(root, topOffset);
            BuildQuestionPanel(root);
            if (_review && _tasks.Count == 0 && _questions.Count == 0) ShowReviewEmpty();
            else StartTask(FirstTaskToDo());
        }

        /// <summary>Không còn gì để ôn: hiện lời nhắn thay vì vào quiz rỗng.</summary>
        void ShowReviewEmpty()
        {
            _taskPanel.gameObject.SetActive(false);
            _mcqPanel.gameObject.SetActive(true);
            Clear(_qBody);
            Clear(_qFoot);
            _qFoot.GetComponent<Image>().color = UIFactory.Surface;
            var spacer = UIFactory.Empty(_qBody, "Spacer");
            UIFactory.Size(spacer, 200, 200);
            UIFactory.Label(_qBody, "Chưa có gì để ôn", UIFactory.FontH2, Weight.Black, TextAlignmentOptions.Center, UIFactory.Green);
            UIFactory.Label(_qBody, "Bạn chưa làm sai nhiệm vụ hay câu hỏi nào. Hãy học các bài trong Lộ trình trước nhé!",
                UIFactory.FontBody, Weight.Bold, TextAlignmentOptions.Center, UIFactory.Text2);
            UIFactory.Button(_qFoot, "XONG", CloseQuestions, ButtonStyle.White, UIFactory.FontButton, 160);
        }

        /// <summary>
        /// Học dở bài thì làm tiếp từ nhiệm vụ chưa xong; bài đã xong (học lại) hoặc luyện tự do thì làm từ đầu.
        /// Trả về _tasks.Count khi mọi nhiệm vụ đã xong: StartTask sẽ chuyển thẳng sang trắc nghiệm.
        /// </summary>
        int FirstTaskToDo()
        {
            if (_lesson == null || ProgressStore.LessonDone(_lesson.Id)) return 0;
            int i = _tasks.FindIndex(t => ProgressStore.Stars(t.TaskId) < 0);
            return i < 0 ? _tasks.Count : i;
        }

        // ---------------- Nhiệm vụ ghép thẻ ----------------

        void BuildTaskPanel(Transform root, float top)
        {
            _taskPanel = UIFactory.CardBox(root, "MissionPanel", 44, 18, null, false);
            UIFactory.Float(_taskPanel.GetComponent<Image>());
            UIFactory.Anchor(_taskPanel, 0, 1, 1, 1);
            _taskPanel.pivot = new Vector2(0.5f, 1);
            _taskPanel.offsetMin = new Vector2(36, 0);
            _taskPanel.offsetMax = new Vector2(-36, -top);
            _taskPanel.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var row = UIFactory.Empty(_taskPanel, "TitleRow");
            var h = UIFactory.Horizontal(row, 8, 0, false);
            h.childForceExpandHeight = false;
            _taskTitle = UIFactory.Label(row, "", UIFactory.FontTiny, Weight.Black, TextAlignmentOptions.Left, UIFactory.Text3);
            UIFactory.Width(_taskTitle, 0, 1);
            for (int i = 0; i < 3; i++) _taskStars.Add(UIFactory.Icon(row, "star", 52, UIFactory.Yellow));
            _taskBar = UIFactory.ProgressBar(_taskPanel, UIFactory.Line, UIFactory.Green, 28);
            _taskPrompt = UIFactory.Label(_taskPanel, "", UIFactory.FontH3, Weight.Black);
            var buttons = UIFactory.Empty(_taskPanel, "Buttons");
            UIFactory.Horizontal(buttons, 24, 0);
            UIFactory.Size(buttons, 120, 120);
            // Trong bài học, ghép thẻ là bắt buộc: không có nút bỏ qua hay lối tắt sang trắc nghiệm
            // (bí thì có gợi ý tăng dần tới mức chỉ rõ thẻ cần dùng). Chế độ luyện tập tự do vẫn cho bỏ qua.
            if (_lesson == null)
                UIFactory.Button(buttons, "Bỏ qua nhiệm vụ này", SkipTask, ButtonStyle.White, UIFactory.FontSmall, 120);
            else
                buttons.gameObject.SetActive(false);
        }

        void StartTask(int i)
        {
            CancelInvoke(nameof(NextTask)); // bấm "Bỏ qua" trong 3 giây chờ không được nhảy thêm một nhiệm vụ
            CancelInvoke(nameof(AskInSitu));
            ClearInSitu();
            _hintShown = 0;
            _index = i;
            if (_index >= _tasks.Count) { StartQuestions(_questions); return; }
            var t = _tasks[_index];
            _session = new TaskSession(_db, TaskSpec.From(t), Time.time);
            _taskPanel.gameObject.SetActive(true);
            _mcqPanel.gameObject.SetActive(false);
            _taskTitle.text = $"NHIỆM VỤ {_index + 1}/{_tasks.Count}";
            _taskBar.fillAmount = (float)_index / _tasks.Count;
            _taskPrompt.text = t.PromptVi;
            UpdateStars();
            _feedback.SetHint(null);
            TaskStarted?.Invoke(t.TaskId);
        }

        public QuizTaskData CurrentTask => _session != null && _index < _tasks.Count ? _tasks[_index] : null;

        void UpdateStars()
        {
            int s = _session?.Stars ?? 3;
            for (int i = 0; i < _taskStars.Count; i++) _taskStars[i].color = i < s ? UIFactory.Yellow : UIFactory.Line2;
        }

        void SkipTask()
        {
            if (_session != null && !_session.Completed) ResultLogger.LogTask(_session, Time.time);
            StartTask(_index + 1);
        }

        public void Observe(ValidationResult r)
        {
            if (_session == null || _session.Completed || InQuestions) return;
            var task = CurrentTask;
            if (task == null || task.UsesMoleculeCards) return;
            Handle(_session.Observe(r, Time.time), r);
        }

        public void ObservePair(string pairId)
        {
            if (_session == null || _session.Completed || InQuestions) return;
            var task = CurrentTask;
            if (task == null || !task.UsesMoleculeCards) return;
            Handle(_session.ObservePair(pairId, Time.time), null);
        }

        static readonly string[] Praise = { "Tuyệt vời!", "Chính xác!", "Làm tốt lắm!" };

        void Handle(TaskEvent e, ValidationResult r)
        {
            var task = CurrentTask;
            if (e.Kind == TaskEventKind.Error)
            {
                if (r != null) ResultLogger.LogError("mission", r, task.TaskId);
                ShowHint(_session.HintLevelAt(Time.time));
                _feedback.Toast(ValidationState.WrongStructure, "Chưa đúng, thử lại nhé!", WrongReason(e), 2.5f);
                UpdateStars();
            }
            else if (e.Kind == TaskEventKind.Success)
            {
                ResultLogger.LogTask(_session, Time.time);
                ProgressStore.SaveTask(task.TaskId, _session.Stars);
                UpdateStars();
                _taskBar.fillAmount = (float)(_index + 1) / _tasks.Count;
                _feedback.SetHint(null);
                _feedback.Toast(ValidationState.Valid, $"{Praise[_index % Praise.Length]} {_db.FormulaOf(e.MoleculeId)}",
                    $"{_session.Stars} sao · {_session.Seconds(Time.time):0} giây · {_session.Errors.Count} lần sai", 3f);
                // Phân tử cộng hóa trị: hỏi ngay một câu về chính mô hình đang nổi trên thẻ.
                _inSitu = InSituQuestion.For(_db.Molecule(e.MoleculeId), _index);
                if (_inSitu != null) Invoke(nameof(AskInSitu), 1.5f);
                else Invoke(nameof(NextTask), 3f);
            }
        }

        void ShowHint(int level)
        {
            var task = CurrentTask;
            if (task == null || level <= _hintShown) return;
            _hintShown = level;
            _feedback.SetHint(level <= task.HintsVi.Count ? $"Gợi ý {level}: {task.HintsVi[level - 1]}" : null);
        }

        void Update()
        {
            // Gợi ý theo thời gian: chưa ghép được (kể cả chưa đặt thẻ nào) thì cứ 45 giây mở thêm một mức.
            if (_session == null || _session.Completed || InQuestions) return;
            int level = _session.HintLevelAt(Time.time);
            if (level > _hintShown) ShowHint(level);
        }

        // ---------------- Câu hỏi tại chỗ ----------------

        void AskInSitu()
        {
            if (_inSitu == null) { NextTask(); return; }
            ClearInSitu();
            _taskTitle.text = "CÂU HỎI NHANH · NHÌN MÔ HÌNH";
            _taskPrompt.text = _inSitu.PromptVi;
            _inSituBox = UIFactory.Empty(_taskPanel, "InSitu");
            UIFactory.Horizontal(_inSituBox, 16, 0);
            UIFactory.Size(_inSituBox, 120, 120);
            for (int i = 0; i < _inSitu.Options.Count; i++)
            {
                int k = i;
                UIFactory.Button(_inSituBox, _inSitu.Options[i], () => AnswerInSitu(k), ButtonStyle.White, UIFactory.FontSmall, 120);
            }
            _inSituStart = Time.time;
        }

        void AnswerInSitu(int chosen)
        {
            if (_inSitu == null || _inSituBox == null) return;
            var task = CurrentTask;
            bool ok = chosen == _inSitu.Answer;
            string id = InSituQuestion.IdFor(task.TaskId);
            ResultLogger.LogQuestion(id, chosen, ok, Time.time - _inSituStart);
            ProgressStore.SaveAnswer(id, ok);
            for (int i = 0; i < _inSituBox.childCount; i++)
            {
                var b = _inSituBox.GetChild(i).GetComponent<Button>();
                if (b == null) continue;
                b.interactable = false;
                if (i == _inSitu.Answer) UIFactory.SetButtonStyle(b, ButtonStyle.Green);
                else if (i == chosen) UIFactory.SetButtonStyle(b, ButtonStyle.Red);
            }
            _feedback.Toast(ok ? ValidationState.Valid : ValidationState.WrongStructure,
                ok ? "Chính xác!" : "Chưa đúng", _inSitu.ExplanationVi, 4f);
            _inSitu = null;
            Invoke(nameof(NextTask), 4f);
        }

        void ClearInSitu()
        {
            if (_inSituBox != null) Destroy(_inSituBox.gameObject);
            _inSituBox = null;
        }

        string WrongReason(TaskEvent e)
        {
            switch (e.ErrorType)
            {
                case "WrongMolecule": return $"Bạn đã tạo {_db.FormulaOf(e.MoleculeId)}, nhưng chất này chưa đúng đề bài.";
                case "NoHBond": return "Hai phân tử này không tạo liên kết hydrogen.";
                case "OverBonded": return "Có nguyên tử vượt số liên kết cho phép.";
                case "WrongStructure": return "Đủ nguyên tử nhưng nối sai thứ tự.";
                default: return "Tổ hợp này chưa có trong bài học.";
            }
        }

        void NextTask() => StartTask(_index + 1);

        // ---------------- Trắc nghiệm ----------------

        void BuildQuestionPanel(Transform root)
        {
            var bg = UIFactory.Box(root, "QuestionPanel", UIFactory.Surface, 4);
            bg.type = Image.Type.Simple; bg.sprite = null;
            bg.raycastTarget = true;
            _mcqPanel = bg.rectTransform;
            UIFactory.Anchor(_mcqPanel, 0, 0, 1, 1);

            // Thanh trên: nút đóng + tiến độ.
            var top = UIFactory.Empty(_mcqPanel, "Top");
            UIFactory.Anchor(top, 0, 1, 1, 1);
            top.pivot = new Vector2(0.5f, 1);
            top.sizeDelta = new Vector2(-72, 130);
            top.anchoredPosition = new Vector2(0, -110);
            var th = UIFactory.Horizontal(top, 30, 0, false);
            th.childForceExpandHeight = false;
            var close = UIFactory.RoundButton(top, "close", CloseQuestions, 110);
            close.GetComponent<Image>().color = new Color(1, 1, 1, 0);
            if (close.TryGetComponent<Shadow>(out var cs)) cs.enabled = false;
            close.transform.GetChild(0).GetComponent<Image>().color = UIFactory.Text3;
            var barHolder = UIFactory.Empty(top, "Bar");
            UIFactory.Vertical(barHolder, 0, 0, false, TextAnchor.MiddleCenter);
            UIFactory.Width(barHolder, 0, 1);
            _qBar = UIFactory.ProgressBar(barHolder, UIFactory.Line, UIFactory.Green, 38);

            // Thân câu hỏi (cuộn được) và chân trang.
            _qBody = UIFactory.ScrollList(_mcqPanel, "Body", 30);
            var vp = (RectTransform)_qBody.parent;
            UIFactory.Anchor(vp, 0, 0, 1, 1);
            vp.offsetMin = new Vector2(0, 330);
            vp.offsetMax = new Vector2(0, -260);
            UIFactory.Pad(_qBody.GetComponent<VerticalLayoutGroup>(), 54, 54, 20, 40);

            var foot = UIFactory.Box(_mcqPanel, "Foot", UIFactory.Surface, 4);
            foot.type = Image.Type.Simple; foot.sprite = null;
            _qFoot = foot.rectTransform;
            UIFactory.Anchor(_qFoot, 0, 0, 1, 0);
            _qFoot.pivot = new Vector2(0.5f, 0);
            UIFactory.Vertical(_qFoot, 12, 0);
            UIFactory.Pad(_qFoot.GetComponent<VerticalLayoutGroup>(), 48, 48, 40, 70);
            _qFoot.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            _mcqPanel.gameObject.SetActive(false);
        }

        public void StartQuestions(List<QuizQuestionData> questions)
        {
            CancelInvoke(nameof(NextTask)); // đang làm trắc nghiệm thì không bị đẩy về màn nhiệm vụ
            CancelInvoke(nameof(AskInSitu));
            ClearInSitu();
            _questions = questions;
            _qIndex = 0;
            _qRight = 0;
            _taskPanel.gameObject.SetActive(false);
            _mcqPanel.gameObject.SetActive(true);
            if (_questions.Count == 0) { ShowSummary(); return; }
            ShowQuestion();
        }

        void CloseQuestions()
        {
            _mcqPanel.gameObject.SetActive(false);
            if (CurrentTask != null) _taskPanel.gameObject.SetActive(true);
            else SceneManager.LoadScene("Menu"); // đã xong hết nhiệm vụ và trắc nghiệm: về menu
        }

        static void Clear(Transform t) { foreach (Transform c in t) Destroy(c.gameObject); }

        static string LevelName(string level) => level == "biet" ? "NHẬN BIẾT" : level == "hieu" ? "THÔNG HIỂU" : "VẬN DỤNG";

        readonly List<(Button btn, Image box, TextMeshProUGUI key)> _options = new List<(Button, Image, TextMeshProUGUI)>();

        void ShowQuestion()
        {
            var q = _questions[_qIndex];
            _qStart = Time.time;
            _chosen = -1;
            _qBar.fillAmount = (float)_qIndex / _questions.Count;
            Clear(_qBody);
            _options.Clear();
            UIFactory.Label(_qBody, $"CÂU {_qIndex + 1}/{_questions.Count} · {LevelName(q.Level)}", UIFactory.FontTiny, Weight.Black, TextAlignmentOptions.Left, UIFactory.Purple);
            UIFactory.Label(_qBody, q.PromptVi, UIFactory.FontH3, Weight.Black);
            for (int i = 0; i < q.Options.Count; i++)
            {
                int k = i;
                var b = UIFactory.Button(_qBody, "", () => Choose(k), ButtonStyle.White, UIFactory.FontBody, 150);
                var label = b.transform.Find("Label").GetComponent<TextMeshProUGUI>();
                label.text = q.Options[i];
                label.alignment = TextAlignmentOptions.Left;
                label.fontStyle = FontStyles.Normal;
                label.font = FontLibrary.Bold;
                label.rectTransform.offsetMin = new Vector2(150, 12);
                var key = UIFactory.Box(b.transform, "Key", UIFactory.Surface, 24);
                var ko = key.gameObject.AddComponent<Outline>(); ko.effectColor = UIFactory.Line2; ko.effectDistance = new Vector2(4, -4);
                var krt = key.rectTransform;
                krt.anchorMin = krt.anchorMax = new Vector2(0, 0.5f);
                krt.sizeDelta = new Vector2(84, 84);
                krt.anchoredPosition = new Vector2(80, 0);
                var kt = UIFactory.Label(key.transform, ((char)('A' + i)).ToString(), UIFactory.FontSmall, Weight.Black, TextAlignmentOptions.Center, UIFactory.Text3);
                UIFactory.Anchor(kt.rectTransform, 0, 0, 1, 1);
                _options.Add((b, key, kt));
            }
            Clear(_qFoot);
            _qFoot.GetComponent<Image>().color = UIFactory.Surface;
            var check = UIFactory.Button(_qFoot, "KIỂM TRA", Check, ButtonStyle.Green, UIFactory.FontButton, 160);
            check.interactable = false;
            check.GetComponent<Image>().color = UIFactory.Hex("#9fe09e");
            check.name = "Check";
        }

        public void Choose(int k)
        {
            if (_qFoot.Find("Check") == null) return; // đã kiểm tra
            _chosen = k;
            for (int i = 0; i < _options.Count; i++)
            {
                bool on = i == k;
                var img = _options[i].btn.GetComponent<Image>();
                img.color = on ? UIFactory.PrimarySoft : UIFactory.Surface;
                SetOutline(_options[i].btn, on ? UIFactory.Primary : UIFactory.Line2);
                _options[i].key.color = on ? UIFactory.Primary : UIFactory.Text3;
            }
            var check = _qFoot.Find("Check").GetComponent<Button>();
            check.interactable = true;
            UIFactory.SetButtonStyle(check, ButtonStyle.Green);
        }

        static void SetOutline(Button b, Color c)
        {
            foreach (var o in b.GetComponents<Outline>()) o.effectColor = c;
        }

        public void Check()
        {
            if (_chosen < 0) return;
            var q = _questions[_qIndex];
            bool ok = _chosen == q.Answer;
            if (ok) _qRight++;
            ResultLogger.LogQuestion(q.Id, _chosen, ok, Time.time - _qStart);
            ProgressStore.SaveAnswer(q.Id, ok);
            for (int i = 0; i < _options.Count; i++)
            {
                var img = _options[i].btn.GetComponent<Image>();
                _options[i].btn.interactable = false;
                if (i == q.Answer) { img.color = UIFactory.GreenSoft; SetOutline(_options[i].btn, UIFactory.Green); _options[i].key.color = UIFactory.GreenDark; }
                else if (i == _chosen) { img.color = UIFactory.RedSoft; SetOutline(_options[i].btn, UIFactory.Red); _options[i].key.color = UIFactory.RedDark; }
                else { img.color = UIFactory.Surface; SetOutline(_options[i].btn, UIFactory.Line2); }
            }
            Clear(_qFoot);
            _qFoot.GetComponent<Image>().color = ok ? UIFactory.GreenSoft : UIFactory.RedSoft;
            UIFactory.Label(_qFoot, ok ? "Chính xác!" : "Chưa đúng", UIFactory.FontH2, Weight.Black, TextAlignmentOptions.Left, ok ? UIFactory.GreenDark : UIFactory.RedDark);
            string answer = ok ? "" : $"Đáp án: <b>{(char)('A' + q.Answer)}. {q.Options[q.Answer]}</b>\n";
            var exp = UIFactory.Label(_qFoot, answer + q.ExplanationVi, UIFactory.FontSmall, Weight.Bold, TextAlignmentOptions.Left, UIFactory.Text2);
            exp.margin = new Vector4(0, 0, 0, 24);
            UIFactory.Button(_qFoot, "TIẾP TỤC", NextQuestion, ok ? ButtonStyle.Green : ButtonStyle.Red, UIFactory.FontButton, 160);
        }

        void NextQuestion()
        {
            _qIndex++;
            if (_qIndex < _questions.Count) ShowQuestion();
            else ShowSummary();
        }

        void ShowSummary()
        {
            _qBar.fillAmount = 1f;
            Clear(_qBody);
            Clear(_qFoot);
            _qFoot.GetComponent<Image>().color = UIFactory.Surface;
            // Xét cả bài (không chỉ lượt vừa làm): câu nào từng ôn lại mà đúng thì tính đúng.
            var wrong = _lessonQuestions.Where(q => ProgressStore.Answer(q.Id) != true).ToList();
            int correct = _lessonQuestions.Count - wrong.Count;
            int need = ProgressStore.PassCount(_lessonQuestions.Count);
            bool passed = correct >= need;
            if (_lesson != null && passed) ProgressStore.MarkLessonDone(_lesson.Id);

            var spacer = UIFactory.Empty(_qBody, "Spacer");
            UIFactory.Size(spacer, 200, 200);
            UIFactory.Label(_qBody, $"{_qRight}/{_questions.Count}", 170, Weight.Black, TextAlignmentOptions.Center, passed ? UIFactory.Green : UIFactory.Red);
            string title = _lesson == null ? (_qRight == _questions.Count ? "Hoàn hảo!" : "Làm tốt lắm!")
                : passed ? (correct == _lessonQuestions.Count ? "Hoàn hảo! Đã xong bài" : "Đạt! Đã xong bài") : "Chưa đạt";
            UIFactory.Label(_qBody, title, UIFactory.FontH2, Weight.Black, TextAlignmentOptions.Center);
            string detail = _lesson == null ? ""
                : passed ? $"Đúng {correct}/{_lessonQuestions.Count} câu của bài. Bài tiếp theo đã được mở.\n"
                         : $"Đúng {correct}/{_lessonQuestions.Count} câu, cần ít nhất {need} câu để qua bài.\n";
            if (_lesson != null)
                detail = $"<b>Điểm bài: {ProgressStore.FormatScore(ProgressStore.LessonScore(_lesson))}/10</b> (ghép thẻ + câu hỏi)\n" + detail;
            UIFactory.Label(_qBody, detail + (wrong.Count > 0 ? "Câu cần ôn: " + string.Join(", ", wrong.Select(q => q.Id)) : "Bạn không còn câu sai nào."),
                UIFactory.FontBody, Weight.Bold, TextAlignmentOptions.Center, UIFactory.Text2);
            if (wrong.Count > 0) UIFactory.Button(_qFoot, "ÔN LẠI CÂU SAI", () => StartQuestions(wrong), ButtonStyle.Primary, UIFactory.FontButton, 160);
            UIFactory.Button(_qFoot, "XONG", CloseQuestions, ButtonStyle.White, UIFactory.FontButton, 160);
        }

    }
}
