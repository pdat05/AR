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
    /// Màn học một phần của bài (PlayerRender trong demo/che-do-hoc.html): đọc, trắc nghiệm, phân loại, thử dẫn điện, kết quả.
    /// Nằm trong HUD của scene ARMain, nền đặc phủ kín camera. Thứ tự mục, chấm câu, hỏi lại câu sai và tính sao
    /// đều do <see cref="LessonPlayer"/> lo; lớp này chỉ vẽ mục hiện tại và chuyển thao tác của người học cho nó.
    /// Lượt ôn tập dùng chung màn này, chỉ khác nguồn câu hỏi và nơi quay về.
    /// Gặp hoạt động dùng thẻ thì ẩn nền và nhường chỗ cho <see cref="LessonArUi"/>.
    /// </summary>
    public sealed class LessonScreen : MonoBehaviour
    {
        const int Side = 54;
        const float TopHeight = 190, ButtonHeight = 160;

        static readonly Color CheckOff = UIFactory.Hex("#9fe09e");

        /// <summary>Một ô chọn được: đáp án A B C D hoặc một loại trong câu phân loại.</summary>
        sealed class Choice
        {
            public Button Button;
            public Image Box;
            public Outline[] Lines;
            public TextMeshProUGUI Text;   // chữ đổi màu theo trạng thái
            public Outline[] KeyLines;     // viền ô chữ cái, null ở câu phân loại

            public void Paint(Color fill, Color line, Color text)
            {
                Box.color = fill;
                Text.color = text;
                foreach (var l in Lines) l.effectColor = line;
                if (KeyLines != null) foreach (var l in KeyLines) l.effectColor = line;
            }

            public void Normal() => Paint(UIFactory.Surface, UIFactory.Line2, KeyLines != null ? UIFactory.Text3 : UIFactory.Text2);
            public void Selected() => Paint(UIFactory.PrimarySoft, UIFactory.Primary, UIFactory.PrimaryDark);
            public void Right() => Paint(UIFactory.GreenSoft, UIFactory.Green, UIFactory.GreenDark);
            public void Wrong() => Paint(UIFactory.RedSoft, UIFactory.Red, UIFactory.RedDark);
        }

        RectTransform _root, _top, _segments, _viewport, _body, _foot;
        Image _back, _footBack;
        LessonArUi _ar;
        Button _main;
        LessonPlayer _player;
        /// <summary>Phần Mở đầu có hai trang: 0 là mục tiêu, 1 là câu hỏi mở đầu.</summary>
        int _introPage;
        /// <summary>Đã chọn làm lại câu sai ở cuối bài.</summary>
        bool _retryChosen;

        // ---------------- Khung màn hình ----------------

        public void Init(RectTransform hudRoot, string nodeId)
        {
            // Nền nằm ngoài vùng an toàn để che cả phần camera sau tai thỏ và thanh gạt.
            _back = Plain(hudRoot.parent, "LessonBackground", UIFactory.Bg);
            UIFactory.Anchor(_back.rectTransform, 0, 0, 1, 1);
            _back.transform.SetAsFirstSibling();
            _ar = LessonArUi.Create(GetComponent<GameModeManager>(), Back, BackToMenu);

            var panel = Plain(hudRoot, "LessonScreen", UIFactory.Bg);
            panel.raycastTarget = true; // chặn chạm xuống mô hình và nút AR phía sau
            _root = panel.rectTransform;
            UIFactory.Anchor(_root, 0, 0, 1, 1);

            _top = UIFactory.Empty(_root, "Top");
            UIFactory.Anchor(_top, 0, 1, 1, 1);
            _top.pivot = new Vector2(0.5f, 1);
            _top.sizeDelta = new Vector2(-72, 110);
            _top.anchoredPosition = new Vector2(0, -60);
            UIFactory.Horizontal(_top, 30, 0, false).childForceExpandHeight = false;
            TopButton("back", "BackArrow", Back);
            _segments = UIFactory.Empty(_top, "Segments");
            UIFactory.Horizontal(_segments, 10, 0);
            UIFactory.Width(_segments, 0, 1);
            UIFactory.Size(_segments, 32, 32, 0); // 0: không giãn theo chiều cao thanh trên

            TopButton("close", "Close", BackToMenu);

            _body = UIFactory.ScrollList(_root, "Body", 30);
            _viewport = (RectTransform)_body.parent;
            UIFactory.Anchor(_viewport, 0, 0, 1, 1);
            UIFactory.Pad(_body.GetComponent<VerticalLayoutGroup>(), Side, Side, 20, 50);

            _footBack = Plain(_root, "Foot", UIFactory.Surface);
            _footBack.raycastTarget = true;
            _foot = _footBack.rectTransform;
            UIFactory.Anchor(_foot, 0, 0, 1, 0);
            _foot.pivot = new Vector2(0.5f, 0);
            UIFactory.Pad(UIFactory.Vertical(_foot, 28), 48, 48, 36, 60);
            _foot.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            Open(nodeId);
        }

        static Image Plain(Transform parent, string name, Color color)
        {
            var img = UIFactory.Box(parent, name, color, 4);
            img.type = Image.Type.Simple;
            img.sprite = null;
            return img;
        }

        /// <summary>Nút tròn không nền ở thanh trên.</summary>
        void TopButton(string icon, string name, Action onClick)
        {
            var b = UIFactory.RoundButton(_top, icon, onClick, 110);
            b.name = name;
            b.GetComponent<Image>().color = new Color(1, 1, 1, 0);
            if (b.TryGetComponent<Shadow>(out var shadow)) shadow.enabled = false;
            b.transform.GetChild(0).GetComponent<Image>().color = UIFactory.Text3;
        }

        /// <summary>Mũi tên: lùi một bước. Đang ở bước đầu của phần thì về lộ trình.</summary>
        void Back()
        {
            if (_player.IsRetry && _retryChosen && _player.Index == 0) _retryChosen = false; // về màn chọn làm lại hay tiếp tục
            else if (_introPage > 0) _introPage = 0;
            else if (!_player.Previous()) { BackToMenu(); return; }
            Render();
        }

        /// <summary>Dấu X: thoát khỏi phần đang học, về lộ trình (hoặc Ôn tập).</summary>
        void BackToMenu()
        {
            _ar.Leave();
            AppSession.MenuPage = _player.IsReview ? "review" : "path";
            SceneManager.LoadScene("Menu");
        }

        // ---------------- Luồng một phần ----------------

        /// <summary>Bắt đầu một phần từ mục đầu tiên; mã ReviewLesson là lượt ôn các câu trong Ôn tập.</summary>
        void Open(string nodeId)
        {
            AppSession.LessonNode = nodeId;
            _player = nodeId == AppSession.ReviewLesson ? LessonPlayer.ForReview(GameData.Lessons, ProgressStore.Lessons)
                : LessonPlayer.ForNode(GameData.Lessons, ProgressStore.Lessons, nodeId);
            _introPage = 0;
            _retryChosen = false;
            if (_player.IsReview && _player.Current == null) BackToMenu();
            else Render();
        }

        /// <summary>Vẽ mục hiện tại. Mở đầu và Em đã học không có mục nên vẽ theo loại phần.</summary>
        void Render()
        {
            if (_player.IsRetry && !_retryChosen) { RenderRetryChoice(); return; }
            var item = _player.Current;
            if (item != null && item.UsesAr)
            {
                _back.gameObject.SetActive(false);
                _root.gameObject.SetActive(false);
                _ar.Enter(item, $"{(_player.IsReview ? "Ôn tập" : "Bài " + _player.Unit.No)} · {_player.Index + 1}/{_player.Count}", _player.IsRevisit, FinishActivity);
                return;
            }
            ShowPanel();
            Clear(_body);
            ResetFoot(UIFactory.Surface);
            ShowTop(true);
            if (item == null)
            {
                if (_player.Node.Kind == NodeKind.Intro) RenderIntro();
                else RenderSummary();
            }
            else
                switch (item.Kind)
                {
                    case ItemKind.Read: RenderRead(item); break;
                    case ItemKind.Question: RenderQuestion(item); break;
                    case ItemKind.Classify: RenderClassify(item); break;
                    default: RenderConductivity(); break;
                }
            RenderSegments();
            FitBody();
            _body.anchoredPosition = Vector2.zero;
        }

        /// <summary>Rời hoạt động AR (nếu đang làm) và hiện lại nền đặc che camera.</summary>
        void ShowPanel()
        {
            _ar.Leave();
            _back.gameObject.SetActive(true);
            _root.gameObject.SetActive(true);
        }

        void Next()
        {
            // Làm lại xong các câu sai của bài thì mới tới màn Em đã học.
            if (_player.Next() || (!_player.IsReview && _player.Node.Kind == NodeKind.Summary)) Render();
            else FinishNode();
        }

        void FinishNode()
        {
            if (_player.IsReview)
            {
                int right = _player.Finish().Right; // câu đúng đã rời danh sách và được lưu ngay khi chấm
                MenuController.Notice = $"Xong lượt ôn tập: đúng {right}/{_player.Count} câu.";
                BackToMenu();
                return;
            }
            var kind = _player.Node.Kind;
            var result = _player.Finish();
            ProgressStore.SaveLessons();
            if (kind == NodeKind.Intro) Open(result.NextNodeId);
            else if (kind == NodeKind.Summary) BackToMenu();
            else RenderResult(result);
        }

        // ---------------- Mở đầu, Em đã học ----------------

        void RenderIntro()
        {
            var u = _player.Unit;
            if (_introPage == 0)
            {
                Eyebrow($"BÀI {u.No} · SGK {u.Pages}");
                Title(u.Title);
                Heading("Mục tiêu");
                foreach (var g in u.Goals)
                {
                    var card = UIFactory.CardBox(_body, "Goal", 36, 0);
                    var row = UIFactory.Empty(card, "Row");
                    var h = UIFactory.Horizontal(row, 24, 0, false);
                    h.childAlignment = TextAnchor.UpperLeft; h.childForceExpandHeight = false;
                    UIFactory.Icon(row, "check", 48, UIFactory.GreenDark);
                    UIFactory.Width(UIFactory.Label(row, g, UIFactory.FontSmall, Weight.Bold), 0, 1);
                }
                MainButton("TIẾP TỤC", () => { _introPage = 1; Render(); });
                return;
            }
            Eyebrow($"MỞ ĐẦU · SGK {_player.Node.Page}");
            Note("Câu hỏi mở đầu", u.IntroQuestion, UIFactory.FontBody);
            UIFactory.Label(_body, "Hãy suy nghĩ về câu hỏi này. Em sẽ tìm ra câu trả lời qua các mục của bài.", UIFactory.FontSmall, Weight.Bold,
                TextAlignmentOptions.TopLeft, UIFactory.Text2);
            MainButton("BẮT ĐẦU HỌC", FinishNode);
        }

        /// <summary>Học hết bài mà còn câu sai: cho chọn làm lại ngay hoặc sang màn Em đã học.</summary>
        void RenderRetryChoice()
        {
            ShowPanel();
            Clear(_body);
            ResetFoot(UIFactory.Surface);
            ShowTop(true);
            Clear(_segments);
            UIFactory.Size(UIFactory.Empty(_body, "Spacer"), 160, 160);
            UIFactory.Label(_body, $"Em đã học hết bài {_player.Unit.No}!", UIFactory.FontTitle, Weight.Black, TextAlignmentOptions.Center);
            UIFactory.Label(_body, $"Còn {_player.Count} câu trả lời sai. Em muốn làm lại ngay không?", UIFactory.FontBody, Weight.Bold,
                TextAlignmentOptions.Center, UIFactory.Text2);
            UIFactory.Label(_body, "Các câu này vẫn nằm trong Ôn tập, em có thể làm lại sau. Số sao không đổi.", UIFactory.FontSmall, Weight.Bold,
                TextAlignmentOptions.Center, UIFactory.Text3);
            MainButton("LÀM LẠI CÂU SAI", () => { _retryChosen = true; Render(); });
            UIFactory.Button(_foot, "Tiếp tục", () => { _player.SkipRetry(); Render(); }, ButtonStyle.White, UIFactory.FontButton, ButtonHeight).name = "SkipRetry";
            FitBody();
            _body.anchoredPosition = Vector2.zero;
        }

        void RenderSummary()
        {
            var u = _player.Unit;
            var score = ProgressStore.Lessons.Score(u);
            var stars = UIFactory.Empty(_body, "Stars");
            UIFactory.Horizontal(stars, 18, 0, false).childForceExpandHeight = false;
            for (int i = 0; i < 3; i++) UIFactory.Icon(stars, "star", 130, i < score.Stars ? UIFactory.Yellow : UIFactory.Line2);
            UIFactory.Label(_body, $"Hoàn thành bài {u.No}!", UIFactory.FontTitle, Weight.Black, TextAlignmentOptions.Center);
            if (score.Total > 0)
                UIFactory.Label(_body, $"Đúng ngay lần đầu {score.Right}/{score.Total} câu", UIFactory.FontSmall, Weight.Bold, TextAlignmentOptions.Center, UIFactory.Text2);
            Heading("Em đã học");
            foreach (var s in u.Summary)
                UIFactory.Label(UIFactory.CardBox(_body, "Point", 36, 0), s, UIFactory.FontSmall, Weight.Bold);
            Heading("Em có thể");
            Definition(u.CanDo);
            Note("Quay lại câu hỏi mở đầu", u.IntroQuestion);
            MainButton("HOÀN THÀNH", FinishNode);
        }

        // ---------------- Đọc ----------------

        void RenderRead(LessonItem item)
        {
            Eyebrow(_player.Node.Title);
            Title(item.Title);
            if (item.Definition != null) Definition(item.Definition);
            foreach (var p in item.Paragraphs)
                UIFactory.Label(_body, p, UIFactory.FontBody, Weight.Bold, TextAlignmentOptions.TopLeft, UIFactory.Text2).lineSpacing = 8;
            if (item.Figure != null) LessonFigures.Build(item.Figure, _body);
            if (item.Know != null) Note("Em có biết", item.Know);
            MainButton("TIẾP TỤC", Next);
        }

        // ---------------- Trắc nghiệm ----------------

        void RenderQuestion(LessonItem item)
        {
            QuestionHead(item);
            int chosen = -1;
            var choices = new List<Choice>();
            for (int i = 0; i < item.Options.Count; i++)
            {
                int k = i;
                var c = OptionRow(Letter(i), item.Options[i]);
                choices.Add(c);
                c.Button.onClick.AddListener(() =>
                {
                    chosen = k;
                    for (int j = 0; j < choices.Count; j++) if (j == k) choices[j].Selected(); else choices[j].Normal();
                    EnableMain(true);
                });
            }
            MainButton("KIỂM TRA", () =>
            {
                bool ok = _player.AnswerQuestion(chosen);
                for (int j = 0; j < choices.Count; j++)
                {
                    choices[j].Button.interactable = false;
                    if (j == item.Answer) choices[j].Right();
                    else if (j == chosen) choices[j].Wrong();
                }
                ShowAnswer(item, ok, $"{Letter(item.Answer)}. {item.Options[item.Answer]}");
            });
            EnableMain(false);
        }

        static string Letter(int i) => ((char)('A' + i)).ToString();

        Choice OptionRow(string letter, string text)
        {
            var box = UIFactory.Box(_body, "Option " + letter, UIFactory.Surface, 44);
            box.raycastTarget = true;
            var h = UIFactory.Horizontal(box.rectTransform, 30, 0, false);
            UIFactory.Pad(h, 36, 36, 32, 32);
            h.childAlignment = TextAnchor.MiddleLeft; h.childForceExpandHeight = false;
            var key = UIFactory.Box(box.transform, "Key", UIFactory.Surface, 24);
            UIFactory.Width(key, 84);
            UIFactory.Size(key, 84, 84);
            var kt = UIFactory.Label(key.transform, letter, UIFactory.FontSmall, Weight.Black, TextAlignmentOptions.Center);
            UIFactory.Anchor(kt.rectTransform, 0, 0, 1, 1);
            UIFactory.Width(UIFactory.Label(box.transform, text, UIFactory.FontBody, Weight.Bold, TextAlignmentOptions.Left), 0, 1);
            var c = new Choice { Button = Tappable(box), Box = box, Lines = Border(box), Text = kt, KeyLines = Border(key) };
            c.Normal();
            return c;
        }

        // ---------------- Phân loại ----------------

        void RenderClassify(LessonItem item)
        {
            QuestionHead(item);
            var chosen = Enumerable.Repeat(-1, item.Rows.Count).ToArray();
            var chips = new List<Choice[]>();
            var notes = new List<TextMeshProUGUI>();
            for (int i = 0; i < item.Rows.Count; i++)
            {
                int r = i;
                var card = UIFactory.CardBox(_body, "Row " + item.Rows[i].Label, 30, 18);
                UIFactory.Label(card, item.Rows[i].Label, UIFactory.FontBody, Weight.Black);
                var line = UIFactory.Empty(card, "Chips");
                UIFactory.Horizontal(line, 18, 0, false);
                var row = new Choice[item.Categories.Count];
                for (int j = 0; j < row.Length; j++)
                {
                    int k = j;
                    row[j] = Chip(line, item.Categories[j]);
                    row[j].Button.onClick.AddListener(() =>
                    {
                        chosen[r] = k;
                        for (int x = 0; x < row.Length; x++) if (x == k) row[x].Selected(); else row[x].Normal();
                        EnableMain(chosen.All(v => v >= 0)); // đủ mọi dòng mới kiểm tra được
                    });
                }
                chips.Add(row);
                var note = UIFactory.Label(card, item.Rows[i].Note, UIFactory.FontTiny, Weight.Bold, TextAlignmentOptions.TopLeft, UIFactory.Text2);
                note.gameObject.SetActive(false);
                notes.Add(note);
            }
            MainButton("KIỂM TRA", () =>
            {
                bool ok = _player.AnswerClassify(chosen);
                for (int i = 0; i < chips.Count; i++)
                {
                    for (int j = 0; j < chips[i].Length; j++)
                    {
                        chips[i][j].Button.interactable = false;
                        if (j == item.Rows[i].Answer) chips[i][j].Right();
                        else if (j == chosen[i]) chips[i][j].Wrong();
                    }
                    notes[i].gameObject.SetActive(!string.IsNullOrEmpty(item.Rows[i].Note));
                }
                ShowAnswer(item, ok, "xem đáp án đánh dấu xanh ở từng dòng");
            });
            EnableMain(false);
        }

        static Choice Chip(Transform parent, string text)
        {
            var box = UIFactory.Box(parent, "Chip " + text, UIFactory.Surface, 28);
            box.raycastTarget = true;
            UIFactory.Pad(UIFactory.Vertical(box.rectTransform, 0, 0, false, TextAnchor.MiddleCenter), 8, 8, 20, 20);
            UIFactory.Width(box, 0, 1); // các loại chia đều bề rộng
            var label = UIFactory.Label(box.transform, text, UIFactory.FontTiny, Weight.Black, TextAlignmentOptions.Center);
            var c = new Choice { Button = Tappable(box), Box = box, Lines = Border(box), Text = label };
            c.Normal();
            return c;
        }

        // ---------------- Hoạt động ----------------

        void RenderConductivity()
        {
            Eyebrow(_player.Node.Title);
            Title("Hoạt động: thử tính dẫn điện");
            UIFactory.Label(_body, "Cho chân kim loại của dụng cụ thử lần lượt tiếp xúc với từng mẫu (Hình 11.3). Đèn sáng thì chất dẫn điện.",
                UIFactory.FontSmall, Weight.Bold, TextAlignmentOptions.TopLeft, UIFactory.Text2);
            MainButton("Thử đủ 3 mẫu để tiếp tục", () => FinishActivity(0));
            EnableMain(false);
            ConductivityView.Create(_body, () => { UIFactory.SetButtonText(_main, "TIẾP TỤC"); EnableMain(true); });
        }

        /// <param name="errors">Số lần ghép sai; chỉ bài ghép thẻ (Build) bị chấm theo số này.</param>
        void FinishActivity(int errors)
        {
            _player.FinishActivity(errors);
            ProgressStore.SaveLessons();
            Next();
        }

        // ---------------- Chấm và kết quả ----------------

        void ShowAnswer(LessonItem item, bool ok, string answer)
        {
            ProgressStore.SaveLessons();
            ResetFoot(ok ? UIFactory.GreenSoft : UIFactory.RedSoft);
            var head = UIFactory.Empty(_foot, "Verdict");
            var h = UIFactory.Horizontal(head, 20, 0, false);
            h.childAlignment = TextAnchor.MiddleLeft; h.childForceExpandHeight = false;
            UIFactory.Icon(head, ok ? "check" : "close", 56, ok ? UIFactory.GreenDark : UIFactory.RedDark);
            UIFactory.Label(head, ok ? "Chính xác!" : "Chưa đúng", UIFactory.FontH2, Weight.Black, TextAlignmentOptions.Left, ok ? UIFactory.GreenDark : UIFactory.RedDark);
            if (!ok) UIFactory.Label(_foot, "Đáp án đúng: " + answer, UIFactory.FontSmall, Weight.Black);
            if (!string.IsNullOrEmpty(item.Explanation))
                UIFactory.Label(_foot, item.Explanation, UIFactory.FontSmall, Weight.Bold, TextAlignmentOptions.TopLeft, UIFactory.Text2);
            MainButton("TIẾP TỤC", Next, ok ? ButtonStyle.Green : ButtonStyle.Red);
            FitBody();
        }

        void RenderResult(NodeResult r)
        {
            ShowPanel();
            Clear(_body);
            ResetFoot(UIFactory.Surface);
            ShowTop(false);
            UIFactory.Size(UIFactory.Empty(_body, "Spacer"), 160, 160);
            var row = UIFactory.Empty(_body, "Badge");
            UIFactory.Horizontal(row, 0, 0, false).childForceExpandHeight = false;
            var badge = UIFactory.Box(row, "Circle", UIFactory.GreenSoft, 128);
            UIFactory.Width(badge, 260);
            UIFactory.Size(badge, 260, 260);
            UIFactory.Anchor((RectTransform)UIFactory.Icon(badge.transform, "check", 130, UIFactory.GreenDark).transform, 0.25f, 0.25f, 0.75f, 0.75f);
            UIFactory.Label(_body, "Hoàn thành mục!", UIFactory.FontTitle, Weight.Black, TextAlignmentOptions.Center);
            UIFactory.Label(_body, _player.Node.Title, UIFactory.FontBody, Weight.Bold, TextAlignmentOptions.Center, UIFactory.Text2);
            var stats = UIFactory.Empty(_body, "Stats");
            UIFactory.Horizontal(stats, 24, 0, false);
            Stat(stats, "ĐÚNG LẦN ĐẦU", r.Total > 0 ? Mathf.RoundToInt(100f * r.Right / r.Total) + "%" : "–", UIFactory.GreenDark);
            Stat(stats, "HOẠT ĐỘNG", r.Activities.ToString(), UIFactory.Primary);
            Stat(stats, "VÀO ÔN TẬP", r.AddedToReview.ToString(), UIFactory.Orange);

            string next = r.NextNodeId;
            MainButton("Tiếp tục: " + GameData.Lessons.Node(next).Title, () => Open(next));
            UIFactory.Button(_foot, "Về lộ trình", BackToMenu, ButtonStyle.White, UIFactory.FontButton, ButtonHeight).name = "Back";
            FitBody();
            _body.anchoredPosition = Vector2.zero;
        }

        static void Stat(Transform parent, string label, string value, Color color)
        {
            var card = UIFactory.CardBox(parent, "Stat " + label, 24, 6);
            UIFactory.Width(card, 0, 1);
            UIFactory.Label(card, label, UIFactory.FontTiny, Weight.Black, TextAlignmentOptions.Center, UIFactory.Text2);
            UIFactory.Label(card, value, UIFactory.FontTitle, Weight.Black, TextAlignmentOptions.Center, color);
        }

        // ---------------- Khối dựng chung ----------------

        void Eyebrow(string text) => UIFactory.Label(_body, text, UIFactory.FontTiny, Weight.Black, TextAlignmentOptions.Left, UIFactory.Purple);
        void Title(string text) => UIFactory.Label(_body, text, UIFactory.FontH2, Weight.Black);
        void Heading(string text) => UIFactory.Label(_body, text, UIFactory.FontBody, Weight.Black);

        /// <summary>Khung xanh: định nghĩa, "Em có thể".</summary>
        void Definition(string text)
        {
            var card = UIFactory.CardBox(_body, "Definition", 40, 0, UIFactory.PrimarySoft);
            UIFactory.Label(card, text, UIFactory.FontBody, Weight.Black, TextAlignmentOptions.TopLeft, UIFactory.PrimaryDark);
        }

        /// <summary>Khung vàng: "Em có biết", câu hỏi mở đầu.</summary>
        void Note(string title, string text, float size = UIFactory.FontSmall)
        {
            var card = UIFactory.CardBox(_body, "Note", 40, 10, UIFactory.YellowSoft);
            UIFactory.Label(card, title, UIFactory.FontSmall, Weight.Black, TextAlignmentOptions.TopLeft, UIFactory.OrangeDark);
            UIFactory.Label(card, text, size, Weight.Bold);
        }

        /// <summary>Nhãn câu trong SGK, nhãn "Làm lại câu sai" và đề bài.</summary>
        void QuestionHead(LessonItem item)
        {
            var row = UIFactory.Empty(_body, "Tags");
            var h = UIFactory.Horizontal(row, 18, 0, false);
            h.childAlignment = TextAnchor.MiddleLeft; h.childForceExpandHeight = false;
            Tag(row, "SGK · " + item.SgkLabel, UIFactory.PurpleSoft, UIFactory.PurpleDark);
            if (_player.IsReview) Tag(row, "Ôn tập · Bài " + _player.Unit.No, UIFactory.OrangeSoft, UIFactory.OrangeDark);
            if (_player.IsRetry) Tag(row, "Làm lại câu sai", UIFactory.OrangeSoft, UIFactory.OrangeDark);
            UIFactory.Label(_body, item.Text, UIFactory.FontH3, Weight.Black);
        }

        static void Tag(Transform parent, string text, Color fill, Color color)
        {
            var box = UIFactory.Box(parent, "Tag", fill, 26);
            UIFactory.Pad(UIFactory.Vertical(box.rectTransform, 0), 26, 26, 12, 12);
            UIFactory.Width(box, -1, 0); // rộng vừa chữ, không giãn hết dòng
            UIFactory.Label(box.transform, text, UIFactory.FontTiny, Weight.Black, TextAlignmentOptions.Center, color).textWrappingMode = TextWrappingModes.NoWrap;
        }

        static Button Tappable(Image box)
        {
            var b = box.gameObject.AddComponent<Button>();
            b.transition = Selectable.Transition.None;
            return b;
        }

        static Outline[] Border(Image box)
        {
            var a = box.gameObject.AddComponent<Outline>(); a.effectDistance = new Vector2(4, -4);
            var b = box.gameObject.AddComponent<Outline>(); b.effectDistance = new Vector2(-4, 4);
            return new[] { a, b };
        }

        /// <summary>Nút chính ở chân màn hình; tên phần dài thì chữ tự nhỏ lại cho vừa nút.</summary>
        void MainButton(string text, Action onClick, ButtonStyle style = ButtonStyle.Green)
        {
            _main = UIFactory.Button(_foot, text, onClick, style, UIFactory.FontButton, ButtonHeight);
            _main.name = "Main";
            var label = _main.transform.Find("Label").GetComponent<TextMeshProUGUI>();
            label.enableAutoSizing = true;
            label.fontSizeMin = UIFactory.FontTiny * 0.8f;
            label.fontSizeMax = label.fontSize;
        }

        void EnableMain(bool on)
        {
            _main.interactable = on;
            UIFactory.SetButtonStyle(_main, ButtonStyle.Green);
            if (!on) _main.GetComponent<Image>().color = CheckOff;
        }

        void ShowTop(bool on)
        {
            _top.gameObject.SetActive(on);
            _viewport.offsetMax = new Vector2(0, on ? -TopHeight : 0);
        }

        /// <summary>Thanh tiến độ chia đoạn: đã qua màu xanh, đang làm xanh nhạt. Lượt làm lại câu sai ở cuối bài cũng chia đoạn theo số câu.</summary>
        void RenderSegments()
        {
            Clear(_segments);
            var kind = _player.IsReview || _player.IsRetry ? NodeKind.Section : _player.Node.Kind;
            int count = kind == NodeKind.Section ? _player.Count : kind == NodeKind.Intro ? 2 : 1;
            int index = kind == NodeKind.Section ? _player.Index : _introPage;
            for (int i = 0; i < count; i++)
                UIFactory.Box(_segments, "Segment", i < index ? UIFactory.Green : i == index ? CheckOff : UIFactory.Line2, 16);
        }

        void ResetFoot(Color color)
        {
            Clear(_foot);
            _footBack.color = color;
        }

        /// <summary>Chừa đúng chiều cao chân màn hình để nội dung cuộn hết được, kể cả khi lời giải thích dài.</summary>
        void FitBody()
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(_foot);
            _viewport.offsetMin = new Vector2(0, _foot.rect.height);
        }

        /// <summary>Xoá các con. Destroy chỉ chạy cuối khung hình nên tắt đi trước để không bị tính vào bố cục.</summary>
        static void Clear(Transform t)
        {
            foreach (Transform c in t)
            {
                c.gameObject.SetActive(false);
                Destroy(c.gameObject);
            }
        }
    }
}
