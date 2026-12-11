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
    /// Scene Menu kiểu app học tập: Trang chủ (lời chào, ô "tiếp tục", ô chế độ), Lộ trình 4 bài,
    /// Hướng dẫn, Kết quả + xuất CSV, thanh điều hướng dưới đáy.
    /// </summary>
    public sealed class MenuController : MonoBehaviour
    {
        public const float NavHeight = 220;
        const int Side = 54;

        Canvas _canvas;
        RectTransform _safe, _page;
        MoleculeDatabase _db;
        readonly Dictionary<string, (Image bg, Image icon, TextMeshProUGUI label)> _nav = new Dictionary<string, (Image, Image, TextMeshProUGUI)>();

        void Start()
        {
            _db = GameData.Db;
            var cam = Camera.main;
            if (cam != null) { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = UIFactory.Bg; }
            _canvas = UIFactory.CreateCanvas("MenuCanvas");
            var bg = UIFactory.Box(_canvas.transform, "Background", UIFactory.Bg, 4);
            bg.type = Image.Type.Simple; bg.sprite = null;
            UIFactory.Anchor(bg.rectTransform, 0, 0, 1, 1);
            _safe = UIFactory.Empty(_canvas.transform, "SafeRoot");
            UIFactory.Anchor(_safe, 0, 0, 1, 1);
            BuildNav();
            Show(AppSession.MenuPage ?? "home");
        }

        // ---------------- Thanh điều hướng ----------------

        void BuildNav()
        {
            var nav = UIFactory.Box(_safe, "Nav", UIFactory.Surface, 4);
            nav.type = Image.Type.Simple; nav.sprite = null;
            var rt = nav.rectTransform;
            UIFactory.Anchor(rt, 0, 0, 1, 0);
            rt.pivot = new Vector2(0.5f, 0);
            rt.sizeDelta = new Vector2(0, NavHeight);
            var line = UIFactory.Box(rt, "Line", UIFactory.Line, 2);
            line.type = Image.Type.Simple; line.sprite = null;
            UIFactory.Anchor(line.rectTransform, 0, 1, 1, 1);
            line.rectTransform.sizeDelta = new Vector2(0, 5);
            var items = UIFactory.Empty(rt, "Items");
            UIFactory.Anchor(items, 0, 0, 1, 1);
            var h = UIFactory.Horizontal(items, 12, 0);
            UIFactory.Pad(h, 18, 18, 16, 30);
            foreach (var (id, icon, label) in new[] { ("home", "home", "Trang chủ"), ("path", "path", "Lộ trình"), ("results", "chart", "Kết quả"), ("guide", "book", "Hướng dẫn") })
            {
                var item = UIFactory.Box(items, "Nav " + id, new Color(0, 0, 0, 0), 36);
                item.raycastTarget = true;
                UIFactory.Width(item, 0, 1); // 4 mục chia đều đúng 1/4 chiều ngang, không mục nào tràn ra ngoài
                var btn = item.gameObject.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                string target = id;
                btn.onClick.AddListener(() => Show(target));
                var col = item.rectTransform;
                UIFactory.Vertical(col, 6, 8, false, TextAnchor.MiddleCenter);
                var ic = UIFactory.Icon(col, icon, 64, UIFactory.Text3);
                var t = UIFactory.Label(col, label, UIFactory.FontTiny, Weight.Black, TextAlignmentOptions.Center, UIFactory.Text3);
                t.textWrappingMode = TextWrappingModes.NoWrap;
                _nav[id] = (item, ic, t);
            }
        }

        public void Show(string id)
        {
            AppSession.MenuPage = id;
            foreach (var kv in _nav)
            {
                bool on = kv.Key == id;
                kv.Value.bg.color = on ? UIFactory.PrimarySoft : new Color(0, 0, 0, 0);
                kv.Value.icon.color = on ? UIFactory.Primary : UIFactory.Text3;
                kv.Value.label.color = on ? UIFactory.Primary : UIFactory.Text3;
            }
            if (_page != null) Destroy(_page.parent.gameObject);
            _page = UIFactory.ScrollList(_safe, "Page " + id, 40);
            var viewport = (RectTransform)_page.parent;
            UIFactory.Anchor(viewport, 0, 0, 1, 1);
            viewport.offsetMin = new Vector2(0, NavHeight);
            UIFactory.Pad(_page.GetComponent<VerticalLayoutGroup>(), Side, Side, 120, 60);
            viewport.SetSiblingIndex(0);
            switch (id)
            {
                case "path": BuildPath(); break;
                case "results": BuildResults(); break;
                case "guide": BuildGuide(); break;
                default: BuildHome(); break;
            }
        }

        static void Go(AppSession.Mode mode, string lesson)
        {
            AppSession.CurrentMode = mode;
            AppSession.LessonId = lesson;
            SceneManager.LoadScene("ARMain");
        }

        LessonData CurrentLesson() => _db.Lessons.FirstOrDefault(l => !ProgressStore.LessonDone(l.Id)) ?? _db.Lessons.Last();

        // Mọi bài vào chế độ Nhiệm vụ: làm các nhiệm vụ ghép thẻ của bài (nếu có) rồi trắc nghiệm.
        // Bài octet không có nhiệm vụ nên vào thẳng trắc nghiệm; làm xong trắc nghiệm mới đánh dấu hoàn thành.
        void StartLesson(LessonData l) => Go(AppSession.Mode.Mission, l.Id);

        // ---------------- Trang chủ ----------------

        void BuildHome()
        {
            var top = UIFactory.Empty(_page, "Greet");
            var th = UIFactory.Horizontal(top, 20, 0, false);
            th.childForceExpandHeight = false; th.childAlignment = TextAnchor.MiddleLeft;
            var hello = UIFactory.Empty(top, "Hi");
            UIFactory.Vertical(hello, 0, 0);
            UIFactory.Width(hello, 0, 1);
            UIFactory.Label(hello, "Xin chào!", UIFactory.FontBody, Weight.Bold, TextAlignmentOptions.Left, UIFactory.Text2);
            UIFactory.Label(hello, "Hôm nay học gì?", UIFactory.FontTitle, Weight.Black);
            var chip = UIFactory.Box(top, "Stars", UIFactory.Surface, 60);
            var co = chip.gameObject.AddComponent<Outline>(); co.effectColor = UIFactory.Line; co.effectDistance = new Vector2(4, -4);
            var ch = UIFactory.Horizontal(chip.rectTransform, 12, 0, false);
            UIFactory.Pad(ch, 34, 34, 18, 18);
            UIFactory.Icon(chip.rectTransform, "star", 60, UIFactory.Yellow);
            UIFactory.Label(chip.rectTransform, ProgressStore.TotalStars().ToString(), UIFactory.FontH3, Weight.Black, TextAlignmentOptions.Center);
            chip.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;

            // Ô "Tiếp tục học".
            int done = _db.Lessons.Count(l => ProgressStore.LessonDone(l.Id));
            var cur = CurrentLesson();
            var hero = UIFactory.Box(_page, "Hero", UIFactory.Primary, 60);
            var hs = hero.gameObject.AddComponent<Shadow>(); hs.effectColor = UIFactory.PrimaryDark; hs.effectDistance = new Vector2(0, -14);
            UIFactory.Vertical(hero.rectTransform, 22, 54);
            var art = UIFactory.Icon(hero.transform, "molecule", 300, new Color(1, 1, 1, 0.25f));
            art.GetComponent<LayoutElement>().ignoreLayout = true;
            var art_rt = (RectTransform)art.transform;
            art_rt.anchorMin = art_rt.anchorMax = new Vector2(1, 1); art_rt.pivot = new Vector2(1, 1); art_rt.anchoredPosition = new Vector2(20, 10);
            UIFactory.Label(hero.transform, "TIẾP TỤC HỌC", UIFactory.FontTiny, Weight.Black, TextAlignmentOptions.Left, new Color(1, 1, 1, 0.85f));
            var ht = UIFactory.Label(hero.transform, cur.TitleVi, 62, Weight.Black, TextAlignmentOptions.Left, Color.white);
            ht.margin = new Vector4(0, 0, 260, 0);
            var bar = UIFactory.ProgressBar(hero.transform, new Color(1, 1, 1, 0.3f), Color.white, 34);
            bar.fillAmount = (float)done / _db.Lessons.Count;
            UIFactory.Label(hero.transform, $"{done}/{_db.Lessons.Count} bài đã xong", UIFactory.FontSmall, Weight.Black, TextAlignmentOptions.Left, new Color(1, 1, 1, 0.92f));
            var hb = UIFactory.Button(hero.transform, done == 0 ? "BẮT ĐẦU" : "HỌC TIẾP", () => StartLesson(cur), ButtonStyle.White, UIFactory.FontButton, 150);
            hb.transform.Find("Label").GetComponent<TextMeshProUGUI>().color = UIFactory.Primary;

            // Lưới chế độ học.
            UIFactory.Label(_page, "Chế độ học", UIFactory.FontH2, Weight.Black);
            var grid = UIFactory.Empty(_page, "Modes");
            var g = grid.gameObject.AddComponent<GridLayoutGroup>();
            g.cellSize = new Vector2((1080 - 2 * Side - 36) / 2f, 400);
            g.spacing = new Vector2(36, 36);
            g.constraint = GridLayoutGroup.Constraint.FixedColumnCount; g.constraintCount = 2;
            UIFactory.Size(grid, 836, 836);
            Tile(grid, "atom", UIFactory.PrimarySoft, UIFactory.Primary, "Khám phá", "Quét một thẻ để xem lớp electron", () => Go(AppSession.Mode.Explore, null));
            Tile(grid, "molecule", UIFactory.GreenSoft, UIFactory.GreenDark, "Ghép thẻ", "Đặt thẻ cạnh nhau để tạo chất", () => Go(AppSession.Mode.Assemble, null));
            int toReview = _db.Tasks.Count(t => ProgressStore.TaskNeedsReview(t.TaskId))
                         + _db.Questions.Count(q => ProgressStore.QuestionNeedsReview(q.Id));
            Tile(grid, "target", UIFactory.OrangeSoft, UIFactory.Orange, "Ôn tập",
                toReview > 0 ? $"{toReview} câu/nhiệm vụ làm sai cần ôn" : "Ôn lại nhiệm vụ và câu từng làm sai",
                () => Go(AppSession.Mode.Mission, AppSession.ReviewLesson));
            Tile(grid, "path", UIFactory.PurpleSoft, UIFactory.Purple, "Lộ trình", "4 bài của Chương 3", () => Show("path"));
            UIFactory.Label(_page, "Hóa học 10 · Chương 3 · Liên kết hóa học", UIFactory.FontTiny, Weight.Bold, TextAlignmentOptions.Center, UIFactory.Text3);
        }

        static void Tile(Transform parent, string icon, Color bg, Color fg, string title, string desc, Action onClick)
        {
            var box = UIFactory.Box(parent, "Tile " + title, UIFactory.Surface, 56);
            box.raycastTarget = true;
            var depth = box.gameObject.AddComponent<Shadow>(); depth.effectColor = UIFactory.Line2; depth.effectDistance = new Vector2(0, -12);
            var o = box.gameObject.AddComponent<Outline>(); o.effectColor = UIFactory.Line2; o.effectDistance = new Vector2(4, 4);
            var btn = box.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => onClick());
            box.gameObject.AddComponent<PressEffect>().Depth = depth;
            UIFactory.Vertical(box.rectTransform, 20, 42);
            var iconRow = UIFactory.Empty(box.rectTransform, "IconRow");
            var ir = UIFactory.Horizontal(iconRow, 0, 0, false);
            ir.childAlignment = TextAnchor.MiddleLeft;
            UIFactory.IconTile(iconRow, icon, bg, fg, 140);
            UIFactory.Size(iconRow, 140, 140);
            UIFactory.Label(box.rectTransform, title, UIFactory.FontH3, Weight.Black);
            UIFactory.Label(box.rectTransform, desc, UIFactory.FontSmall, Weight.Bold, TextAlignmentOptions.TopLeft, UIFactory.Text2);
        }

        // ---------------- Lộ trình ----------------

        static readonly (string icon, Color color, Color dark)[] LessonStyle =
        {
            ("atom", UIFactory.Primary, UIFactory.PrimaryDark),
            ("molecule", UIFactory.Purple, UIFactory.PurpleDark),
            ("molecule", UIFactory.Green, UIFactory.GreenDark),
            ("target", UIFactory.Orange, UIFactory.OrangeDark),
        };

        void BuildPath()
        {
            var unit = UIFactory.Box(_page, "Unit", UIFactory.Purple, 56);
            var us = unit.gameObject.AddComponent<Shadow>(); us.effectColor = UIFactory.PurpleDark; us.effectDistance = new Vector2(0, -14);
            UIFactory.Vertical(unit.rectTransform, 8, 50);
            UIFactory.Label(unit.transform, "CHƯƠNG 3", UIFactory.FontTiny, Weight.Black, TextAlignmentOptions.Left, new Color(1, 1, 1, 0.85f));
            UIFactory.Label(unit.transform, "Liên kết hóa học", UIFactory.FontH2, Weight.Black, TextAlignmentOptions.Left, Color.white);
            UIFactory.Label(unit.transform, "Hoàn thành từng bài để mở bài tiếp theo", UIFactory.FontSmall, Weight.Bold, TextAlignmentOptions.Left, new Color(1, 1, 1, 0.92f));

            var cur = CurrentLesson();
            for (int i = 0; i < _db.Lessons.Count; i++)
            {
                var l = _db.Lessons[i];
                bool lessonDone = ProgressStore.LessonDone(l.Id);
                bool isCur = l.Id == cur.Id && !lessonDone;
                bool locked = !lessonDone && !ProgressStore.LessonUnlocked(_db, l.Id);
                var st = LessonStyle[i % LessonStyle.Length];
                var color = lessonDone ? UIFactory.Yellow : isCur ? st.color : UIFactory.Hex("#c9cedb");
                var dark = lessonDone ? UIFactory.YellowDark : isCur ? st.dark : UIFactory.Hex("#aab1c2");
                if (i > 0) Centered(UIFactory.Box(_page, "Connector", UIFactory.Line2, 8).rectTransform, 16, 70);

                var dot = UIFactory.Box(_page, "Node " + l.Id, color, 100);
                dot.raycastTarget = true;
                var ds = dot.gameObject.AddComponent<Shadow>(); ds.effectColor = dark; ds.effectDistance = new Vector2(0, -16);
                var lesson = l;
                if (!locked)
                {
                    var db = dot.gameObject.AddComponent<Button>();
                    db.transition = Selectable.Transition.None;
                    db.onClick.AddListener(() => StartLesson(lesson));
                    dot.gameObject.AddComponent<PressEffect>().Depth = ds;
                }
                var ic = UIFactory.Icon(dot.transform, lessonDone ? "check" : locked ? "lock" : st.icon, 96, Color.white);
                UIFactory.Anchor((RectTransform)ic.transform, 0.26f, 0.26f, 0.74f, 0.74f);
                Centered(dot.rectTransform, 200, 190);

                var card = UIFactory.CardBox(_page, "Card " + l.Id, 40, 10);
                card.GetComponent<VerticalLayoutGroup>().childAlignment = TextAnchor.UpperCenter;
                string state = lessonDone ? "ĐÃ XONG" : isCur ? "BẮT ĐẦU" : "CHƯA MỞ";
                UIFactory.Label(card, state, UIFactory.FontTiny, Weight.Black, TextAlignmentOptions.Center, lessonDone ? UIFactory.YellowDark : isCur ? st.color : UIFactory.Text3);
                UIFactory.Label(card, l.TitleVi, UIFactory.FontH3, Weight.Black, TextAlignmentOptions.Center, locked ? UIFactory.Text3 : UIFactory.Text);
                UIFactory.Label(card, locked ? $"Hoàn thành {_db.Lessons[i - 1].TitleVi.Split('.')[0]} để mở bài này." : l.SummaryVi, UIFactory.FontSmall, Weight.Bold, TextAlignmentOptions.Center, UIFactory.Text2);
                int stars = l.TaskIds.Sum(id => Mathf.Max(0, ProgressStore.Stars(id)));
                if (l.TaskIds.Count > 0) StarsRow(card, stars, l.TaskIds.Count * 3);
                if (lessonDone)
                    UIFactory.Label(card, $"Điểm bài {ProgressStore.FormatScore(ProgressStore.LessonScore(l))}/10", UIFactory.FontSmall, Weight.Black,
                        TextAlignmentOptions.Center, UIFactory.GreenDark);
            }
        }

        static void Centered(RectTransform child, float w, float h)
        {
            var row = UIFactory.Empty(child.parent, "C " + child.name);
            row.SetSiblingIndex(child.GetSiblingIndex());
            child.SetParent(row, false);
            var hl = UIFactory.Horizontal(row, 0, 0, false);
            hl.childAlignment = TextAnchor.MiddleCenter; hl.childForceExpandHeight = false;
            UIFactory.Width(child, w);
            UIFactory.Size(child, h, h);
            UIFactory.Size(row, h, h);
        }

        static void StarsRow(Transform parent, int stars, int max)
        {
            var row = UIFactory.Empty(parent, "Stars");
            var h = UIFactory.Horizontal(row, 10, 0, false);
            h.childAlignment = TextAnchor.MiddleCenter;
            UIFactory.Icon(row, "star", 50, UIFactory.Yellow);
            UIFactory.Label(row, $"{stars}/{max}", UIFactory.FontSmall, Weight.Black, TextAlignmentOptions.Left, UIFactory.YellowDark).textWrappingMode = TextWrappingModes.NoWrap;
            UIFactory.Size(row, 56, 56);
        }

        // ---------------- Hướng dẫn ----------------

        void BuildGuide()
        {
            UIFactory.Label(_page, "Hướng dẫn", UIFactory.FontTitle, Weight.Black);
            (string, string)[] steps =
            {
                ("Chuẩn bị thẻ", "In bộ 21 thẻ 7 × 7 cm đúng tỉ lệ 100%, đặt trên bàn phẳng đủ sáng."),
                ("Mở camera", "Cho phép camera. Giữ máy cách thẻ 30–40 cm. App nhận tối đa 5 thẻ cùng lúc."),
                ("Khám phá", "Đưa một thẻ vào khung hình để xem lớp electron và số electron còn thiếu."),
                ("Ghép", "Đặt các thẻ sát nhau (tâm cách dưới 8,5 cm), nguyên tử trung tâm ở giữa, ví dụ H – O – H."),
                ("Đọc phản hồi", "Xanh: đúng. Vàng: chưa đủ. Đỏ: sai. Xám: chưa có trong bài học."),
                ("Lộ trình", "Học 4 bài theo thứ tự: mỗi bài ghép thẻ rồi trắc nghiệm, có chấm sao và điểm."),
                ("Ôn tập", "Làm lại những nhiệm vụ và câu trắc nghiệm bạn từng làm sai."),
                ("Liên kết hydrogen", "Đưa hai thẻ phân tử (H₂O, NH₃, HF, CH₄) lại gần nhau."),
            };
            for (int i = 0; i < steps.Length; i++)
            {
                var card = UIFactory.Box(_page, "Step", UIFactory.Surface, 48);
                var o = card.gameObject.AddComponent<Outline>(); o.effectColor = UIFactory.Line; o.effectDistance = new Vector2(4, -4);
                var h = UIFactory.Horizontal(card.rectTransform, 32, 40, false);
                h.childAlignment = TextAnchor.UpperLeft; h.childForceExpandHeight = false;
                var num = UIFactory.Box(card.transform, "Num", UIFactory.PrimarySoft, 44);
                UIFactory.Width(num, 88); UIFactory.Size(num, 88, 88);
                var nt = UIFactory.Label(num.transform, (i + 1).ToString(), UIFactory.FontBody, Weight.Black, TextAlignmentOptions.Center, UIFactory.Primary);
                UIFactory.Anchor(nt.rectTransform, 0, 0, 1, 1);
                var col = UIFactory.Empty(card.transform, "Col");
                UIFactory.Vertical(col, 6, 0);
                UIFactory.Width(col, 0, 1);
                UIFactory.Label(col, steps[i].Item1, UIFactory.FontBody, Weight.Black);
                UIFactory.Label(col, steps[i].Item2, UIFactory.FontSmall, Weight.Bold, TextAlignmentOptions.TopLeft, UIFactory.Text2);
            }
        }

        // ---------------- Kết quả ----------------

        void BuildResults()
        {
            UIFactory.Label(_page, "Kết quả", UIFactory.FontTitle, Weight.Black);
            var records = ResultLogger.ReadAll();
            // Mỗi câu trắc nghiệm chỉ tính một lần theo kết quả tốt nhất (tránh đếm trùng khi làm lại) để phần trăm đúng chính xác.
            var questionBest = records
                .Where(r => (r.TryGetValue("taskId", out var t) ? t as string : "")?.StartsWith("Q") == true)
                .GroupBy(r => r.TryGetValue("taskId", out var t) ? t as string : "")
                .Select(g => g.Any(q => q.TryGetValue("stars", out var s) && s is double d && d > 0) ? 1 : 0)
                .ToList();
            int answered = questionBest.Count;
            int right = questionBest.Sum();
            int doneTasks = _db.Tasks.Count(t => ProgressStore.Stars(t.TaskId) >= 0);

            var stats = UIFactory.Empty(_page, "Stats");
            UIFactory.Horizontal(stats, 30, 0);
            Stat(stats, ProgressStore.TotalStars().ToString(), "Sao", UIFactory.YellowDark);
            Stat(stats, $"{doneTasks}/{_db.Tasks.Count}", "Nhiệm vụ", UIFactory.GreenDark);
            Stat(stats, answered > 0 ? $"{100 * right / answered}%" : "–", "Trắc nghiệm đúng", UIFactory.Primary);
            UIFactory.Size(stats, 230, 230);

            UIFactory.Label(_page, "Lần làm gần đây", UIFactory.FontH3, Weight.Black);
            var list = UIFactory.CardBox(_page, "Records", 0, 0);
            if (records.Count == 0)
            {
                var e = UIFactory.Label(list, "Chưa có kết quả. Làm thử một nhiệm vụ nhé!", UIFactory.FontSmall, Weight.Bold, TextAlignmentOptions.Center, UIFactory.Text3);
                e.margin = new Vector4(30, 50, 30, 50);
            }
            foreach (var r in records.AsEnumerable().Reverse().Take(30))
            {
                string id = r.TryGetValue("taskId", out var t) ? t as string : "";
                int stars = r.TryGetValue("stars", out var s) && s is double d ? (int)d : 0;
                string secs = r.TryGetValue("seconds", out var sc) ? Convert.ToString(sc, System.Globalization.CultureInfo.InvariantCulture) : "";
                string prompt = InSituQuestion.IsInSituId(id) ? "Câu hỏi nhanh sau khi ghép " + (_db.Task(id.Substring(3))?.TaskId ?? "")
                    : _db.Task(id)?.PromptVi ?? _db.Questions.FirstOrDefault(q => q.Id == id)?.PromptVi ?? "";
                var row = UIFactory.Empty(list, "Row");
                var h = UIFactory.Horizontal(row, 20, 0, false);
                UIFactory.Pad(h, 40, 40, 26, 26); h.childForceExpandHeight = false;
                var col = UIFactory.Empty(row, "Col");
                UIFactory.Vertical(col, 2, 0); UIFactory.Width(col, 0, 1);
                UIFactory.Label(col, id, UIFactory.FontBody, Weight.Black);
                UIFactory.Label(col, prompt.Length > 46 ? prompt.Substring(0, 46) + "…" : prompt, UIFactory.FontTiny, Weight.Bold, TextAlignmentOptions.Left, UIFactory.Text3);
                var right2 = UIFactory.Empty(row, "R");
                UIFactory.Vertical(right2, 2, 0, false, TextAnchor.UpperRight); UIFactory.Width(right2, 220);
                StarsInline(right2, stars, id.StartsWith("T") ? 3 : 1);
                UIFactory.Label(right2, secs + " giây", UIFactory.FontTiny, Weight.Bold, TextAlignmentOptions.Right, UIFactory.Text3);
                var sep = UIFactory.Box(list, "Sep", UIFactory.Line, 1);
                sep.type = Image.Type.Simple; sep.sprite = null; UIFactory.Size(sep, 3, 3);
            }

            var buttons = UIFactory.Empty(_page, "Buttons");
            UIFactory.Horizontal(buttons, 30, 0);
            UIFactory.Size(buttons, 150, 150);
            var clear = UIFactory.Button(buttons, "Xóa dữ liệu", () => { ResultLogger.Clear(); ProgressStore.ResetAll(); Show("results"); }, ButtonStyle.White);
            clear.transform.Find("Label").GetComponent<TextMeshProUGUI>().color = UIFactory.Red;
        }

        static void Stat(Transform parent, string value, string label, Color color)
        {
            var card = UIFactory.CardBox(parent, "Stat " + label, 26, 4);
            card.GetComponent<VerticalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
            UIFactory.Label(card, value, 72, Weight.Black, TextAlignmentOptions.Center, color);
            UIFactory.Label(card, label, UIFactory.FontTiny, Weight.Black, TextAlignmentOptions.Center, UIFactory.Text2);
        }

        static void StarsInline(Transform parent, int stars, int max)
        {
            var row = UIFactory.Empty(parent, "Stars");
            var h = UIFactory.Horizontal(row, 4, 0, false);
            h.childAlignment = TextAnchor.MiddleRight;
            for (int i = 0; i < max; i++) UIFactory.Icon(row, "star", 44, i < stars ? UIFactory.Yellow : UIFactory.Line2);
            UIFactory.Size(row, 48, 48);
        }
    }
}
