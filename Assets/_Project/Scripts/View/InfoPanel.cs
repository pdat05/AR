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
    /// Thu gọn: công thức + tóm tắt (tên · σ/π · liên kết phân cực). Mở "Chi tiết": ba dạng công thức, cặp e riêng, hình dạng, ghi chú, thanh Δχ.
    /// Hợp chất ion: chuyển electron, ghi rõ "sơ đồ ion", nút "Xem tinh thể NaCl".
    /// Dùng ở cả màn ghép tự do và bài học; bài học dùng bản gọn và chọn sẵn phần cần mở.
    /// </summary>
    public sealed class InfoPanel : MonoBehaviour
    {
        const string Co2Note = "Liên kết C=O phân cực, nhưng phân tử thẳng nên phân tử CO₂ không phân cực.";

        RectTransform _root, _body;
        TextMeshProUGUI _formula, _sub, _details;
        FormulaPanel _formulas;
        DeltaChiBar _deltaChi;
        Button _toggle, _extra;
        bool _expanded, _compact;
        Action _extraAction;
        /// <summary>Phần hiện khi mở bảng: None là tất cả, Formula chỉ công thức, DeltaChi chỉ thanh Δχ.</summary>
        ShowKind _section = ShowKind.None;

        /// <summary>Bảng đang hiện và đang mở phần chi tiết.</summary>
        public bool IsOpen => _expanded && _root.gameObject.activeSelf;

        /// <summary>Nút Chi tiết / Thu gọn, để màn hướng dẫn chỉ tay vào.</summary>
        public Button ToggleButton => _toggle;

        /// <summary>Bảng vừa đổi chiều cao do người học bấm Chi tiết / Thu gọn.</summary>
        public event Action Resized;

        /// <param name="embedded">Nằm trong thẻ chung với khung phản hồi (<see cref="FeedbackUI.CreateWithInfo"/>):
        /// không nền, không bóng, vạch mảnh ngăn với phần phản hồi phía trên.</param>
        public static InfoPanel Create(Transform parent, bool compact = false, bool embedded = false)
        {
            int pad = compact ? 30 : 44;
            var card = UIFactory.CardBox(parent, "InfoPanel", pad, compact ? 18 : 24, embedded ? Color.clear : (Color?)null, false);
            if (embedded)
            {
                // Lề trái, phải theo hàng phản hồi; phía trên là vạch ngăn nên không cần lề.
                int side = compact ? 34 : 44;
                card.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(side, side, 0, compact ? 28 : 40);
                var line = UIFactory.Box(card, "Divider", UIFactory.Line, 0);
                line.sprite = null;
                var le = line.gameObject.AddComponent<LayoutElement>();
                le.minHeight = le.preferredHeight = 3;
            }
            else UIFactory.Float(card.GetComponent<Image>());
            var p = card.gameObject.AddComponent<InfoPanel>();
            p.Build(card, compact);
            p.Hide();
            return p;
        }

        void Build(RectTransform card, bool compact)
        {
            _root = card;
            _compact = compact;
            var head = UIFactory.Empty(card, "Header");
            var h = UIFactory.Horizontal(head, 24, 0, false);
            h.childForceExpandHeight = false;
            _formula = UIFactory.Label(head, "", compact ? UIFactory.FontH2 : 70, Weight.Black, TextAlignmentOptions.Left);
            _formula.textWrappingMode = TextWrappingModes.NoWrap;
            _sub = UIFactory.Label(head, "", compact ? UIFactory.FontTiny : UIFactory.FontSmall, Weight.Bold, TextAlignmentOptions.Left, UIFactory.Text2);
            UIFactory.Width(_sub, 0, 1);
            _toggle = UIFactory.RoundButton(head, null, ToggleExpanded, compact ? 90 : 110, "Chi tiết");
            _toggle.name = "Toggle";
            if (_toggle.TryGetComponent<Shadow>(out var sh)) sh.enabled = false; // nút trong thẻ: viền xám, không đổ bóng
            var o = _toggle.gameObject.AddComponent<Outline>();
            o.effectColor = UIFactory.Line2;
            o.effectDistance = new Vector2(4, -4);

            _body = UIFactory.Empty(card, "Body");
            UIFactory.Vertical(_body, compact ? 18 : 24);
            _formulas = FormulaPanel.Create(_body, 260);
            _details = UIFactory.Label(_formulas.Side, "", UIFactory.FontTiny, Weight.Bold, TextAlignmentOptions.TopLeft, UIFactory.Text2);
            _details.lineSpacing = 8;
            _deltaChi = DeltaChiBar.Create(_body);

            _extra = UIFactory.Button(card, "Xem tinh thể NaCl", () => _extraAction?.Invoke(), ButtonStyle.Primary, UIFactory.FontButton, 140, true);
            SetExpanded(false);
        }

        void ToggleExpanded()
        {
            SetExpanded(!_expanded);
            Resized?.Invoke();
        }

        void SetExpanded(bool e)
        {
            _expanded = e;
            _body.gameObject.SetActive(e);
            UIFactory.SetButtonText(_toggle, e ? "Thu gọn" : "Chi tiết");
        }

        /// <summary>Bài học: Formula hoặc DeltaChi thì mở sẵn đúng phần đó; None thì thu gọn, bấm Chi tiết mới hiện đủ. Gọi trước Show…</summary>
        public void Focus(ShowKind section)
        {
            _section = section;
            SetExpanded(section != ShowKind.None);
        }

        public void Hide() => _root.gameObject.SetActive(false);

        static string Bold(string label) => $"<color=#1f2433><b>{label}</b></color>";

        public void ShowMolecule(MoleculeData m)
        {
            // Bản gọn bỏ số σ, π cho vừa một dòng; phần chi tiết vẫn có.
            string count = _compact ? "" : $"{m.Sigma}σ {m.Pi}π · ";
            Open(m.Formula, $"{m.NameVi} · {count}{(m.BondPolarity == BondPolarity.Polar ? "liên kết phân cực" : "liên kết không phân cực")}");
            bool bar = _section != ShowKind.Formula && DeltaChiBar.Fits(m);
            var sb = new StringBuilder();
            sb.AppendLine($"{Bold("Liên kết:")} {m.Sigma} σ, {m.Pi} π");
            sb.AppendLine($"{Bold("Cặp e riêng:")} {m.LonePairs}");
            sb.AppendLine($"{Bold("Hình dạng:")} {m.ShapeVi}");
            if (m.Bonds.Any(b => b.Dative)) sb.AppendLine(Bold("Có liên kết cho–nhận") + " (mũi tên vàng)");
            // CO₂: lời giải thích nằm ngay dưới thanh Δχ; không có thanh thì để ở đây.
            string note = m.Id == "CO2" ? (bar ? null : Co2Note) : m.NoteVi;
            if (!string.IsNullOrEmpty(note)) sb.Append($"<color=#e86f1f><b>{note}</b></color>");
            SetBody(m.Id, sb.ToString().TrimEnd(), bar ? m.MaxDeltaChi : (float?)null, m.Id == "CO2" ? Co2Note : null);
            SetExtra(null, null);
        }

        /// <param name="showCrystal">Null thì không có nút xem tinh thể.</param>
        public void ShowIonic(IonicCompoundData c, MoleculeDatabase db, Action showCrystal)
        {
            Open(c.Formula, $"{c.NameVi} · sơ đồ ion");
            var sb = new StringBuilder();
            sb.AppendLine($"{Bold("Chuyển electron:")} {c.TransferVi}");
            foreach (var ion in c.Ions.Select(p => db.Ions[p.IonId]).Distinct()) sb.AppendLine(ion.EquationVi + LikeNobleGas(ion, " (", ")"));
            sb.AppendLine(Bold("Liên kết ion:") + " lực hút tĩnh điện giữa các ion trái dấu.");
            if (!string.IsNullOrEmpty(c.NoteVi)) sb.Append($"<color=#e86f1f><b>{c.NoteVi}</b></color>");
            SetBody(c.Id, sb.ToString().TrimEnd(), _section != ShowKind.Formula ? c.DeltaChi : (float?)null, null);
            SetExtra(c.Id == "NaCl" && showCrystal != null ? "Xem tinh thể NaCl" : null, showCrystal);
        }

        /// <summary>Thẻ nguyên tử đứng riêng trong bài học, hoặc ion của nó sau khi nhường, nhận electron (ion khác null). Chỉ có dòng đầu.</summary>
        public void ShowElement(Element e, IonData ion)
        {
            var info = Elements.Info(e);
            if (ion != null) Open(ion.Label, ElectronConfig.Of(ion) + LikeNobleGas(ion, "\n", ""));
            else Open(info.Symbol, $"{info.NameVi} · {info.ValenceElectrons} electron hoá trị\n{ElectronConfig.Of(e)}");
            SetExpanded(false);
            _toggle.gameObject.SetActive(false);
            SetExtra(null, null);
        }

        /// <summary>"giống khí hiếm Ne", rỗng nếu ion chưa đạt cấu hình khí hiếm (H⁺).</summary>
        static string LikeNobleGas(IonData ion, string before, string after)
        {
            string gas = ElectronConfig.NobleGas(ion.Shells.Sum());
            return gas == null ? "" : before + "giống khí hiếm " + gas + after;
        }

        public void ShowText(string header, string body, string lewis = null)
        {
            // header dạng "C  <size=60%>...</size>": tách phần tên phụ.
            int i = header.IndexOf("  ", StringComparison.Ordinal);
            Open(i > 0 ? header.Substring(0, i) : header,
                i > 0 ? System.Text.RegularExpressions.Regex.Replace(header.Substring(i), "<[^>]+>", "").Trim() : "");
            // Chế độ Khám phá gửi kí hiệu nguyên tố ở đầu dòng: thêm cấu hình electron theo phân lớp.
            if (Elements.TryParse(_formula.text, out var e)) body = $"<b>Cấu hình electron:</b> {ElectronConfig.Of(e)}\n{body}";
            SetBody(lewis, body, null, null);
            SetExtra(null, null);
        }

        void Open(string formula, string sub)
        {
            _root.gameObject.SetActive(true);
            _toggle.gameObject.SetActive(true);
            _formula.text = formula;
            _sub.text = sub;
        }

        void SetBody(string moleculeId, string details, float? deltaChi, string deltaChiNote)
        {
            _formulas.gameObject.SetActive(_section != ShowKind.DeltaChi);
            _formulas.Show(moleculeId);
            _details.text = details;
            _deltaChi.gameObject.SetActive(deltaChi != null);
            if (deltaChi != null) _deltaChi.Show(deltaChi.Value, deltaChiNote);
        }

        void SetExtra(string label, Action action)
        {
            _extraAction = action;
            _extra.gameObject.SetActive(label != null);
            if (label != null) UIFactory.SetButtonText(_extra, label.ToUpperInvariant());
        }
    }
}
