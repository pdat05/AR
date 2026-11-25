using System;
using System.Linq;
using System.Text;
using MoleculeAR.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MoleculeAR.View
{
    /// <summary>
    /// Bảng thông tin chất (C-403), dạng thẻ trắng ở đáy màn hình.
    /// Thu gọn: công thức + tóm tắt (tên · σ/π · phân cực). Mở "Chi tiết": ảnh Lewis, cặp e riêng, Δχ, hình dạng, ghi chú.
    /// Hợp chất ion: chuyển electron, ghi rõ "sơ đồ ion", nút "Xem tinh thể NaCl".
    /// </summary>
    public sealed class InfoPanel : MonoBehaviour
    {
        RectTransform _root, _body;
        TextMeshProUGUI _formula, _sub, _details;
        Image _lewis, _lewisBg;
        Button _toggle, _extra;
        bool _expanded;
        Action _extraAction;

        public static InfoPanel Create(Transform parent)
        {
            var card = UIFactory.CardBox(parent, "InfoPanel", 44, 24, null, false);
            UIFactory.Float(card.GetComponent<Image>());
            var p = card.gameObject.AddComponent<InfoPanel>();
            p.Build(card);
            p.Hide();
            return p;
        }

        void Build(RectTransform card)
        {
            _root = card;
            var head = UIFactory.Empty(card, "Header");
            var h = UIFactory.Horizontal(head, 24, 0, false);
            h.childForceExpandHeight = false;
            _formula = UIFactory.Label(head, "", 70, Weight.Black, TextAlignmentOptions.Left);
            _formula.textWrappingMode = TextWrappingModes.NoWrap;
            _sub = UIFactory.Label(head, "", UIFactory.FontSmall, Weight.Bold, TextAlignmentOptions.Left, UIFactory.Text2);
            UIFactory.Width(_sub, 0, 1);
            _toggle = UIFactory.RoundButton(head, null, ToggleExpanded, 110, "Chi tiết");
            if (_toggle.TryGetComponent<Shadow>(out var sh)) sh.enabled = false; // nút trong thẻ: viền xám, không đổ bóng
            var o = _toggle.gameObject.AddComponent<Outline>();
            o.effectColor = UIFactory.Line2;
            o.effectDistance = new Vector2(4, -4);

            _body = UIFactory.Empty(card, "Body");
            var b = UIFactory.Horizontal(_body, 36, 0, false);
            b.childAlignment = TextAnchor.UpperLeft;
            b.childForceExpandHeight = false;
            _lewisBg = UIFactory.Box(_body, "LewisBg", UIFactory.Hex("#1d2333"), 32);
            UIFactory.Width(_lewisBg, 300);
            UIFactory.Size(_lewisBg, 300, 300);
            var lewisGo = new GameObject("Lewis", typeof(RectTransform), typeof(Image));
            lewisGo.transform.SetParent(_lewisBg.transform, false);
            _lewis = lewisGo.GetComponent<Image>();
            _lewis.preserveAspect = true;
            _lewis.raycastTarget = false;
            UIFactory.Anchor(_lewis.rectTransform, 0, 0, 1, 1, 10);
            _details = UIFactory.Label(_body, "", UIFactory.FontSmall, Weight.Bold, TextAlignmentOptions.TopLeft, UIFactory.Text2);
            _details.lineSpacing = 8;
            UIFactory.Width(_details, 0, 1);

            _extra = UIFactory.Button(card, "Xem tinh thể NaCl", () => _extraAction?.Invoke(), ButtonStyle.Primary, UIFactory.FontButton, 140, true);
            SetExpanded(false);
        }

        void ToggleExpanded() => SetExpanded(!_expanded);

        void SetExpanded(bool e)
        {
            _expanded = e;
            _body.gameObject.SetActive(e);
            UIFactory.SetButtonText(_toggle, e ? "Thu gọn" : "Chi tiết");
        }

        public void Hide() => _root.gameObject.SetActive(false);

        static string Num(float v) => v.ToString("0.00").Replace('.', ',');

        public void ShowMolecule(MoleculeData m)
        {
            _root.gameObject.SetActive(true);
            _formula.text = m.Formula;
            _sub.text = $"{m.NameVi} · {m.Sigma}σ {m.Pi}π · {(m.BondPolarity == BondPolarity.Polar ? "phân cực" : "không phân cực")}";
            var sb = new StringBuilder();
            sb.AppendLine($"<color=#1f2433><b>Liên kết:</b></color> {m.Sigma} σ, {m.Pi} π");
            sb.AppendLine($"<color=#1f2433><b>Cặp e riêng:</b></color> {m.LonePairs}");
            sb.AppendLine($"<color=#1f2433><b>Δχ lớn nhất:</b></color> {Num(m.MaxDeltaChi)}");
            sb.AppendLine($"<color=#1f2433><b>Hình dạng:</b></color> {m.ShapeVi}");
            if (m.Bonds.Any(b => b.Dative)) sb.AppendLine("<color=#1f2433><b>Có liên kết cho–nhận</b></color> (mũi tên vàng)");
            if (!string.IsNullOrEmpty(m.NoteVi)) sb.Append($"<color=#e86f1f><b>{m.NoteVi}</b></color>");
            _details.text = sb.ToString().TrimEnd();
            SetLewis(m.LewisSprite);
            SetExtra(null, null);
        }

        public void ShowIonic(IonicCompoundData c, MoleculeDatabase db, Action showCrystal)
        {
            _root.gameObject.SetActive(true);
            _formula.text = c.Formula;
            _sub.text = $"{c.NameVi} · sơ đồ ion";
            var sb = new StringBuilder();
            sb.AppendLine($"<color=#1f2433><b>Chuyển electron:</b></color> {c.TransferVi}");
            foreach (var eq in c.Ions.Select(p => db.Ions[p.IonId].EquationVi).Distinct()) sb.AppendLine(eq);
            sb.AppendLine($"<color=#1f2433><b>Δχ:</b></color> {Num(c.DeltaChi)}");
            sb.AppendLine("<color=#1f2433><b>Liên kết ion:</b></color> lực hút tĩnh điện giữa các ion trái dấu.");
            if (!string.IsNullOrEmpty(c.NoteVi)) sb.Append($"<color=#e86f1f><b>{c.NoteVi}</b></color>");
            _details.text = sb.ToString().TrimEnd();
            SetLewis("lewis_" + c.Id.ToLowerInvariant());
            SetExtra(c.Id == "NaCl" ? "Xem tinh thể NaCl" : null, showCrystal);
        }

        public void ShowText(string header, string body, string lewis = null)
        {
            _root.gameObject.SetActive(true);
            // header dạng "C  <size=60%>...</size>": tách phần tên phụ.
            int i = header.IndexOf("  ", StringComparison.Ordinal);
            _formula.text = i > 0 ? header.Substring(0, i) : header;
            _sub.text = i > 0 ? System.Text.RegularExpressions.Regex.Replace(header.Substring(i), "<[^>]+>", "").Trim() : "";
            _details.text = body;
            SetLewis(lewis);
            SetExtra(null, null);
        }

        void SetLewis(string sprite)
        {
            Sprite s = null;
            if (!string.IsNullOrEmpty(sprite))
            {
                s = Resources.Load<Sprite>("Lewis/" + sprite);
                if (s == null)
                {
                    var tex = Resources.Load<Texture2D>("Lewis/" + sprite);
                    if (tex != null) s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
                }
            }
            _lewis.sprite = s;
            _lewisBg.gameObject.SetActive(s != null);
        }

        void SetExtra(string label, Action action)
        {
            _extraAction = action;
            _extra.gameObject.SetActive(label != null);
            if (label != null) UIFactory.SetButtonText(_extra, label.ToUpperInvariant());
        }
    }
}
