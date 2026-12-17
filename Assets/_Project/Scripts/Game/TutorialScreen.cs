using System;
using System.Collections.Generic;
using MoleculeAR.AR;
using MoleculeAR.Core;
using MoleculeAR.View;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MoleculeAR.Game
{
    /// <summary>
    /// Hướng dẫn làm theo trên bàn thật (TUT trong demo/che-do-hoc.html): khung mờ chỉ chỗ đặt thẻ, mũi tên và bàn tay chỉ thao tác,
    /// làm đúng mới sang bước sau. Là chỗ duy nhất của giao diện đọc thẳng <see cref="CardRegistry"/>, vì cần biết vị trí từng thẻ.
    /// </summary>
    public sealed class TutorialScreen : MonoBehaviour
    {
        const string InvitedKey = "tutorial.invited";
        const float Margin = 36;
        /// <summary>Khoảng cách máy – bàn dùng để tính cỡ khung mờ thứ nhất, mét.</summary>
        const float ViewDistance = 0.35f;
        /// <summary>Khung thứ hai cách tâm thẻ Na, mét: dưới ngưỡng ghép 8,5 cm.</summary>
        const float PairDistance = 0.07f;
        /// <summary>Mất dấu lâu hơn mức này mới coi là đã cất thẻ; tay che thoáng qua thì không tính.</summary>
        const float PutAwaySeconds = 1.5f;

        enum Goal { PlaceNa, OpenDetails, RightPair, Confirm, Separate, PutAway, WrongPair, RemoveMg }

        sealed class Step
        {
            public Goal Goal;
            public string Title, Message;
            public JudgeState State = JudgeState.None;
        }

        /// <summary>Làm đúng trước (ghép NaCl), rồi mới thử sai (Na với Mg) để thấy khung đỏ.</summary>
        static readonly Step[] Steps =
        {
            new Step { Goal = Goal.PlaceNa, Title = "Đặt thẻ Na vào khung mờ", Message = "Để thẻ trên bàn rồi đưa máy sao cho thẻ nằm gọn trong khung giữa màn hình." },
            new Step { Goal = Goal.OpenDetails, Title = "App đã nhận thẻ", Message = "Mặt thẻ ảo phủ lên thẻ, mô hình nổi phía trên. Bấm “Chi tiết” để xem thông tin." },
            new Step { Goal = Goal.RightPair, Title = "Đặt thẻ Cl sát thẻ Na", Message = "Đặt thẻ Cl vào khung mờ. Hai thẻ đủ gần nhau thì app sẽ ghép." },
            new Step { Goal = Goal.Confirm, Title = "Khung xanh lá là đúng", Message = "Na và Cl ghép thành NaCl. Nếu thấy khung vàng thì còn thiếu thẻ.", State = JudgeState.Ok },
            new Step { Goal = Goal.Separate, Title = "Tách hai thẻ", Message = "Kéo thẻ Cl ra xa thẻ Na để tách chất vừa ghép." },
            new Step { Goal = Goal.PutAway, Title = "Cất thẻ Cl", Message = "Nhấc thẻ Cl ra khỏi khung hình, giữ thẻ Na trên bàn. App thôi không hiện thẻ Cl nữa." },
            new Step { Goal = Goal.WrongPair, Title = "Thử ghép sai", Message = "Đặt thẻ Mg vào khung mờ cạnh thẻ Na để xem app báo sai thế nào." },
            new Step { Goal = Goal.RemoveMg, Title = "Khung đỏ là sai", Message = "Na và Mg không tạo được chất trong bài. Nhấc thẻ Mg ra khỏi khung hình để cất.", State = JudgeState.Wrong },
        };

        GameModeManager _gm;
        Canvas _canvas;
        RectTransform _root, _top, _bottom;
        TutorialOverlay _overlay;
        TextMeshProUGUI _place, _number, _title, _message;
        Image _badge, _badgeIcon;
        Outline _ring;
        readonly List<Image> _bars = new List<Image>();
        Button _understood;
        InfoPanel _info;
        GameObject _dialog;
        /// <summary>Bước đang làm, tính từ 0; -1 khi đang ở khung chuẩn bị hoặc đã xong.</summary>
        int _step = -1;
        bool _detailsOpened;

        /// <summary>Đã mời làm hướng dẫn lần nào trên máy này chưa (Menu chỉ tự mời một lần).</summary>
        public static bool Invited
        {
            get => PlayerPrefs.GetInt(InvitedKey, 0) == 1;
            set { PlayerPrefs.SetInt(InvitedKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        // ---------------- Dựng màn hình ----------------

        public void Init(GameModeManager gm)
        {
            _gm = gm;
            _gm.SideButtons.gameObject.SetActive(false); // hướng dẫn không dùng tự xoay, đặt lại góc nhìn
            _canvas = gm.HudRoot.GetComponentInParent<Canvas>();
            _root = UIFactory.Empty(gm.HudRoot, "Tutorial");
            UIFactory.Anchor(_root, 0, 0, 1, 1);
            BuildTop();
            BuildBottom();
            _overlay = TutorialOverlay.Create(_root);
            Prepare();
        }

        void BuildTop()
        {
            _top = UIFactory.Empty(_root, "TutTop");
            UIFactory.Anchor(_top, 0, 1, 1, 1);
            _top.pivot = new Vector2(0.5f, 1);
            _top.offsetMin = new Vector2(Margin, 0);
            _top.offsetMax = new Vector2(-Margin, -24);
            UIFactory.Vertical(_top, 20);
            _top.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var bar = UIFactory.Empty(_top, "Bar");
            UIFactory.Horizontal(bar, 20, 0, false).childForceExpandHeight = false;
            UIFactory.RoundButton(bar, "close", Close, 110).name = "TutClose";
            var pill = UIFactory.Box(bar, "Place", new Color(1, 1, 1, 0.97f), 48);
            UIFactory.Pad(UIFactory.Vertical(pill.rectTransform, 0), 40, 40, 22, 22);
            UIFactory.Width(pill, 0, 1);
            _place = UIFactory.Label(pill.transform, "Hướng dẫn", UIFactory.FontSmall, Weight.Black, TextAlignmentOptions.Center);

            var card = UIFactory.Box(_top, "Instruction", UIFactory.Surface, 48);
            card.raycastTarget = true;
            _ring = card.gameObject.AddComponent<Outline>();
            _ring.effectDistance = new Vector2(8, -8);
            var h = UIFactory.Horizontal(card.rectTransform, 28, 0, false);
            UIFactory.Pad(h, 34, 34, 28, 28);
            h.childAlignment = TextAnchor.UpperLeft;
            h.childForceExpandHeight = false;
            _badge = UIFactory.Box(card.transform, "Badge", UIFactory.Primary, 48);
            UIFactory.Width(_badge, 96);
            UIFactory.Size(_badge, 96, 96);
            _number = UIFactory.Label(_badge.transform, "", UIFactory.FontBody, Weight.Black, TextAlignmentOptions.Center, Color.white);
            UIFactory.Anchor(_number.rectTransform, 0, 0, 1, 1);
            _badgeIcon = UIFactory.Icon(_badge.transform, "check", 56, Color.white);
            UIFactory.Anchor((RectTransform)_badgeIcon.transform, 0.22f, 0.22f, 0.78f, 0.78f);

            var col = UIFactory.Empty(card.transform, "Col");
            UIFactory.Vertical(col, 8);
            UIFactory.Width(col, 0, 1);
            _title = UIFactory.Label(col, "", UIFactory.FontBody, Weight.Black);
            _message = UIFactory.Label(col, "", UIFactory.FontSmall, Weight.Bold, TextAlignmentOptions.TopLeft, UIFactory.Text2);
            var dots = UIFactory.Empty(col, "Progress");
            UIFactory.Horizontal(dots, 8, 0);
            UIFactory.Size(dots, 14, 14, 0);
            for (int i = 0; i < Steps.Length; i++) _bars.Add(UIFactory.Box(dots, "Bar", UIFactory.Line, 7));
            _understood = UIFactory.Button(col, "Đã hiểu", () => Go(_step + 1), ButtonStyle.Green, UIFactory.FontSmall, 110);
            _understood.name = "Understood";
        }

        void BuildBottom()
        {
            _bottom = UIFactory.Empty(_root, "TutBottom");
            UIFactory.Anchor(_bottom, 0, 0, 1, 0);
            _bottom.pivot = new Vector2(0.5f, 0);
            _bottom.offsetMin = new Vector2(Margin, 50);
            _bottom.offsetMax = new Vector2(-Margin, 50);
            UIFactory.Vertical(_bottom, 0);
            _bottom.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            _info = InfoPanel.Create(_bottom, true);
            _info.Resized += OnDetails;
        }

        static void Close() => SceneManager.LoadScene("Menu");

        // ---------------- Khung chuẩn bị và khung kết thúc ----------------

        void Prepare()
        {
            _step = -1;
            _top.gameObject.SetActive(false);
            _info.Hide();
            _overlay.Clear();
            Dialog("Trước khi bắt đầu", body =>
            {
                Tip(body, "book", "In bộ thẻ đúng tỉ lệ 100%, không chọn “vừa trang”.");
                Tip(body, "target", "Giữ máy cách mặt bàn khoảng 30–40 cm, đủ sáng.");
                Tip(body, "atom", "Không để tay che hình vuông đen trắng trên thẻ.");
            }, ("BẮT ĐẦU", ButtonStyle.Green, () => Go(0)), ("ĐỂ SAU", ButtonStyle.White, Close));
        }

        void Finish()
        {
            _step = -1;
            _top.gameObject.SetActive(false);
            _overlay.Clear();
            Dialog("Em đã biết cách dùng thẻ", body =>
                UIFactory.Label(body, "Trong bài học, mỗi hoạt động sẽ ghi rõ cần đặt thẻ nào.", UIFactory.FontSmall, Weight.Bold, TextAlignmentOptions.TopLeft, UIFactory.Text2),
                ("VÀO LỘ TRÌNH", ButtonStyle.Green, () => { AppSession.MenuPage = "path"; Close(); }),
                ("LÀM LẠI HƯỚNG DẪN", ButtonStyle.White, Prepare));
        }

        void Dialog(string title, Action<RectTransform> body, params (string Text, ButtonStyle Style, Action OnClick)[] buttons)
        {
            if (_dialog != null) Destroy(_dialog);
            _dialog = UIFactory.Dialog(_canvas.transform, title, body, buttons);
        }

        static void Tip(Transform parent, string icon, string text)
        {
            var row = UIFactory.Empty(parent, "Tip");
            var h = UIFactory.Horizontal(row, 26, 0, false);
            h.childAlignment = TextAnchor.MiddleLeft;
            h.childForceExpandHeight = false;
            UIFactory.IconTile(row, icon, UIFactory.PrimarySoft, UIFactory.Primary, 96);
            UIFactory.Width(UIFactory.Label(row, text, UIFactory.FontSmall, Weight.Bold, TextAlignmentOptions.Left, UIFactory.Text2), 0, 1);
        }

        // ---------------- Chuyển bước ----------------

        void Go(int step)
        {
            _info.Hide();
            if (step >= Steps.Length) { Finish(); return; }
            _step = step;
            _detailsOpened = false;
            var s = Steps[step];
            _top.gameObject.SetActive(true);
            _place.text = $"Hướng dẫn · {step + 1}/{Steps.Length}";
            _title.text = s.Title;
            bool mark = s.State != JudgeState.None;
            _badge.color = _ring.effectColor = s.State == JudgeState.Ok ? UIFactory.Green : s.State == JudgeState.Wrong ? UIFactory.Red : UIFactory.Primary;
            _number.gameObject.SetActive(!mark);
            _number.text = (step + 1).ToString();
            _badgeIcon.gameObject.SetActive(mark);
            if (mark) _badgeIcon.sprite = UIFactory.IconSprite(s.State == JudgeState.Ok ? "check" : "close");
            for (int i = 0; i < _bars.Count; i++) _bars[i].color = i <= step ? UIFactory.Primary : UIFactory.Line;
            _understood.gameObject.SetActive(s.Goal == Goal.Confirm);
            if (s.Goal == Goal.OpenDetails) ShowSodium();
            Say(s.Message);
        }

        void Say(string message)
        {
            if (_message.text != message) _message.text = message;
        }

        void ShowSodium()
        {
            var na = Elements.Info(Element.Na);
            _info.Focus(ShowKind.None);
            _info.ShowText($"{na.Symbol}  {na.NameVi}",
                $"<b>Lớp electron:</b> {string.Join(", ", na.Shells)}\n<b>Electron hoá trị:</b> {na.ValenceElectrons}\n<b>Độ âm điện:</b> {DeltaChiBar.Number(na.Electronegativity)}");
        }

        void OnDetails()
        {
            if (_step < 0 || Steps[_step].Goal != Goal.OpenDetails) return;
            if (_info.IsOpen) { _detailsOpened = true; Say("Đây là thông tin của nguyên tử trên thẻ. Bấm “Thu gọn” để đóng."); }
            else if (_detailsOpened) Go(_step + 1);
        }

        // ---------------- Mỗi khung hình: xem thẻ, chỉ đường ----------------

        void Update()
        {
            if (_step < 0) return;
            _overlay.Clear();
            var cam = Camera.main;
            if (cam == null) return;
            var na = Newest(Element.Na);
            switch (Steps[_step].Goal)
            {
                case Goal.PlaceNa:
                    GuidePlaceNa(cam, na);
                    break;
                case Goal.OpenDetails:
                    _overlay.Tap(TapPoint((RectTransform)_info.ToggleButton.transform));
                    break;
                case Goal.WrongPair:
                    if (PutAway(na)) AskNaBack(cam); else GuidePair(cam, na, Element.Mg);
                    break;
                case Goal.RemoveMg:
                    GuideRemove(cam, Newest(Element.Mg));
                    break;
                case Goal.RightPair:
                    if (PutAway(na)) AskNaBack(cam); else GuidePair(cam, na, Element.Cl);
                    break;
                case Goal.Confirm:
                    _overlay.Tap(TapPoint((RectTransform)_understood.transform));
                    break;
                case Goal.Separate:
                    GuideSeparate(cam, na);
                    break;
                case Goal.PutAway:
                    if (PutAway(na)) AskNaBack(cam); else GuideRemove(cam, Newest(Element.Cl));
                    break;
            }
        }

        /// <summary>Cạnh khung mờ thứ nhất: cỡ thẻ nhìn từ 35 cm, lấy từ phép chiếu của camera nên đúng với mọi góc nhìn rộng hẹp.</summary>
        float FrameEdge(Camera cam) => CardCatalog.CardSizeMeters / ViewDistance * cam.projectionMatrix.m11 * 0.5f * _overlay.Height;

        void GuidePlaceNa(Camera cam, CardRegistry.Entry na)
        {
            float edge = FrameEdge(cam);
            bool here = na != null && na.Tracked;
            var at = here ? Project(cam, na.Position) : Vector2.zero;
            if (here && at.magnitude < edge * 0.5f) { Go(_step + 1); return; }
            _overlay.Square(Vector2.zero, edge, "Thẻ Na");
            ArrowTo(here ? at : (Vector2?)null, Vector2.zero, edge);
            Say(here ? "Đã thấy thẻ Na. Đưa máy hoặc dời thẻ để thẻ nằm giữa khung mờ." : WrongCard(Element.Na) ?? Steps[_step].Message);
        }

        /// <summary>Đặt thẻ thứ hai vào khung mờ cạnh Na. Mg chỉ cần thành một nhóm với Na; Cl phải ghép ra NaCl.</summary>
        void GuidePair(Camera cam, CardRegistry.Entry na, Element second)
        {
            if (second == Element.Mg ? SameGroup(Element.Na, second) : MadeSalt()) { Go(_step + 1); return; }
            var card = Newest(second);
            bool here = card != null && card.Tracked;
            var right = RightOf(cam, na);
            var forward = Vector3.Cross(right, na.Rotation * Vector3.up);
            var center = na.Position + right * PairDistance;
            float half = CardCatalog.CardSizeMeters * 0.5f;
            string name = Elements.Symbol(second);
            _overlay.Quad(Project(cam, center - right * half - forward * half), Project(cam, center - right * half + forward * half),
                Project(cam, center + right * half + forward * half), Project(cam, center + right * half - forward * half), "Thẻ " + name);
            float edge = (Project(cam, center + right * half) - Project(cam, center - right * half)).magnitude;
            ArrowTo(here ? Project(cam, card.Position) : (Vector2?)null, Project(cam, center), edge);
            // Thẻ bị mép màn hình cắt thì máy không nhận ra, nên phải thấy trọn khung trước đã.
            bool cut = !_overlay.Inside(Project(cam, center + right * half));
            Say(here ? $"Đã thấy thẻ {name}. Đưa thẻ {name} vào khung mờ, sát thẻ Na."
                : WrongCard(second) ?? (cut ? $"Lùi máy ra một chút để thấy trọn khung mờ, rồi đặt thẻ {name} vào đó." : Steps[_step].Message));
        }

        void GuideSeparate(Camera cam, CardRegistry.Entry na)
        {
            var cl = Newest(Element.Cl);
            if (PutAway(na) || PutAway(cl)) { Say("Bước này chỉ tách, chưa cất. Đặt lại hai thẻ lên bàn, cách xa nhau."); return; }
            Say(Steps[_step].Message);
            if (!na.Tracked || !cl.Tracked) return;
            if (OnTable(Element.Na) && OnTable(Element.Cl) && !SameGroup(Element.Na, Element.Cl)) { Go(_step + 1); return; }
            // Kéo ra xa Na theo đường nối hai thẻ; hết chỗ bên đó thì kéo lên phía trên màn hình.
            var from = Project(cam, cl.Position);
            var away = (cl.Position - na.Position).normalized;
            var to = Project(cam, na.Position + away * (PairDistance * 2f));
            if (!_overlay.Inside(Project(cam, na.Position + away * (PairDistance * 2f + CardCatalog.CardSizeMeters * 0.5f)))) to = from + new Vector2(0, (to - from).magnitude);
            _overlay.Arrow(from, to);
        }

        /// <summary>Cất thẻ: chỉ ra mép màn hình gần thẻ nhất, xong khi không còn thấy thẻ.</summary>
        void GuideRemove(Camera cam, CardRegistry.Entry card)
        {
            if (PutAway(card)) { Go(_step + 1); return; }
            if (!card.Tracked) return;
            var from = Project(cam, card.Position);
            _overlay.Arrow(from, new Vector2((from.x < 0 ? -1 : 1) * (_overlay.Width * 0.5f - 90), from.y - 260));
        }

        /// <summary>Giữa chừng mất thẻ Na thì nhờ đặt lại, không lùi bước.</summary>
        void AskNaBack(Camera cam)
        {
            float edge = FrameEdge(cam);
            _overlay.Square(Vector2.zero, edge, "Thẻ Na");
            ArrowTo(null, Vector2.zero, edge);
            Say("Không thấy thẻ Na. Đặt lại thẻ Na lên bàn để làm tiếp.");
        }

        /// <summary>Mũi tên dừng ở mép khung. Thẻ chưa thấy thì chỉ từ mép dưới màn hình vào.</summary>
        void ArrowTo(Vector2? card, Vector2 target, float edge)
        {
            var from = card ?? new Vector2(Mathf.Clamp(target.x + 260, -400, 400), -_overlay.Height * 0.5f + 180);
            var d = target - from;
            if (d.magnitude < edge * 0.6f) return; // thẻ gần tới nơi: mũi tên quá ngắn chỉ che thẻ
            _overlay.Arrow(from, target - d.normalized * edge * 0.6f);
        }

        // ---------------- Thẻ ----------------

        /// <summary>Thẻ của một nguyên tố (bộ thẻ có Na-A, Na-B…): lấy tấm vừa thấy gần đây nhất.</summary>
        static CardRegistry.Entry Newest(Element e)
        {
            CardRegistry.Entry best = null;
            foreach (var c in CardRegistry.Instance.Entries)
                if (!c.IsMoleculeCard && c.Element == e && (best == null || c.LastTrackedTime > best.LastTrackedTime)) best = c;
            return best;
        }

        static bool PutAway(CardRegistry.Entry c) => c == null || CardRegistry.Instance.SecondsSinceLost(c) > PutAwaySeconds;

        /// <summary>Lời nhắc khi trên bàn có thẻ khác thẻ cần đặt (không tính Na), null nếu không có.</summary>
        static string WrongCard(Element wanted)
        {
            foreach (var c in CardRegistry.Instance.Entries)
            {
                if (!c.Tracked || (!c.IsMoleculeCard && (c.Element == wanted || c.Element == Element.Na))) continue;
                string seen = c.IsMoleculeCard ? GameData.Db.FormulaOf(c.MoleculeId) : Elements.Symbol(c.Element), need = Elements.Symbol(wanted);
                return $"Đây là thẻ {seen}, bước này cần thẻ {need}. Cất thẻ {seen} rồi đặt thẻ {need}.";
            }
            return null;
        }

        static bool Has(CardGroup g, Element e)
        {
            foreach (var n in g.Nodes) if (n.Element == e) return true;
            return false;
        }

        bool OnTable(Element e)
        {
            foreach (var r in _gm.Results) if (Has(r.Group, e)) return true;
            return false;
        }

        bool SameGroup(Element a, Element b)
        {
            foreach (var r in _gm.Results) if (Has(r.Group, a) && Has(r.Group, b)) return true;
            return false;
        }

        bool MadeSalt()
        {
            foreach (var r in _gm.Results) if (r.Stable != null && r.Stable.State == ValidationState.Valid && r.Stable.MoleculeId == "NaCl") return true;
            return false;
        }

        // ---------------- Toạ độ ----------------

        /// <summary>Cạnh của thẻ Na hướng về bên phải màn hình nhất, nên khung thứ hai luôn thẳng hàng với thẻ dù thẻ bị xoay.</summary>
        static Vector3 RightOf(Camera cam, CardRegistry.Entry card)
        {
            var x = card.Rotation * Vector3.right;
            var z = card.Rotation * Vector3.forward;
            float dx = Vector3.Dot(x, cam.transform.right), dz = Vector3.Dot(z, cam.transform.right);
            return Mathf.Abs(dx) >= Mathf.Abs(dz) ? x * Mathf.Sign(dx) : z * Mathf.Sign(dz);
        }

        /// <summary>Điểm trong không gian → toạ độ trên lớp chỉ đường, gốc ở giữa màn hình.</summary>
        Vector2 Project(Camera cam, Vector3 world)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_overlay.rectTransform, cam.WorldToScreenPoint(world),
                _canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _canvas.worldCamera, out var p);
            return p;
        }

        /// <summary>Chỗ bàn tay chạm trên nút: lệch về góc phải dưới để không che chữ.</summary>
        Vector2 TapPoint(RectTransform t) =>
            _overlay.rectTransform.InverseTransformPoint(t.TransformPoint(new Vector2(Mathf.Lerp(t.rect.xMin, t.rect.xMax, 0.85f), Mathf.Lerp(t.rect.yMin, t.rect.yMax, 0.3f))));
    }

    /// <summary>
    /// Lớp vẽ chỉ đường: khung nét đứt, mũi tên cong có chấm chạy, vòng chạm và bàn tay. Không nhận chạm.
    /// Màn hướng dẫn gọi Clear rồi đặt lại hình mỗi khung hình.
    /// </summary>
    public sealed class TutorialOverlay : MaskableGraphic
    {
        const float LoopSeconds = 1.9f, TapSeconds = 1.2f, HandSize = 130;
        const int CurveSteps = 24;

        readonly Vector2[] _quad = new Vector2[4], _curve = new Vector2[CurveSteps + 1];
        bool _hasQuad, _hasArrow, _hasTap;
        Vector2 _tap;
        Image _hand;
        Image _tag;
        TextMeshProUGUI _label;

        public float Width => rectTransform.rect.width;
        public float Height => rectTransform.rect.height;

        public static TutorialOverlay Create(Transform parent)
        {
            var go = new GameObject("TutOverlay", typeof(RectTransform), typeof(CanvasRenderer));
            go.transform.SetParent(parent, false);
            var o = go.AddComponent<TutorialOverlay>();
            o.raycastTarget = false;
            UIFactory.Anchor(o.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f);
            // Nền tối sau chữ để đọc được cả trên mặt bàn sáng màu.
            o._tag = UIFactory.Box(go.transform, "Tag", new Color(0.06f, 0.08f, 0.12f, 0.75f), 34);
            o._tag.raycastTarget = false;
            o._tag.rectTransform.pivot = new Vector2(0.5f, 0);
            o._label = UIFactory.Label(o._tag.transform, "", UIFactory.FontSmall, Weight.Black, TextAlignmentOptions.Center, Color.white);
            o._label.textWrappingMode = TextWrappingModes.NoWrap;
            UIFactory.Anchor(o._label.rectTransform, 0, 0, 1, 1);
            o._hand = UIFactory.Icon(go.transform, "hand", HandSize, Color.white);
            o._hand.name = "Hand";
            o._hand.rectTransform.pivot = new Vector2(0.33f, 0.92f); // đầu ngón trỏ
            o.Cover();
            o.Clear();
            return o;
        }

        /// <summary>Phủ cả canvas chứ không chỉ vùng an toàn, để tâm lớp này trùng tâm khung hình camera.</summary>
        void Cover()
        {
            var root = (RectTransform)canvas.rootCanvas.transform;
            if (rectTransform.sizeDelta != root.rect.size) rectTransform.sizeDelta = root.rect.size;
            transform.position = root.TransformPoint(root.rect.center);
        }

        void LateUpdate() => Cover();

        /// <summary>Điểm này có nằm trong màn hình không.</summary>
        public bool Inside(Vector2 p) => Mathf.Abs(p.x) < Width * 0.5f && Mathf.Abs(p.y) < Height * 0.5f;

        public void Clear()
        {
            _hasQuad = _hasArrow = _hasTap = false;
            _hand.enabled = false;
            _tag.enabled = _label.enabled = false;
            SetVerticesDirty();
        }

        public void Square(Vector2 center, float edge, string text)
        {
            float h = edge * 0.5f;
            Quad(center + new Vector2(-h, -h), center + new Vector2(-h, h), center + new Vector2(h, h), center + new Vector2(h, -h), text);
        }

        public void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, string text)
        {
            _quad[0] = a; _quad[1] = b; _quad[2] = c; _quad[3] = d;
            _hasQuad = true;
            _tag.enabled = _label.enabled = true;
            if (_label.text != text)
            {
                _label.text = text;
                _tag.rectTransform.sizeDelta = _label.GetPreferredValues(text) + new Vector2(48, 18);
            }
            // Chữ nằm trên khung: mũi tên thường đi từ dưới lên nên không đè vào nhau.
            float top = Mathf.Max(Mathf.Max(a.y, b.y), Mathf.Max(c.y, d.y));
            _tag.rectTransform.anchoredPosition = new Vector2((a.x + b.x + c.x + d.x) * 0.25f, top + 18);
        }

        public void Arrow(Vector2 from, Vector2 to)
        {
            var d = to - from;
            float bend = Mathf.Min(140f, d.magnitude * 0.3f);
            // Đường đi ngang cong lên trên, đường đi dọc cong sang trái, giống bản demo.
            var mid = (from + to) * 0.5f + (Mathf.Abs(d.x) > Mathf.Abs(d.y) ? new Vector2(0, bend) : new Vector2(-bend, 0));
            for (int i = 0; i <= CurveSteps; i++)
            {
                float t = (float)i / CurveSteps;
                _curve[i] = (1 - t) * (1 - t) * from + 2 * t * (1 - t) * mid + t * t * to;
            }
            _hasArrow = true;
            float k = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.15f, 0.8f, Mathf.Repeat(Time.time / LoopSeconds, 1f)));
            int at = Mathf.Min((int)(k * CurveSteps), CurveSteps - 1);
            PlaceHand(Vector2.Lerp(_curve[at], _curve[at + 1], k * CurveSteps - at));
        }

        public void Tap(Vector2 at)
        {
            _hasTap = true;
            _tap = at;
            PlaceHand(at + new Vector2(0, -12f * (0.5f + 0.5f * Mathf.Cos(Time.time / TapSeconds * 2f * Mathf.PI))));
        }

        void PlaceHand(Vector2 at)
        {
            _hand.enabled = true;
            _hand.rectTransform.anchoredPosition = at;
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (_hasQuad)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 5f);
                AddQuad(vh, _quad[0], _quad[1], _quad[2], _quad[3], new Color(1, 1, 1, 0.16f));
                for (int i = 0; i < 4; i++) Line(vh, _quad[i], _quad[(i + 1) % 4], 12 + 14 * pulse, Fade(UIFactory.Yellow, 0.55f - 0.3f * pulse));
                for (int i = 0; i < 4; i++) Dashes(vh, _quad[i], _quad[(i + 1) % 4]);
            }
            if (_hasArrow)
            {
                int last = CurveSteps;
                for (int i = 0; i < last; i++) Line(vh, _curve[i], _curve[i + 1], 18, UIFactory.Yellow);
                var dir = (_curve[last] - _curve[last - 1]).normalized;
                var side = new Vector2(-dir.y, dir.x);
                var tail = _curve[last] - dir * 14;
                AddQuad(vh, _curve[last] + dir * 34, tail + side * 34, tail, tail - side * 34, UIFactory.Yellow);
                float run = Mathf.Repeat(Time.time / 0.6f, 1f);
                for (int i = 0; i + 2 <= last; i += 2)
                {
                    var p = Vector2.Lerp(_curve[i], _curve[i + 2], run);
                    Line(vh, p - new Vector2(4, 0), p + new Vector2(4, 0), 8, Color.white);
                }
            }
            if (_hasTap)
            {
                float t = Mathf.Repeat(Time.time / TapSeconds, 1f), r = Mathf.Lerp(40, 96, t);
                var ring = Fade(UIFactory.Yellow, 1 - t);
                for (int i = 0; i < 32; i++) Line(vh, _tap + OnCircle(i) * r, _tap + OnCircle(i + 1) * r, 12, ring);
            }
        }

        static Vector2 OnCircle(int i) => new Vector2(Mathf.Cos(i * Mathf.PI / 16), Mathf.Sin(i * Mathf.PI / 16));

        static Color Fade(Color c, float a) => new Color(c.r, c.g, c.b, a);

        /// <summary>Số nét theo chiều dài cạnh; hai đầu cạnh luôn là nét liền để thấy rõ bốn góc.</summary>
        static void Dashes(VertexHelper vh, Vector2 a, Vector2 b)
        {
            int n = Mathf.Max(2, Mathf.RoundToInt((b - a).magnitude / 46));
            float unit = 1f / (n + (n - 1) * 0.7f);
            for (int i = 0; i < n; i++)
                Line(vh, Vector2.Lerp(a, b, i * unit * 1.7f), Vector2.Lerp(a, b, i * unit * 1.7f + unit), 9, Color.white);
        }

        static void Line(VertexHelper vh, Vector2 a, Vector2 b, float width, Color color)
        {
            var d = (b - a).normalized;
            var n = new Vector2(-d.y, d.x) * width * 0.5f;
            AddQuad(vh, a - n, a + n, b + n, b - n, color);
        }

        static void AddQuad(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color color)
        {
            int i = vh.currentVertCount;
            vh.AddVert(a, color, Vector2.zero);
            vh.AddVert(b, color, Vector2.zero);
            vh.AddVert(c, color, Vector2.zero);
            vh.AddVert(d, color, Vector2.zero);
            vh.AddTriangle(i, i + 1, i + 2);
            vh.AddTriangle(i, i + 2, i + 3);
        }
    }
}
