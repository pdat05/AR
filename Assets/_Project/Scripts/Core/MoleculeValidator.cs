using System;
using System.Collections.Generic;
using System.Linq;

namespace MoleculeAR.Core
{
    public enum ValidationState
    {
        Idle, Valid, Incomplete, WrongStructure, OverBonded, Unsupported
    }

    public sealed class ValidationResult
    {
        public ValidationState State;
        public string MoleculeId;                 // khi Valid hoặc WrongStructure
        public IReadOnlyList<string> Candidates = Array.Empty<string>(); // khi Incomplete
        public Element? OverBondedElement;        // khi OverBonded
        public string HintKey;                    // khóa chuỗi phản hồi
        /// <summary>Nhãn thành phần, ví dụ "H+H+O".</summary>
        public string CompositionLabel;
        /// <summary>Đồ thị đã được kiểm tra (gồm cả nguyên tử ảo của mảnh đã khóa).</summary>
        public MoleculeGraph Graph;

        /// <summary>Khóa so sánh để chống nhấp nháy: cùng khóa nghĩa là cùng kết quả.</summary>
        public string StableKey =>
            State + "|" + MoleculeId + "|" + string.Join(",", Candidates) + "|" + OverBondedElement + "|" + CompositionLabel;

        public override string ToString() => StableKey;
    }

    /// <summary>
    /// Kiểm tra một nhóm theo 6 bước của mục 8.3. Luôn so mẫu trước, chỉ dùng quy tắc octet để gợi ý.
    /// Không phân loại theo Δχ (xem ghi chú HF).
    /// </summary>
    public sealed class MoleculeValidator
    {
        readonly MoleculeDatabase _db;
        readonly List<MoleculeTemplate> _templates;

        public MoleculeValidator(MoleculeDatabase db)
        {
            _db = db;
            _templates = db.Templates;
        }

        public MoleculeDatabase Database => _db;

        public ValidationResult Validate(CardGroup group) => Validate(group.ToGraph());

        public ValidationResult Validate(MoleculeGraph g)
        {
            var label = Signature.CompositionLabel(g.Atoms);
            var result = new ValidationResult { CompositionLabel = label, Graph = g };

            // Bước 1: nhóm có 1 thẻ.
            if (g.Atoms.Count <= 1)
            {
                result.State = ValidationState.Idle;
                result.HintKey = "idle";
                return result;
            }

            var comp = Signature.Composition(g.Atoms);
            var pairs = Signature.Pairs(g.Atoms, g.Edges);
            string compKey = Signature.Key(comp);
            string pairsKey = Signature.Key(pairs);

            // Bước 2: khớp công thức và cặp nối.
            var exact = _templates.FirstOrDefault(t => t.CompositionKey == compKey && t.PairsKey == pairsKey);
            if (exact != null)
            {
                result.State = ValidationState.Valid;
                result.MoleculeId = exact.Id;
                result.HintKey = "valid";
                return result;
            }

            // Bước 3: khớp công thức nhưng cách nối khác.
            var sameFormula = _templates.FirstOrDefault(t => t.CompositionKey == compKey);
            if (sameFormula != null)
            {
                result.State = ValidationState.WrongStructure;
                result.MoleculeId = sameFormula.Id;
                result.HintKey = "wrongStructure";
                return result;
            }

            // Bước 4: vượt số liên kết.
            for (int i = 0; i < g.Atoms.Count; i++)
            {
                var info = Elements.Info(g.Atoms[i]);
                if (info.IsTerminal) continue;
                if (info.MaxBonds > 0 && g.Degree(i) > info.MaxBonds)
                {
                    result.State = ValidationState.OverBonded;
                    result.OverBondedElement = g.Atoms[i];
                    result.HintKey = "overBonded." + g.Atoms[i];
                    return result;
                }
            }

            // Bước 5: là phần con của ít nhất một mẫu.
            var candidates = _templates
                .Where(t => Signature.IsSubset(comp, t.Composition) && Signature.IsSubset(pairs, t.Pairs))
                .Select(t => t.Id)
                .OrderBy(id => id, StringComparer.Ordinal)
                .ToList();
            if (candidates.Count > 0)
            {
                result.State = ValidationState.Incomplete;
                result.Candidates = candidates;
                result.HintKey = "incomplete";
                return result;
            }

            // Bước 6: chưa có trong bài học (không báo sai).
            result.State = ValidationState.Unsupported;
            result.HintKey = "unsupported";
            return result;
        }

        /// <summary>Mô tả ngắn giống cột "Kết quả mong đợi" ở phụ lục C.</summary>
        public string Describe(ValidationResult r)
        {
            switch (r.State)
            {
                case ValidationState.Idle: return r.CompositionLabel + ": Chờ thẻ";
                case ValidationState.Valid: return r.CompositionLabel + ": Đúng: " + _db.FormulaOf(r.MoleculeId);
                case ValidationState.Incomplete:
                    return r.CompositionLabel + ": Chưa đủ: " + string.Join(", ", r.Candidates.Select(_db.FormulaOf));
                case ValidationState.WrongStructure: return r.CompositionLabel + ": Sai cấu trúc (" + _db.FormulaOf(r.MoleculeId) + ")";
                case ValidationState.OverBonded: return r.CompositionLabel + ": Vượt liên kết (" + Elements.Symbol(r.OverBondedElement.Value) + ")";
                default: return r.CompositionLabel + ": Ngoài phạm vi";
            }
        }

        public string Describe(IEnumerable<ValidationResult> results) => string.Join("; ", results.Select(Describe));
    }
}
