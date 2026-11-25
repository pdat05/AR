using System.Collections.Generic;
using System.Linq;

namespace MoleculeAR.Core
{
    /// <summary>Câu phản hồi tiếng Việt cho từng trạng thái (mục 8.3, 8.6).</summary>
    public static class FeedbackText
    {
        public const string LostCard = "Đưa thẻ trở lại khung hình";
        public const string Unsupported = "Tổ hợp này chưa có trong bài học.";
        public const string WaitCards = "Đưa các thẻ lại gần nhau để ghép.";

        public static string Title(ValidationState s)
        {
            switch (s)
            {
                case ValidationState.Valid: return "Đúng";
                case ValidationState.Incomplete: return "Chưa đủ";
                case ValidationState.WrongStructure: return "Sai cấu trúc";
                case ValidationState.OverBonded: return "Sai";
                case ValidationState.Unsupported: return "Ngoài phạm vi";
                default: return "Chờ thẻ";
            }
        }

        public static string BondSymbol(int order) => order == 3 ? "≡" : order == 2 ? "=" : "–";

        static string OrderName(int order) => order == 3 ? "ba" : order == 2 ? "đôi" : "đơn";

        public static string Message(ValidationResult r, MoleculeDatabase db)
        {
            switch (r.State)
            {
                case ValidationState.Valid: return ValidMessage(r.MoleculeId, db);
                case ValidationState.Incomplete: return IncompleteMessage(r, db);
                case ValidationState.WrongStructure: return WrongStructureMessage(r.MoleculeId, db);
                case ValidationState.OverBonded: return OverBondedMessage(r.OverBondedElement ?? Element.C, db);
                case ValidationState.Unsupported: return Unsupported;
                default: return WaitCards;
            }
        }

        /// <summary>"Đã tạo H₂O: 2 liên kết đơn O–H."</summary>
        public static string ValidMessage(string id, MoleculeDatabase db)
        {
            var m = db.Molecule(id);
            if (m != null)
            {
                var parts = m.Bonds
                    .GroupBy(b => (b.Order, Pair: PairLabel(m.Atoms[b.A].El, m.Atoms[b.B].El, b.Order)))
                    .Select(g => $"{g.Count()} liên kết {OrderName(g.Key.Order)} {g.Key.Pair}")
                    .ToList();
                string dative = m.Bonds.Any(b => b.Dative) ? ", có liên kết cho–nhận" : "";
                return $"Đã tạo {m.Formula}: {string.Join(", ", parts)}{dative}.";
            }
            var c = db.Ionic(id);
            if (c != null) return $"Đã tạo {c.Formula} (sơ đồ ion): {c.TransferVi}.";
            return "Đã tạo " + db.FormulaOf(id) + ".";
        }

        static string PairLabel(Element a, Element b, int order)
        {
            // Nguyên tử ít đầu mút hơn đứng trước: "O–H", "C=O", "C≡C".
            if (Elements.IsTerminal(a) && !Elements.IsTerminal(b)) { var t = a; a = b; b = t; }
            return Elements.Symbol(a) + BondSymbol(order) + Elements.Symbol(b);
        }

        /// <summary>"O mới có 7/8 electron, cần thêm 1 liên kết." hoặc gợi ý thẻ còn thiếu.</summary>
        public static string IncompleteMessage(ValidationResult r, MoleculeDatabase db)
        {
            var g = r.Graph;
            string octet = null;
            if (g != null && !g.Atoms.Any(a => Elements.Info(a).IsMetal))
            {
                for (int i = 0; i < g.Atoms.Count && octet == null; i++)
                {
                    var info = Elements.Info(g.Atoms[i]);
                    if (info.IsTerminal) continue;
                    // Với cạnh đơn: mỗi cạnh góp thêm 1 electron dùng chung.
                    int have = info.ValenceElectrons + g.Degree(i);
                    if (have < info.OctetTarget)
                        octet = $"{info.Symbol} mới có {have}/{info.OctetTarget} electron, cần thêm {info.OctetTarget - have} liên kết.";
                }
            }

            string missing = null;
            if (g != null && r.Candidates.Count > 0)
            {
                var comp = Signature.Composition(g.Atoms);
                var best = r.Candidates.Select(db.Template).Where(t => t != null).OrderBy(t => t.AtomCount).FirstOrDefault();
                if (best != null)
                {
                    var need = best.Composition
                        .Select(kv => (kv.Key, Count: kv.Value - (comp.TryGetValue(kv.Key, out var c) ? c : 0)))
                        .Where(x => x.Count > 0)
                        .Select(x => $"{x.Count} {Elements.Symbol(x.Key)}");
                    missing = $"Thêm {string.Join(", ", need)} để có {best.Formula}.";
                }
            }

            var all = string.Join(", ", r.Candidates.Select(db.FormulaOf));
            return string.Join(" ", new[] { octet, missing, all.Length > 0 ? $"Có thể thành: {all}." : null }.Where(s => s != null));
        }

        /// <summary>"Đủ nguyên tử của CO₂ nhưng sai thứ tự, C phải ở giữa."</summary>
        public static string WrongStructureMessage(string id, MoleculeDatabase db)
        {
            var m = db.Molecule(id);
            int c = m?.CentralAtomIndex ?? -1;
            if (m != null && c >= 0)
                return $"Đủ nguyên tử của {m.Formula} nhưng sai thứ tự, {Elements.Symbol(m.Atoms[c].El)} phải ở giữa.";
            var ionic = db.Ionic(id);
            if (ionic != null && ionic.Ions.Count == 3)
                return $"Đủ thẻ của {ionic.Formula} nhưng sai thứ tự, {db.Ions[ionic.Ions[0].IonId].Label} phải ở giữa.";
            return $"Đủ nguyên tử của {db.FormulaOf(id)} nhưng nối sai.";
        }

        /// <summary>"N chỉ tạo 3 liên kết. Muốn có NH₄⁺, hãy dùng thẻ H⁺."</summary>
        public static string OverBondedMessage(Element e, MoleculeDatabase db)
        {
            switch (e)
            {
                case Element.N: return $"N chỉ tạo 3 liên kết. Muốn có {db.FormulaOf("NH4")}, hãy dùng thẻ H⁺.";
                case Element.O: return $"O chỉ tạo 2 liên kết. Muốn có {db.FormulaOf("H3O")}, hãy dùng thẻ H⁺.";
                case Element.C: return "C chỉ tạo 4 liên kết.";
                case Element.Mg: return "Mg chỉ nhường 2 electron, chỉ ghép được với 2 thẻ.";
                default: return $"{Elements.Symbol(e)} có quá nhiều liên kết.";
            }
        }

        /// <summary>Lớp electron và số electron còn thiếu cho chế độ Khám phá.</summary>
        public static string ExploreMessage(Element e)
        {
            var info = Elements.Info(e);
            if (e == Element.HPlus) return "H⁺ không còn electron. Nó nhận một cặp electron để tạo liên kết cho–nhận.";
            string shells = string.Join(", ", info.Shells);
            if (info.IsMetal)
                return $"{info.Symbol}: lớp electron {shells}. Có {info.ValenceElectrons} electron hóa trị, dễ nhường {info.ValenceElectrons} electron để đạt cấu hình bền.";
            int missing = info.OctetTarget - info.ValenceElectrons;
            string target = info.OctetTarget == 2 ? "2 electron như He" : "8 electron";
            return $"{info.Symbol}: lớp electron {shells}. Có {info.ValenceElectrons} electron hóa trị, cần thêm {missing} electron để đạt {target}.";
        }

        public static IEnumerable<string> All(MoleculeDatabase db)
        {
            foreach (var id in db.MoleculeOrder) yield return ValidMessage(id, db);
        }
    }
}
