using System;
using System.Collections.Generic;
using System.Linq;
using MoleculeAR.Core;
using MoleculeAR.View;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MoleculeAR.Game
{
    /// <summary>
    /// Giao diện khi làm hoạt động AR trong bài học (ARRender, drawRail, drawBottom trong demo/che-do-hoc.html):
    /// khung đề ở trên, khung phản hồi và nút chính ở dưới, các nút thao tác ở cột phải, vùng giữa để trống cho thẻ và mô hình.
    /// Chỉ vẽ theo <see cref="StageStatus"/> và gọi <see cref="ILessonStage"/>; không tự chấm và không tự viết lời chấm.
    /// </summary>
    public sealed class LessonArUi : MonoBehaviour
    {
        const float Margin = 36, RowHeight = 110, SideButton = 130;

        GameModeManager _gm;
        ILessonStage _stage;
        LessonItem _item;
        RectTransform _root, _top, _card, _bottom;
        FeedbackUI _feedback;
        InfoPanel _info;
        /// <summary>Chất hoặc nguyên tử đang hiện ở bảng thông tin, để chỉ dựng lại khi đổi.</summary>
        string _infoKey;
        TextMeshProUGUI _place, _stepText;
        Button _skip, _main, _transfer, _openCrystal, _solid;
        readonly List<Image> _dots = new List<Image>();
        readonly List<(string Id, Image Box, GameObject Check, TextMeshProUGUI Text)> _targets = new List<(string, Image, GameObject, TextMeshProUGUI)>();
        Action<int> _onFinished;
        Action _onSkipped;

        /// <summary>Đang ở trong một hoạt động (đã Enter, chưa Leave).</summary>
        bool Active => _item != null;

        public static LessonArUi Create(GameModeManager gm, Action onClose)
        {
            var root = UIFactory.Empty(gm.HudRoot, "LessonAr");
            UIFactory.Anchor(root, 0, 0, 1, 1);
            var ui = root.gameObject.AddComponent<LessonArUi>();
            ui._gm = gm;
            ui._stage = gm.Stage;
            ui._root = root;
            ui.BuildTop(onClose);
            ui.BuildBottom();
            ui.BuildSide();
            root.gameObject.SetActive(false);
            return ui;
        }

        // ---------------- Dựng khung ----------------

        void BuildTop(Action onClose)
        {
            _top = UIFactory.Empty(_root, "ArTop");
            UIFactory.Anchor(_top, 0, 1, 1, 1);
            _top.pivot = new Vector2(0.5f, 1);
            _top.offsetMin = new Vector2(Margin, 0);
            _top.offsetMax = new Vector2(-Margin, -24);
            UIFactory.Vertical(_top, 20);
            _top.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var bar = UIFactory.Empty(_top, "Bar");
            UIFactory.Horizontal(bar, 20, 0, false).childForceExpandHeight = false;
            UIFactory.RoundButton(bar, "back", onClose, RowHeight).name = "ArBack";
            var holder = UIFactory.Empty(bar, "PlaceHolder");
            UIFactory.Horizontal(holder, 0, 0, false).childForceExpandHeight = false;
            UIFactory.Width(holder, 0, 1);
            var pill = UIFactory.Box(holder, "Place", new Color(1, 1, 1, 0.97f), 48);
            UIFactory.Pad(UIFactory.Vertical(pill.rectTransform, 0), 40, 40, 22, 22);
            _place = UIFactory.Label(pill.transform, "", UIFactory.FontSmall, Weight.Black, TextAlignmentOptions.Center);
            _place.textWrappingMode = TextWrappingModes.NoWrap;
            _skip = UIFactory.RoundButton(bar, "close", () => _onSkipped?.Invoke(), RowHeight); // X: bỏ qua hoạt động
            _skip.name = "Skip";

            _card = UIFactory.CardBox(_top, "Task", 32, 16);
            _card.GetComponent<Image>().raycastTarget = true; // chạm vào khung đề không xoay mô hình phía sau
        }

        void BuildBottom()
        {
            _bottom = UIFactory.Empty(_root, "ArBottom");
            UIFactory.Anchor(_bottom, 0, 0, 1, 0);
            _bottom.pivot = new Vector2(0.5f, 0);
            _bottom.offsetMin = new Vector2(Margin, 36);
            _bottom.offsetMax = new Vector2(-Margin, 36);
            UIFactory.Vertical(_bottom, 26);
            _bottom.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            // Phản hồi và bảng thông tin chất chung một thẻ, viền theo kết quả chấm.
            _feedback = FeedbackUI.CreateWithInfo(_bottom, true, out _info);
            _feedback.Frame.GetComponent<Image>().raycastTarget = true; // chạm vào thẻ không xoay mô hình phía sau
            _info.Resized += FitMiddle;
            _feedback.SetStatus(null);
            _main = UIFactory.Button(_bottom, "", () => _onFinished?.Invoke(_stage.Status.Errors), ButtonStyle.Green, UIFactory.FontButton, 140);
            _main.name = "ArMain";
        }

        /// <summary>Thêm nút vào cột phải có sẵn, phía trên Tự xoay và Đặt lại góc nhìn.</summary>
        void BuildSide()
        {
            var side = _gm.SideButtons;
            // Nút hiện trục toạ độ báo qua khung phản hồi của chế độ cũ, không dùng trong bài học.
            var axes = side.Find("Round target");
            if (axes != null) axes.gameObject.SetActive(false);
            _solid = SideAction("Mô hình đặc", () => _stage.SetCrystalSolid(!_stage.Status.CrystalSolid));
            _openCrystal = SideAction("Mở tinh thể", () => _stage.OpenCrystal(true));
            _transfer = SideAction("Nhường e", () => _stage.TransferElectron());
        }

        /// <summary>Nút có chữ, dài hơn cột 130 nên nằm trong một ô giữ chỗ và tràn sang trái.</summary>
        Button SideAction(string text, Action onClick)
        {
            var slot = UIFactory.Empty(_gm.SideButtons, "Action " + text);
            slot.SetAsFirstSibling();
            UIFactory.Size(slot, SideButton, SideButton);
            var b = UIFactory.Button(slot, text, onClick, ButtonStyle.Primary, UIFactory.FontSmall, SideButton);
            b.name = "Button";
            var rt = (RectTransform)b.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(320, SideButton);
            slot.gameObject.SetActive(false);
            return b;
        }

        static void ShowSlot(Button b, bool on) => b.transform.parent.gameObject.SetActive(on);

        // ---------------- Vào, rời hoạt động ----------------

        /// <param name="place">Vị trí trong bài, ví dụ "Bài 10 · 3/5".</param>
        /// <param name="onFinished">Bấm Tiếp tục sau khi làm xong; nhận số lần ghép sai.</param>
        public void Enter(LessonItem item, string place, Action<int> onFinished, Action onSkipped)
        {
            Leave();
            _item = item;
            _onFinished = onFinished;
            _onSkipped = onSkipped;
            _place.text = place;
            _infoKey = null;
            _info.Hide();
            BuildTask(item);
            if (item.Activity == ActivityKind.Lose || item.Activity == ActivityKind.Gain)
                UIFactory.SetButtonText(_transfer, item.Activity == ActivityKind.Lose ? "Nhường e" : "Nhận e");
            _root.gameObject.SetActive(true);
            _stage.StatusChanged += Show;
            _stage.Completed += OnCompleted;
            _stage.Begin(item);
            SetCompleted(false);
            Show(_stage.Status);
        }

        /// <summary>Bỏ đăng ký rồi mới tắt sân khấu, nên lần làm sau không nhận sự kiện hai lần. Gọi lại nhiều lần cũng được.</summary>
        public void Leave()
        {
            if (!Active) return;
            Unsubscribe();
            _item = null;
            _stage.End();
            ShowSlot(_transfer, false);
            ShowSlot(_openCrystal, false);
            ShowSlot(_solid, false);
            _root.gameObject.SetActive(false);
        }

        void Unsubscribe()
        {
            _stage.StatusChanged -= Show;
            _stage.Completed -= OnCompleted;
        }

        void OnDestroy()
        {
            if (Active) Unsubscribe();
        }

        // ---------------- Khung đề ----------------

        void BuildTask(LessonItem item)
        {
            foreach (Transform c in _card) { c.gameObject.SetActive(false); Destroy(c.gameObject); }
            _dots.Clear();
            _targets.Clear();

            var head = UIFactory.Empty(_card, "Head");
            var h = UIFactory.Horizontal(head, 12, 0, false);
            h.childAlignment = TextAnchor.MiddleLeft; h.childForceExpandHeight = false;
            var tag = UIFactory.Label(head, item.SgkLabel != null ? "SGK · " + item.SgkLabel : "Hoạt động với thẻ", UIFactory.FontTiny, Weight.Black,
                TextAlignmentOptions.Left, UIFactory.PurpleDark);
            UIFactory.Width(tag, 0, 1);
            int steps = StepCount(item);
            _stepText = null;
            if (steps > 1)
            {
                for (int i = 0; i < steps; i++) _dots.Add(UIFactory.Icon(head, "circle", 26, UIFactory.Line2));
                _stepText = UIFactory.Label(head, "", UIFactory.FontTiny, Weight.Black, TextAlignmentOptions.Right, UIFactory.Text2);
                _stepText.textWrappingMode = TextWrappingModes.NoWrap;
            }
            UIFactory.Label(_card, item.Hint ?? item.Text, UIFactory.FontSmall, Weight.Black);

            if (item.Targets.Count < 2) return;
            var list = UIFactory.Empty(_card, "Targets");
            var lh = UIFactory.Horizontal(list, 16, 0, false);
            lh.childAlignment = TextAnchor.MiddleLeft; lh.childForceExpandHeight = false;
            foreach (var id in item.Targets)
            {
                var box = UIFactory.Box(list, "Target " + id, UIFactory.Bg, 26);
                var bh = UIFactory.Horizontal(box.rectTransform, 10, 0, false);
                UIFactory.Pad(bh, 24, 24, 10, 10);
                bh.childForceExpandHeight = false;
                UIFactory.Width(box, -1, 0);
                var check = UIFactory.Icon(box.transform, "check", 32, UIFactory.GreenDark).gameObject;
                var text = UIFactory.Label(box.transform, GameData.Db.FormulaOf(id), UIFactory.FontSmall, Weight.Black);
                text.textWrappingMode = TextWrappingModes.NoWrap;
                _targets.Add((id, box, check, text));
            }
        }

        static int StepCount(LessonItem item) => item.Activity == ActivityKind.Shells ? item.Elements.Count
            : item.Activity == ActivityKind.Orbital ? ActivitySession.OrbitalMolecules.Length
            : item.Kind == ItemKind.Build ? item.Targets.Count : 1;

        // ---------------- Cập nhật theo trạng thái ----------------

        void Show(StageStatus s)
        {
            if (!Active) return;
            _feedback.Show(s.State, s.Title, s.Message);
            for (int i = 0; i < _dots.Count; i++)
                _dots[i].color = i < s.Step ? UIFactory.Green : i == s.Step ? UIFactory.Primary : UIFactory.Line2;
            if (_stepText != null) _stepText.text = $"{s.Step}/{s.StepCount}";
            foreach (var t in _targets)
            {
                bool done = _stage.IsDone(t.Id);
                t.Box.color = done ? UIFactory.GreenSoft : UIFactory.Bg;
                t.Check.SetActive(done);
                t.Text.color = done ? UIFactory.GreenDark : UIFactory.Text2;
            }
            ShowSlot(_transfer, s.CanTransfer);
            ShowSlot(_openCrystal, s.CanOpenCrystal);
            ShowSlot(_solid, s.CrystalOpen);
            UIFactory.SetButtonText(_solid, s.CrystalSolid ? "Mô hình rỗng" : "Mô hình đặc");
            ShowInfo(s);
            FitMiddle();
        }

        /// <summary>
        /// Bảng thông tin trên khung phản hồi: ghép đúng thì hiện chất và mở sẵn phần bài cần (công thức hoặc thanh Δχ);
        /// hoạt động một thẻ thì hiện cấu hình electron của nguyên tử, xong nhường hoặc nhận electron thì của ion.
        /// </summary>
        void ShowInfo(StageStatus s)
        {
            bool oneCard = _item.Activity == ActivityKind.Shells || _item.Activity == ActivityKind.Lose || _item.Activity == ActivityKind.Gain;
            bool right = s.State == JudgeState.Ok && !s.CrystalOpen; // đang xem tinh thể thì nhường chỗ cho tinh thể
            bool ion = s.Completed && _item.Activity != ActivityKind.Shells;
            string key = !right ? null : oneCard ? (s.Element != null ? s.Element + (ion ? " ion" : "") : null) : s.MoleculeId;
            if (key == _infoKey) return;
            _infoKey = key;
            if (key == null) { _info.Hide(); return; }
            var db = GameData.Db;
            if (oneCard)
            {
                bool lose = _item.Activity == ActivityKind.Lose;
                _info.ShowElement(s.Element.Value, ion ? db.Ions.Values.First(i => i.El == s.Element && (lose ? i.Charge > 0 : i.Charge < 0)) : null);
                return;
            }
            _info.Focus(_item.Show);
            var m = db.Molecule(key);
            if (m != null) _info.ShowMolecule(m);
            else _info.ShowIonic(db.Ionic(key), db, null);
        }

        void OnCompleted()
        {
            if (Active) SetCompleted(true);
        }

        /// <summary>Khoá nút chính tới khi làm xong; xong rồi thì không cho bỏ qua nữa để không mất kết quả.</summary>
        void SetCompleted(bool done)
        {
            _main.interactable = done;
            UIFactory.SetButtonStyle(_main, ButtonStyle.Green);
            if (!done) _main.GetComponent<Image>().color = UIFactory.Hex("#9fe09e");
            UIFactory.SetButtonText(_main, done ? "TIẾP TỤC" : "Làm xong hoạt động để tiếp tục");
            _skip.gameObject.SetActive(!done);
        }

        /// <summary>Làm xong mà bảng thông tin đang mở thì cất khung đề, để vùng giữa vẫn đủ chỗ cho thẻ và mô hình; thu gọn bảng thì khung đề hiện lại.</summary>
        void FitMiddle()
        {
            _card.gameObject.SetActive(!(_stage.Status.Completed && _info.IsOpen));
            PlaceSide();
        }

        /// <summary>Đặt cột nút phải vào giữa khoảng trống giữa khung đề và khung phản hồi, vì hai khung cao thấp theo nội dung.</summary>
        void PlaceSide()
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(_top);
            LayoutRebuilder.ForceRebuildLayoutImmediate(_bottom);
            float top = _top.rect.height - _top.anchoredPosition.y, bottom = _bottom.rect.height + _bottom.anchoredPosition.y;
            var side = _gm.SideButtons;
            side.anchoredPosition = new Vector2(side.anchoredPosition.x, (bottom - top) / 2);
        }
    }
}
