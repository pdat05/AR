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
    /// Scene Menu kiểu app học tập: Trang chủ (lời chào, ô "tiếp tục", ô chế độ), Lộ trình 3 bài xổ xuống,
    /// Ôn tập, Cài đặt, thanh điều hướng dưới đáy.
    /// </summary>
    public sealed class MenuController : MonoBehaviour
    {
        public const float NavHeight = 220;
        const int Side = 54;

        Canvas _canvas;
        RectTransform _safe, _page;
        RectTransform _bar;
        /// <summary>Lời nhắc hiện một lần khi vào lại Menu từ màn khác, ví dụ sau lượt ôn.</summary>
        public static string Notice;
        /// <summary>Mã bài đang xổ danh sách phần ở Lộ trình, null khi mọi bài thu gọn.</summary>
        string _openUnit;
        GameObject _toast;
        readonly Dictionary<string, (Image bg, Image icon, TextMeshProUGUI label)> _nav = new Dictionary<string, (Image, Image, TextMeshProUGUI)>();

        void Start()
        {
            var cam = Camera.main;
            if (cam != null) { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = UIFactory.Bg; }
            _canvas = UIFactory.CreateCanvas("MenuCanvas");
            var bg = UIFactory.Box(_canvas.transform, "Background", UIFactory.Bg, 4);
            bg.type = Image.Type.Simple; bg.sprite = null;
            UIFactory.Anchor(bg.rectTransform, 0, 0, 1, 1);
            _safe = UIFactory.Empty(_canvas.transform, "SafeRoot");
            UIFactory.Anchor(_safe, 0, 0, 1, 1);
            BuildNav();
            Show(AppSession.MenuPage);
            if (Notice != null) Toast(Notice);
            Notice = null;
        }

        // ---------------- Thanh điều hướng ----------------

        void BuildNav()
        {
            var nav = UIFactory.Box(_safe, "Nav", UIFactory.Surface, 4);
            nav.type = Image.Type.Simple; nav.sprite = null;
            var rt = _bar = nav.rectTransform;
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
            foreach (var (id, icon, label) in new[] { ("home", "home", "Trang chủ"), ("path", "path", "Lộ trình"), ("review", "redo", "Ôn tập"), ("settings", "gear", "Cài đặt") })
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

        /// <param name="id">home, path, review hoặc settings; trang lạ hoặc null thì về trang chủ.</param>
        public void Show(string id)
        {
            if (id == null || !_nav.ContainsKey(id)) id = "home";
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
                case "review": BuildReview(); break;
                case "settings": BuildSettings(); break;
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

        void Toast(string message)
        {
            if (_toast != null) Destroy(_toast);
            _toast = UIFactory.Toast(_safe, message, Side);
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

            // Ô lớn: người học mới thì làm hướng dẫn trước, còn lại là "Tiếp tục học".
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
            bool tutorial = next != null && ProgressStore.OfferTutorial;
            UIFactory.Label(hero.transform, tutorial ? "BẮT ĐẦU TỪ ĐÂY" : "TIẾP TỤC HỌC", UIFactory.FontTiny, Weight.Black, TextAlignmentOptions.Left, new Color(1, 1, 1, 0.85f));
            var ht = UIFactory.Label(hero.transform, tutorial ? "Làm quen với thẻ\u00a0AR" : unit != null ? $"Bài {unit.No}. {unit.Title}" : "Đã học xong Chương\u00a03", UIFactory.FontH2, Weight.Black, TextAlignmentOptions.Left, Color.white);
            ht.margin = new Vector4(0, 0, 260, 0);
            UIFactory.Label(hero.transform, tutorial ? "8 bước ngắn với thẻ Na, Cl và Mg" : unit != null ? book.Node(next).Title : "Ôn lại bất cứ lúc nào", UIFactory.FontSmall, Weight.Bold, TextAlignmentOptions.Left, new Color(1, 1, 1, 0.92f));
            if (!tutorial) // hướng dẫn không tính vào số phần của SGK
            {
                var bar = UIFactory.ProgressBar(hero.transform, new Color(1, 1, 1, 0.3f), Color.white, 34);
                SetProgress(bar, (float)done / total);
                UIFactory.Label(hero.transform, $"{done}/{total} phần đã xong", UIFactory.FontSmall, Weight.Black, TextAlignmentOptions.Left, new Color(1, 1, 1, 0.92f));
            }
            var hb = UIFactory.Button(hero.transform, tutorial ? "LÀM THỬ" : next == null ? "XEM LỘ TRÌNH" : done == 0 ? "BẮT ĐẦU" : "HỌC TIẾP",
                () => { if (tutorial) Go(AppSession.Mode.Tutorial, null); else if (next == null) Show("path"); else OpenNode(next); },
                ButtonStyle.White, UIFactory.FontButton, 150);
            hb.name = "HeroButton";
            hb.transform.Find("Label").GetComponent<TextMeshProUGUI>().color = UIFactory.Primary;
            if (tutorial)
            {
                SkipButton(hero.transform, $"Bỏ qua, vào Bài {unit.No}", () => { ProgressStore.TutorialSettled = true; OpenNode(next); });
            }

            // Lưới chế độ học.
            UIFactory.Label(_page, "Chế độ học", UIFactory.FontH2, Weight.Black);
            var grid = UIFactory.Empty(_page, "Modes");
            var g = grid.gameObject.AddComponent<GridLayoutGroup>();
            float tile = UIFactory.FontScale > 1f ? 470 : 440; // đủ cho tên và hai dòng mô tả
            g.cellSize = new Vector2((1080 - 2 * Side - 36) / 2f, tile);
            g.spacing = new Vector2(36, 36);
            g.constraint = GridLayoutGroup.Constraint.FixedColumnCount; g.constraintCount = 2;
            UIFactory.Size(grid, 2 * tile + 36, 2 * tile + 36);
            Tile(grid, "atom", UIFactory.PrimarySoft, UIFactory.Primary, "Khám phá", "Quét một thẻ để xem lớp electron", () => Go(AppSession.Mode.Explore, null));
            Tile(grid, "molecule", UIFactory.GreenSoft, UIFactory.GreenDark, "Ghép thẻ", "Đặt thẻ cạnh nhau để tạo chất", () => Go(AppSession.Mode.Assemble, null));
            int toReview = ReviewItems().Count;
            Tile(grid, "redo", UIFactory.OrangeSoft, UIFactory.Orange, "Ôn tập",
                toReview > 0 ? $"{toReview} câu cần ôn" : "Chưa có câu nào cần ôn", () => Show("review"));
            Tile(grid, "path", UIFactory.PurpleSoft, UIFactory.Purple, "Lộ trình", $"{book.Units.Count} bài · Chương 3 SGK", () => Show("path"));
        }

        /// <summary>Nút phụ trong ô xanh: nền xanh nhạt có viền và mũi tên, nhìn ra là nút mà không lấn nút trắng ở trên.</summary>
        static void SkipButton(Transform parent, string text, Action onClick)
        {
            UIFactory.Size(UIFactory.Empty(parent, "Gap"), 6, 6); // đáy đậm của nút trắng ăn mất một phần khoảng cách
            var btn = UIFactory.Button(parent, "", onClick, ButtonStyle.Ghost, UIFactory.FontSmall, 116);
            btn.name = "SkipTutorial";
            btn.transform.Find("Label").gameObject.SetActive(false);
            btn.GetComponent<Image>().color = Color.Lerp(UIFactory.Primary, Color.white, 0.75f); // viền
            var face = UIFactory.Box(btn.transform, "Face", Color.Lerp(UIFactory.Primary, Color.white, 0.15f), 40);
            UIFactory.Anchor(face.rectTransform, 0, 0, 1, 1, 5);
            var h = UIFactory.Horizontal(face.rectTransform, 4, 0, false);
            h.childAlignment = TextAnchor.MiddleCenter;
            h.childForceExpandHeight = false;
            UIFactory.Label(face.transform, text, UIFactory.FontSmall, Weight.Black, TextAlignmentOptions.Center, Color.white);
            Chevron(face.transform, 90, Color.white);
            face.transform.Find("Chevron/Arrow").localScale = Vector3.one * 0.7f; // cho vừa cỡ chữ nhỏ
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
            UIFactory.Size(iconRow, 140, 140, 0);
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

            if (open) Chevron(card.transform, u.Id == _openUnit ? 180 : 0, Color.white);
            else UIFactory.Icon(card.transform, "lock", 64, Color.white);
        }

        /// <summary>Kéo giãn phần đã đạt theo chiều ngang; dùng ảnh Sliced để hai đầu vẫn bo tròn, không bị méo như kiểu Filled.</summary>
        static void SetProgress(Image bar, float value)
        {
            bar.type = Image.Type.Sliced;
            bar.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(value), 1);
            bar.enabled = value > 0;
        }

        /// <summary>Mũi tên ghép từ hai vạch vì bộ icon chưa có hình này. Góc 0 chỉ xuống, 90 sang phải, 180 lên.</summary>
        static void Chevron(Transform parent, float angle, Color color)
        {
            var box = UIFactory.Empty(parent, "Chevron");
            UIFactory.Width(box, 64); UIFactory.Size(box, 64, 64);
            var arrow = UIFactory.Empty(box, "Arrow"); // xoay cái bên trong, ô ngoài do bố cục giữ
            arrow.localRotation = Quaternion.Euler(0, 0, angle);
            foreach (int side in new[] { -1, 1 })
            {
                var bar = UIFactory.Box(arrow, "Bar", color, 5).rectTransform;
                bar.sizeDelta = new Vector2(38, 11);
                bar.anchoredPosition = new Vector2(side * 12, 0);
                bar.localRotation = Quaternion.Euler(0, 0, side * 45);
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

        // ---------------- Ôn tập ----------------

        /// <summary>Câu cần ôn theo thứ tự trong sách; câu không còn trong nội dung bài thì không tính.</summary>
        static List<LessonItem> ReviewItems() =>
            GameData.Lessons.Items.Where(i => i.Id != null && ProgressStore.Lessons.Review.ContainsKey(i.Id)).ToList();

        void BuildReview()
        {
            var items = ReviewItems();
            UIFactory.Label(_page, "Ôn tập", UIFactory.FontTitle, Weight.Black);
            if (items.Count == 0)
            {
                var empty = UIFactory.CardBox(_page, "Empty", 50, 24);
                var row = UIFactory.Empty(empty, "Badge");
                UIFactory.Horizontal(row, 0, 0, false).childForceExpandHeight = false;
                UIFactory.IconTile(row, "check", UIFactory.GreenSoft, UIFactory.GreenDark, 180);
                UIFactory.Label(empty, "Chưa có câu nào cần ôn", UIFactory.FontH3, Weight.Black, TextAlignmentOptions.Center);
                UIFactory.Label(empty, "Câu trả lời sai lần đầu và câu ghép thẻ có lỗi sẽ xuất hiện ở đây.", UIFactory.FontSmall, Weight.Bold,
                    TextAlignmentOptions.Center, UIFactory.Text2);
                UIFactory.Button(empty, "VÀO LỘ TRÌNH", () => Show("path"));
                return;
            }
            UIFactory.Label(_page, $"{items.Count} câu cần ôn. Làm đúng thì câu rời khỏi danh sách.", UIFactory.FontSmall, Weight.Bold,
                TextAlignmentOptions.TopLeft, UIFactory.Text2);
            foreach (var group in items.GroupBy(i => GameData.Lessons.UnitOf(i.Id)))
            {
                UIFactory.Label(_page, $"Bài {group.Key.No}. {group.Key.Title}", UIFactory.FontSmall, Weight.Black, TextAlignmentOptions.TopLeft, UIFactory.PurpleDark);
                foreach (var item in group) ReviewRow(item);
            }
            UIFactory.Button(_page, $"BẮT ĐẦU ÔN ({items.Count})", () => OpenNode(AppSession.ReviewLesson)).name = "StartReview";
        }

        void ReviewRow(LessonItem item)
        {
            var row = UIFactory.Empty(UIFactory.CardBox(_page, "Review " + item.Id, 34, 0), "Row");
            var h = UIFactory.Horizontal(row, 28, 0, false);
            h.childAlignment = TextAnchor.MiddleLeft; h.childForceExpandHeight = false;
            bool build = item.Kind == ItemKind.Build;
            UIFactory.IconTile(row, build ? "molecule" : "book", build ? UIFactory.PurpleSoft : UIFactory.PrimarySoft, build ? UIFactory.Purple : UIFactory.Primary, 100);
            var col = UIFactory.Empty(row, "Col");
            UIFactory.Vertical(col, 8, 0);
            UIFactory.Width(col, 0, 1);
            UIFactory.Label(col, item.Text, UIFactory.FontSmall, Weight.Black);
            UIFactory.Label(col, $"SGK · {item.SgkLabel} · sai {ProgressStore.Lessons.Review[item.Id]} lần", UIFactory.FontTiny, Weight.Bold,
                TextAlignmentOptions.TopLeft, UIFactory.Text2);
        }

        // ---------------- Cài đặt ----------------

        void BuildSettings()
        {
            UIFactory.Label(_page, "Cài đặt", UIFactory.FontTitle, Weight.Black);

            var view = SettingGroup("Hiển thị");
            Choice(view, "Cỡ chữ", UIFactory.FontScale, new[] { ("Vừa", 1f), ("Lớn", 1.15f) }, v =>
            {
                UIFactory.FontScale = v;
                Destroy(_bar.gameObject); // chữ trên thanh dưới cũng đổi cỡ
                BuildNav();
                Show("settings");
            });

            Link(SettingGroup("Hỗ trợ"), "book", UIFactory.Primary, UIFactory.PrimarySoft, "Hướng dẫn sử dụng", "Làm thử từng bước với thẻ trên bàn",
                () => Go(AppSession.Mode.Tutorial, null));
            Link(SettingGroup("Dữ liệu"), "redo", UIFactory.RedDark, UIFactory.RedSoft, "Xoá tiến độ học tập", "Xoá sao, phần đã học và danh sách Ôn tập", ConfirmReset);
        }

        RectTransform SettingGroup(string title)
        {
            UIFactory.Label(_page, title, UIFactory.FontSmall, Weight.Black, TextAlignmentOptions.TopLeft, UIFactory.Text2);
            return UIFactory.CardBox(_page, "Group " + title, 0, 0);
        }

        static void Separator(Transform parent)
        {
            var sep = UIFactory.Box(parent, "Sep", UIFactory.Line, 4);
            sep.type = Image.Type.Simple; sep.sprite = null;
            UIFactory.Size(sep, 4, 4);
        }

        /// <summary>Một dòng cài đặt có các ô chọn; ô đang chọn nền trắng, chữ xanh.</summary>
        static void Choice(Transform parent, string title, float current, (string Text, float Value)[] options, Action<float> onPick)
        {
            var row = UIFactory.Empty(parent, "Setting " + title);
            var h = UIFactory.Horizontal(row, 24, 0, false);
            UIFactory.Pad(h, 40, 34, 30, 30);
            h.childAlignment = TextAnchor.MiddleLeft; h.childForceExpandHeight = false;
            UIFactory.Width(UIFactory.Label(row, title, UIFactory.FontBody, Weight.Black, TextAlignmentOptions.Left), 0, 1);
            var track = UIFactory.Box(row, "Options", UIFactory.Line, 32);
            UIFactory.Horizontal(track.rectTransform, 6, 6, false);
            foreach (var (text, value) in options)
            {
                bool on = Mathf.Approximately(current, value);
                var box = UIFactory.Box(track.transform, "Option " + text, on ? UIFactory.Surface : new Color(1, 1, 1, 0), 28);
                box.raycastTarget = true;
                UIFactory.Width(box, 158);
                UIFactory.Size(box, 96, 96).minWidth = 158;
                var label = UIFactory.Label(box.transform, text, UIFactory.FontSmall, Weight.Black, TextAlignmentOptions.Center, on ? UIFactory.Primary : UIFactory.Text2);
                UIFactory.Anchor(label.rectTransform, 0, 0, 1, 1);
                var b = box.gameObject.AddComponent<Button>();
                b.transition = Selectable.Transition.None;
                float v = value;
                b.onClick.AddListener(() => { if (!on) onPick(v); });
            }
        }

        /// <summary>Một dòng cài đặt bấm vào để mở.</summary>
        static void Link(Transform parent, string icon, Color color, Color soft, string title, string note, Action onClick)
        {
            var hit = UIFactory.Box(parent, "Setting " + title, new Color(0, 0, 0, 0), 48);
            hit.raycastTarget = true;
            var b = hit.gameObject.AddComponent<Button>();
            b.transition = Selectable.Transition.None;
            b.onClick.AddListener(() => onClick());
            hit.gameObject.AddComponent<PressEffect>();
            var h = UIFactory.Horizontal(hit.rectTransform, 28, 0, false);
            UIFactory.Pad(h, 34, 34, 30, 30);
            h.childAlignment = TextAnchor.MiddleLeft; h.childForceExpandHeight = false;
            UIFactory.IconTile(hit.transform, icon, soft, color, 100);
            var col = UIFactory.Empty(hit.transform, "Col");
            UIFactory.Vertical(col, 4, 0);
            UIFactory.Width(col, 0, 1);
            UIFactory.Label(col, title, UIFactory.FontBody, Weight.Black);
            UIFactory.Label(col, note, UIFactory.FontTiny, Weight.Bold, TextAlignmentOptions.TopLeft, UIFactory.Text2);
            Chevron(hit.transform, 90, UIFactory.Text3);
        }

        /// <summary>Hỏi lại trước khi xoá. Chỉ xoá tiến độ và kết quả cũ, giữ cỡ chữ.</summary>
        void ConfirmReset()
        {
            UIFactory.Dialog(_canvas.transform, "Xoá tiến độ học tập?",
                body => Paragraph(body, "Sao, các phần đã học và danh sách Ôn tập sẽ bị xoá, không lấy lại được. Trang chủ sẽ mời làm lại hướng dẫn. Cỡ chữ vẫn giữ nguyên."),
                ("XOÁ", ButtonStyle.Red, () =>
                {
                    ResultLogger.Clear();
                    ProgressStore.ResetAll();
                    Show("settings");
                    Toast("Đã xoá tiến độ học tập.");
                }),
                ("HUỶ", ButtonStyle.White, null));
        }

        static void Paragraph(Transform parent, string text) =>
            UIFactory.Label(parent, text, UIFactory.FontSmall, Weight.Bold, TextAlignmentOptions.TopLeft, UIFactory.Text2);
    }
}
