using System;
using System.Collections;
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
    /// Scene Menu kiểu app học tập: Trang chủ (lời chào, ô "tiếp tục", ô chế độ), Lộ trình 3 bài xổ xuống,
    /// Hướng dẫn, Kết quả + xuất CSV, thanh điều hướng dưới đáy.
    /// </summary>
    public sealed class MenuController : MonoBehaviour
    {
        public const float NavHeight = 220;
        const int Side = 54;

        Canvas _canvas;
        RectTransform _safe, _page;
        MoleculeDatabase _db;
        /// <summary>Mã bài đang xổ danh sách phần ở Lộ trình, null khi mọi bài thu gọn.</summary>
        string _openUnit;
        GameObject _toast;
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
            _openUnit = null;
            if (_toast != null) Destroy(_toast);
            foreach (var kv in _nav)
            {
                bool on = kv.Key == id;
                kv.Value.bg.color = on ? UIFactory.PrimarySoft : new Color(0, 0, 0, 0);
                kv.Value.icon.color = on ? UIFactory.Primary : UIFactory.Text3;
                kv.Value.label.color = on ? UIFactory.Primary : UIFactory.Text3;
            }
            Render(id);
        }

        /// <summary>Dựng lại nội dung trang, giữ nguyên thanh điều hướng.</summary>
        void Render(string id)
        {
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

        static void OpenNode(string nodeId)
        {
            AppSession.LessonNode = nodeId;
            Go(AppSession.Mode.Lesson, null);
        }

        // ---------------- Nhắc nhanh ----------------

        /// <summary>Khung tối ở đầu màn hình, tự tắt; câu dài hiện lâu hơn để kịp đọc.</summary>
        void Toast(string message)
        {
            if (_toast != null) Destroy(_toast);
            var box = UIFactory.Box(_safe, "Toast", UIFactory.Text, 40);
            var rt = box.rectTransform;
            UIFactory.Anchor(rt, 0, 1, 1, 1);
            rt.pivot = new Vector2(0.5f, 1);
            rt.offsetMin = new Vector2(Side, 0);
            rt.offsetMax = new Vector2(-Side, -40);
            UIFactory.Vertical(rt, 0, 40);
            box.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            UIFactory.Label(rt, message, UIFactory.FontSmall, Weight.Bold, TextAlignmentOptions.TopLeft, Color.white);
            _toast = box.gameObject;
            StartCoroutine(HideToast(_toast, Mathf.Clamp(message.Length * 0.05f, 2.4f, 8f)));
        }

        static IEnumerator HideToast(GameObject toast, float seconds)
        {
            yield return new WaitForSeconds(seconds);
            if (toast != null) Destroy(toast);
        }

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
            UIFactory.Label(chip.rectTransform, ProgressStore.Lessons.TotalStars.ToString(), UIFactory.FontH3, Weight.Black, TextAlignmentOptions.Center);
            chip.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;

            // Ô "Tiếp tục học".
            var book = GameData.Lessons;
            var progress = ProgressStore.Lessons;
            int total = book.Nodes.Count(), done = book.Nodes.Count(n => progress.NodesDone.Contains(n.Id));
            string next = progress.NextNode(book); // null khi đã học hết
            var unit = book.UnitOfNode(next);
            var hero = UIFactory.Box(_page, "Hero", UIFactory.Primary, 60);
            var hs = hero.gameObject.AddComponent<Shadow>(); hs.effectColor = UIFactory.PrimaryDark; hs.effectDistance = new Vector2(0, -14);
            UIFactory.Vertical(hero.rectTransform, 22, 54);
            var art = UIFactory.Icon(hero.transform, "molecule", 300, new Color(1, 1, 1, 0.25f));
            art.GetComponent<LayoutElement>().ignoreLayout = true;
            var art_rt = (RectTransform)art.transform;
            art_rt.anchorMin = art_rt.anchorMax = new Vector2(1, 1); art_rt.pivot = new Vector2(1, 1); art_rt.anchoredPosition = new Vector2(20, 10);
            UIFactory.Label(hero.transform, "TIẾP TỤC HỌC", UIFactory.FontTiny, Weight.Black, TextAlignmentOptions.Left, new Color(1, 1, 1, 0.85f));
            var ht = UIFactory.Label(hero.transform, unit != null ? $"Bài {unit.No}. {unit.Title}" : "Đã học xong Chương\u00a03", UIFactory.FontH2, Weight.Black, TextAlignmentOptions.Left, Color.white);
            ht.margin = new Vector4(0, 0, 260, 0);
            UIFactory.Label(hero.transform, unit != null ? book.Node(next).Title : "Ôn lại bất cứ lúc nào", UIFactory.FontSmall, Weight.Bold, TextAlignmentOptions.Left, new Color(1, 1, 1, 0.92f));
            var bar = UIFactory.ProgressBar(hero.transform, new Color(1, 1, 1, 0.3f), Color.white, 34);
            SetProgress(bar, (float)done / total);
            UIFactory.Label(hero.transform, $"{done}/{total} phần đã xong", UIFactory.FontSmall, Weight.Black, TextAlignmentOptions.Left, new Color(1, 1, 1, 0.92f));
            var hb = UIFactory.Button(hero.transform, next == null ? "XEM LỘ TRÌNH" : done == 0 ? "BẮT ĐẦU" : "HỌC TIẾP",
                () => { if (next == null) Show("path"); else OpenNode(next); }, ButtonStyle.White, UIFactory.FontButton, 150);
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
            Tile(grid, "path", UIFactory.PurpleSoft, UIFactory.Purple, "Lộ trình", $"{book.Units.Count} bài · Chương 3 SGK", () => Show("path"));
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

        static readonly Color LockedColor = UIFactory.Hex("#c9cedb"), LockedDark = UIFactory.Hex("#aab1c2");

        static Color Darker(Color c) => Color.Lerp(c, Color.black, 0.2f);

        void BuildPath()
        {
            var head = UIFactory.Empty(_page, "Head");
            UIFactory.Vertical(head, 0, 0);
            UIFactory.Label(head, "Lộ trình", UIFactory.FontTitle, Weight.Black);
            UIFactory.Label(head, "Chương 3 · Liên kết hoá học", UIFactory.FontSmall, Weight.Bold, TextAlignmentOptions.Left, UIFactory.Text2);
            foreach (var u in GameData.Lessons.Units)
            {
                // Đầu thẻ và danh sách phần nằm chung một cột để danh sách dính liền dưới thẻ.
                var group = UIFactory.Empty(_page, "Unit " + u.Id);
                UIFactory.Vertical(group, 28, 0);
                UnitHeader(group, u);
                if (u.Id == _openUnit) NodeList(group, u);
            }
        }

        /// <summary>Xổ bài được chạm và thu bài khác; chạm lại thì thu lại.</summary>
        void ToggleUnit(string unitId)
        {
            float before = UnitTop(unitId);
            _openUnit = _openUnit == unitId ? null : unitId;
            float scroll = _page.anchoredPosition.y;
            Render("path");
            LayoutRebuilder.ForceRebuildLayoutImmediate(_page);
            // Bài phía trên vừa thu lại làm danh sách ngắn đi: cuộn bù để thẻ vừa chạm đứng yên dưới ngón tay.
            float max = Mathf.Max(0, _page.rect.height - ((RectTransform)_page.parent).rect.height);
            _page.anchoredPosition = new Vector2(0, Mathf.Clamp(scroll + before - UnitTop(unitId), 0, max));
        }

        /// <summary>Vị trí mép trên của một bài so với đầu trang (càng xuống dưới càng âm).</summary>
        float UnitTop(string unitId)
        {
            var rt = (RectTransform)_page.Find("Unit " + unitId);
            return rt.localPosition.y + rt.rect.yMax;
        }

        void UnitHeader(Transform parent, LessonUnit u)
        {
            var progress = ProgressStore.Lessons;
            bool open = progress.UnitOpen(GameData.Lessons, u.Id), done = progress.UnitDone(u);
            int nodesDone = u.Nodes.Count(n => progress.NodesDone.Contains(n.Id));
            var color = open ? UIFactory.Hex(u.ColorHex) : LockedColor;
            var soft = new Color(1, 1, 1, 0.92f);

            var card = UIFactory.Box(parent, "Header", color, 56);
            card.raycastTarget = true;
            var depth = card.gameObject.AddComponent<Shadow>(); depth.effectColor = open ? Darker(color) : LockedDark; depth.effectDistance = new Vector2(0, -14);
            var btn = card.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            string id = u.Id;
            btn.onClick.AddListener(() => { if (open) ToggleUnit(id); else Toast("Hoàn thành bài trước để mở bài này."); });
            card.gameObject.AddComponent<PressEffect>().Depth = depth;
            var row = UIFactory.Horizontal(card.rectTransform, 24, 46, false);
            row.childForceExpandHeight = false;

            var col = UIFactory.Empty(card.transform, "Col");
            UIFactory.Vertical(col, 8, 0);
            UIFactory.Width(col, 0, 1);
            UIFactory.Label(col, $"BÀI {u.No} · SGK {u.Pages}", UIFactory.FontTiny, Weight.Black, TextAlignmentOptions.Left, soft);
            UIFactory.Label(col, u.Title, UIFactory.FontH3, Weight.Black, TextAlignmentOptions.Left, Color.white);
            if (open && done)
            {
                progress.LessonStars.TryGetValue(u.Id, out int stars);
                var line = UIFactory.Empty(col, "Stars");
                var h = UIFactory.Horizontal(line, 10, 0, false);
                h.childAlignment = TextAnchor.MiddleLeft; h.childForceExpandHeight = false;
                UIFactory.Label(line, "Hoàn thành", UIFactory.FontSmall, Weight.Black, TextAlignmentOptions.Left, soft).textWrappingMode = TextWrappingModes.NoWrap;
                for (int i = 0; i < 3; i++) UIFactory.Icon(line, "star", 48, i < stars ? UIFactory.Yellow : new Color(1, 1, 1, 0.35f));
            }
            else
                UIFactory.Label(col, open ? $"{nodesDone}/{u.Nodes.Count} phần" : "Hoàn thành bài trước để mở", UIFactory.FontSmall, Weight.Black, TextAlignmentOptions.Left, soft);
            if (open)
            {
                var bar = UIFactory.ProgressBar(col, new Color(1, 1, 1, 0.3f), Color.white, 20);
                SetProgress(bar, (float)nodesDone / u.Nodes.Count);
            }

            if (open) Chevron(card.transform, u.Id == _openUnit);
            else UIFactory.Icon(card.transform, "lock", 64, Color.white);
        }

        /// <summary>Kéo giãn phần đã đạt theo chiều ngang; dùng ảnh Sliced để hai đầu vẫn bo tròn, không bị méo như kiểu Filled.</summary>
        static void SetProgress(Image bar, float value)
        {
            bar.type = Image.Type.Sliced;
            bar.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(value), 1);
            bar.enabled = value > 0;
        }

        /// <summary>Mũi tên xổ xuống, ghép từ hai vạch vì bộ icon chưa có hình này.</summary>
        static void Chevron(Transform parent, bool up)
        {
            var box = UIFactory.Empty(parent, "Chevron");
            UIFactory.Width(box, 64); UIFactory.Size(box, 64, 64);
            foreach (int side in new[] { -1, 1 })
            {
                var bar = UIFactory.Box(box, "Bar", Color.white, 5).rectTransform;
                bar.sizeDelta = new Vector2(38, 11);
                bar.anchoredPosition = new Vector2(side * 12, 0);
                bar.localRotation = Quaternion.Euler(0, 0, side * (up ? -45 : 45));
            }
        }

        void NodeList(Transform parent, LessonUnit u)
        {
            var card = UIFactory.CardBox(parent, "Nodes", 40, 36);
            var goals = UIFactory.Box(card, "Goals", UIFactory.PurpleSoft, 32);
            goals.raycastTarget = true;
            var gb = goals.gameObject.AddComponent<Button>();
            gb.transition = Selectable.Transition.None;
            gb.onClick.AddListener(() => Toast("Mục tiêu bài học\n• " + string.Join("\n• ", u.Goals)));
            var gh = UIFactory.Horizontal(goals.rectTransform, 18, 26, false);
            gh.childAlignment = TextAnchor.MiddleLeft; gh.childForceExpandHeight = false;
            UIFactory.Icon(goals.transform, "book", 44, UIFactory.Purple);
            UIFactory.Label(goals.transform, "Mục tiêu bài học", UIFactory.FontSmall, Weight.Black, TextAlignmentOptions.Left, UIFactory.PurpleDark);
            foreach (var n in u.Nodes) NodeRow(card, u, n);
        }

        void NodeRow(Transform parent, LessonUnit u, LessonNode n)
        {
            var progress = ProgressStore.Lessons;
            bool done = progress.NodesDone.Contains(n.Id), open = done || progress.NodeOpen(GameData.Lessons, n.Id), current = open && !done;
            var unitColor = UIFactory.Hex(u.ColorHex);

            var hit = UIFactory.Box(parent, "Node " + n.Id, new Color(0, 0, 0, 0), 40);
            hit.raycastTarget = true;
            var btn = hit.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            string id = n.Id;
            btn.onClick.AddListener(() => { if (open) OpenNode(id); else Toast("Hoàn thành phần trước để mở phần này."); });
            hit.gameObject.AddComponent<PressEffect>();
            var row = UIFactory.Horizontal(hit.rectTransform, 34, 0, false);
            row.childAlignment = TextAnchor.MiddleLeft; row.childForceExpandHeight = false;

            string icon = done ? "check" : !open ? "lock" : n.Kind == NodeKind.Intro ? "target" : n.Kind == NodeKind.Summary ? "star" : "book";
            var dot = UIFactory.Box(hit.transform, "Dot", done ? UIFactory.Yellow : current ? unitColor : LockedColor, 70);
            UIFactory.Width(dot, 140); UIFactory.Size(dot, 140, 140);
            var depth = dot.gameObject.AddComponent<Shadow>();
            depth.effectColor = done ? UIFactory.YellowDark : current ? Darker(unitColor) : LockedDark;
            depth.effectDistance = new Vector2(0, -12);
            UIFactory.Anchor((RectTransform)UIFactory.Icon(dot.transform, icon, 70, Color.white).transform, 0.26f, 0.26f, 0.74f, 0.74f);

            var col = UIFactory.Empty(hit.transform, "Col");
            UIFactory.Vertical(col, 4, 0);
            UIFactory.Width(col, 0, 1);
            UIFactory.Label(col, n.Title, UIFactory.FontBody, Weight.Black, TextAlignmentOptions.Left, open ? UIFactory.Text : UIFactory.Text3);
            UIFactory.Label(col, NodeNote(n), UIFactory.FontTiny, Weight.Bold, TextAlignmentOptions.Left, open ? UIFactory.Text2 : UIFactory.Text3);
            if (current) UIFactory.Label(col, "Bắt đầu", UIFactory.FontSmall, Weight.Black, TextAlignmentOptions.Left, Darker(unitColor));
        }

        static string NodeNote(LessonNode n)
        {
            if (n.Kind == NodeKind.Intro) return "Mục tiêu và câu hỏi mở đầu · " + n.Page;
            if (n.Kind == NodeKind.Summary) return "Tổng kết bài";
            int activities = n.Items.Count(i => i.UsesAr || i.Kind == ItemKind.Conductivity);
            string questions = $"{n.Items.Count(i => i.IsGraded)} câu hỏi · {n.Page}";
            return activities > 0 ? $"{activities} hoạt động · {questions}" : questions;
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
                ("Lộ trình", "Học 3 bài theo thứ tự, mỗi bài chia thành nhiều phần. Xong phần trước thì mở phần sau."),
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
