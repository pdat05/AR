using MoleculeAR.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MoleculeAR.View
{
    /// <summary>
    /// Thẻ phản hồi ở đáy màn hình AR (mục 8.3, 8.6): thẻ trắng, icon tròn theo trạng thái
    /// (✓ xanh: Đúng · … vàng: Chưa đủ · ! đỏ: Sai · ? xám: Ngoài phạm vi), tiêu đề tô màu, gợi ý màu cam.
    /// Bản <see cref="CreateWithInfo"/> gộp bảng thông tin chất (công thức, nút Chi tiết) vào phần dưới cùng thẻ.
    /// </summary>
    public sealed class FeedbackUI : MonoBehaviour
    {
        RectTransform _root, _frame;
        Image _card, _icoBg, _icoImg;
        Outline _ring;
        TextMeshProUGUI _icoText, _title, _message, _hint, _status;
        float _toastUntil;
        ValidationState _state = (ValidationState)(-1);
        string _explore;

        /// <summary>Tạo thẻ phản hồi làm con của <paramref name="parent"/> (thường là cột đáy màn hình).</summary>
        /// <param name="compact">Bản gọn cho bài học: chữ nhỏ hơn một bậc để chừa chỗ cho thẻ và mô hình.</param>
        public static FeedbackUI Create(Transform parent, bool compact = false)
        {
            var card = UIFactory.Box(parent, "FeedbackUI", UIFactory.Surface, 56).rectTransform;
            var ui = card.gameObject.AddComponent<FeedbackUI>();
            ui.Build(card, compact, null);
            return ui;
        }

        /// <summary>
        /// Một thẻ chung ở đáy màn hình: phản hồi ở trên, bảng thông tin chất (<paramref name="info"/>) ở dưới, ngăn bằng một vạch mảnh.
        /// Viền màu theo kết quả bao cả thẻ.
        /// </summary>
        public static FeedbackUI CreateWithInfo(Transform parent, bool compact, out InfoPanel info)
        {
            var frame = UIFactory.Box(parent, "ResultCard", UIFactory.Surface, 56);
            UIFactory.Vertical(frame.rectTransform, 0);
            var row = UIFactory.Box(frame.transform, "FeedbackUI", Color.clear, 56).rectTransform;
            var ui = row.gameObject.AddComponent<FeedbackUI>();
            ui.Build(row, compact, frame);
            info = InfoPanel.Create(frame.transform, compact, true);
            return ui;
        }

        /// <summary>Thẻ ngoài cùng (thẻ chung khi gộp với bảng thông tin): ẩn, hiện cả khối.</summary>
        public GameObject Frame => _frame.gameObject;

        void Build(RectTransform card, bool compact, Image frame)
        {
            _root = card;
            _card = frame ?? card.GetComponent<Image>();
            _frame = _card.rectTransform;
            UIFactory.Float(_card);
            _ring = _card.gameObject.AddComponent<Outline>();
            _ring.effectDistance = new Vector2(8, -8);
            _ring.enabled = false;

            // Hàng: icon tròn | cột chữ.
            var row = card.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.spacing = compact ? 28 : 36;
            row.padding = compact ? new RectOffset(34, 34, 28, 28) : new RectOffset(44, 44, 40, 40);
            row.childAlignment = TextAnchor.UpperLeft;
            row.childControlWidth = row.childControlHeight = true;
            row.childForceExpandWidth = row.childForceExpandHeight = false;

            float icon = compact ? 96 : 120;
            _icoBg = UIFactory.Box(card, "Icon", UIFactory.Text3, icon / 2);
            UIFactory.Width(_icoBg, icon);
            UIFactory.Size(_icoBg, icon, icon);
            _icoImg = UIFactory.Icon(_icoBg.transform, "check", 64, Color.white);
            UIFactory.Anchor((RectTransform)_icoImg.transform, 0.22f, 0.22f, 0.78f, 0.78f);
            _icoText = UIFactory.Label(_icoBg.transform, "•", 64, Weight.Black, TextAlignmentOptions.Center, Color.white);
            UIFactory.Anchor(_icoText.rectTransform, 0, 0, 1, 1);

            var col = UIFactory.Empty(card, "Column");
            UIFactory.Vertical(col, 8, 0);
            UIFactory.Width(col, 0, 1);
            _title = UIFactory.Label(col, "Chờ thẻ", compact ? UIFactory.FontBody : UIFactory.FontH3, Weight.Black);
            _message = UIFactory.Label(col, FeedbackText.WaitCards, compact ? UIFactory.FontSmall : UIFactory.FontBody, Weight.Bold, TextAlignmentOptions.TopLeft, UIFactory.Text2);
            _hint = UIFactory.Label(col, "", UIFactory.FontBody, Weight.Black, TextAlignmentOptions.TopLeft, UIFactory.OrangeDark);
            _status = UIFactory.Label(col, "", UIFactory.FontTiny, Weight.Bold, TextAlignmentOptions.TopLeft, UIFactory.Text3);
            _hint.gameObject.SetActive(false);
            SetState(ValidationState.Idle);
        }

        public static Color ColorFor(ValidationState s)
        {
            switch (s)
            {
                case ValidationState.Valid: return UIFactory.Green;
                case ValidationState.Incomplete: return UIFactory.Yellow;
                case ValidationState.WrongStructure:
                case ValidationState.OverBonded: return UIFactory.Red;
                default: return UIFactory.Text3;
            }
        }

        static Color TitleColor(ValidationState s)
        {
            switch (s)
            {
                case ValidationState.Valid: return UIFactory.GreenDark;
                case ValidationState.Incomplete: return UIFactory.YellowDark;
                case ValidationState.WrongStructure:
                case ValidationState.OverBonded: return UIFactory.RedDark;
                default: return UIFactory.Text;
            }
        }

        void SetState(ValidationState s, bool explore = false)
        {
            if (s == _state && !explore) return;
            _state = s;
            _icoBg.color = explore ? UIFactory.Primary : ColorFor(s);
            _title.color = explore ? UIFactory.Text : TitleColor(s);
            bool check = s == ValidationState.Valid && !explore;
            _icoImg.gameObject.SetActive(check);
            _icoText.gameObject.SetActive(!check);
            _icoText.text = explore ? "e⁻" : s == ValidationState.Incomplete ? "…" : s == ValidationState.Unsupported ? "?"
                : s == ValidationState.WrongStructure || s == ValidationState.OverBonded ? "!" : "•";
            _icoText.fontSize = explore ? 48 : 64;
            // Viền màu quanh thẻ khi Đúng hoặc Sai.
            bool ring = s == ValidationState.Valid || s == ValidationState.WrongStructure || s == ValidationState.OverBonded;
            _ring.enabled = ring && !explore;
            if (ring) _ring.effectColor = ColorFor(s);
        }

        public void Show(ValidationState state, string title, string message)
        {
            if (Time.time < _toastUntil) return;
            _root.gameObject.SetActive(true);
            SetState(state);
            if (_title.text != title) _title.text = title;
            if (_message.text != message) _message.text = message;
        }

        /// <summary>Bài học: màu theo kết quả chấm của hoạt động, cùng màu với khung quanh thẻ.</summary>
        public void Show(JudgeState state, string title, string message)
        {
            Show(state == JudgeState.Ok ? ValidationState.Valid : state == JudgeState.Partial ? ValidationState.Incomplete
                : state == JudgeState.Wrong ? ValidationState.WrongStructure : ValidationState.Idle, title ?? "", message ?? "");
            _ring.enabled = state != JudgeState.None;
            _ring.effectColor = ColorFor(_state);
        }

        /// <summary>Chế độ Khám phá: icon xanh dương "e⁻".</summary>
        public void ShowExplore(string title, string message)
        {
            if (Time.time < _toastUntil) return;
            SetState(ValidationState.Idle, true);
            _title.text = title;
            _message.text = message;
        }

        public void Show(ValidationResult r, MoleculeDatabase db)
        {
            string title = FeedbackText.Title(r.State);
            if (r.State == ValidationState.Valid) title += ": " + db.FormulaOf(r.MoleculeId);
            Show(r.State, title, FeedbackText.Message(r, db));
        }

        public void ShowLost() => Show(ValidationState.Idle, "Mất thẻ", FeedbackText.LostCard);

        /// <summary>Thông báo ngắn ưu tiên hơn kết quả thường trong vài giây.</summary>
        public void Toast(ValidationState state, string title, string message, float seconds = 2f)
        {
            _toastUntil = 0;
            Show(state, title, message);
            _toastUntil = Time.time + seconds;
            _frame.localScale = Vector3.one * 1.03f;
        }

        void Update()
        {
            if (_frame.localScale.x > 1.0001f) _frame.localScale = Vector3.Lerp(_frame.localScale, Vector3.one, Time.deltaTime * 10f);
        }

        public void SetHint(string hint)
        {
            _hint.gameObject.SetActive(!string.IsNullOrEmpty(hint));
            _hint.text = hint ?? "";
        }

        public void SetStatus(string text)
        {
            if (_status.text != (text ?? "")) _status.text = text ?? "";
            _status.gameObject.SetActive(!string.IsNullOrEmpty(text));
        }

    }
}
