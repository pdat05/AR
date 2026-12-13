using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace MoleculeAR.Core
{
    /// <summary>
    /// Kiểm tra dữ liệu chạy trong Editor và trong unit test (mục 5.4):
    /// octet từng nguyên tử, tổng electron hóa trị, σ, π, số cặp riêng, điện tích, độ dài liên kết.
    /// </summary>
    public static class DataChecker
    {
        public static List<string> Check(MoleculeDatabase db)
        {
            var errors = new List<string>();
            foreach (var id in db.MoleculeOrder) errors.AddRange(CheckMolecule(db.Molecules[id]));
            foreach (var c in db.IonicCompounds.Values) errors.AddRange(CheckIonic(db, c));
            errors.AddRange(CheckHBonds(db));
            errors.AddRange(CheckQuiz(db));
            return errors;
        }

        public static List<string> CheckMolecule(MoleculeData m)
        {
            var e = new List<string>();
            string p = m.Id + ": ";
            int n = m.Atoms.Count;
            if (n == 0) { e.Add(p + "không có nguyên tử"); return e; }

            foreach (var b in m.Bonds)
            {
                if (b.A < 0 || b.A >= n || b.B < 0 || b.B >= n || b.A == b.B) { e.Add(p + $"liên kết {b.A}-{b.B} sai chỉ số"); return e; }
                if (b.Order < 1 || b.Order > 3) e.Add(p + $"bậc liên kết {b.Order} không hợp lệ");
                if (b.Dative && b.Donor != b.A && b.Donor != b.B) e.Add(p + $"liên kết cho–nhận {b.A}-{b.B} thiếu nguyên tử cho");
                float len = Vector3.Distance(m.Atoms[b.A].Pos, m.Atoms[b.B].Pos);
                if (len < 0.6f || len > 2.2f) e.Add(p + $"độ dài liên kết {b.A}-{b.B} = {len:0.000} Å bất thường");
            }

            // Octet từng nguyên tử: 2 × tổng bậc + 2 × cặp riêng.
            for (int i = 0; i < n; i++)
            {
                var a = m.Atoms[i];
                int orders = m.Bonds.Where(b => b.A == i || b.B == i).Sum(b => b.Order);
                int electrons = 2 * orders + 2 * a.LonePairs;
                int target = Elements.Info(a.El).OctetTarget;
                if (electrons != target) e.Add(p + $"nguyên tử {i} ({Elements.Symbol(a.El)}) có {electrons} electron, cần {target}");
            }

            // Tổng electron hóa trị (H⁺ có 0) = electron trong liên kết + cặp riêng.
            int valence = m.Atoms.Sum(a => Elements.Info(a.El).ValenceElectrons);
            int counted = 2 * m.Bonds.Sum(b => b.Order) + 2 * m.Atoms.Sum(a => a.LonePairs);
            if (valence != counted) e.Add(p + $"tổng electron hóa trị {valence} khác {counted}");

            int sigma = m.Bonds.Count;
            int pi = m.Bonds.Sum(b => b.Order - 1);
            int lone = m.Atoms.Sum(a => a.LonePairs);
            if (sigma != m.Sigma) e.Add(p + $"σ ghi {m.Sigma}, tính được {sigma}");
            if (pi != m.Pi) e.Add(p + $"π ghi {m.Pi}, tính được {pi}");
            if (lone != m.LonePairs) e.Add(p + $"cặp riêng ghi {m.LonePairs}, tính được {lone}");

            int charge = m.Atoms.Count(a => a.El == Element.HPlus);
            if (charge != m.Charge) e.Add(p + $"điện tích ghi {m.Charge}, tính theo H⁺ được {charge}");
            if (m.Charge != 0 && !m.Bonds.Any(b => b.Dative)) e.Add(p + "ion có H⁺ nhưng không có liên kết cho–nhận");

            // Đồ thị liên thông.
            var seen = new HashSet<int> { 0 };
            var stack = new Stack<int>(new[] { 0 });
            while (stack.Count > 0)
            {
                int u = stack.Pop();
                foreach (var b in m.Bonds)
                {
                    int v = b.A == u ? b.B : b.B == u ? b.A : -1;
                    if (v >= 0 && seen.Add(v)) stack.Push(v);
                }
            }
            if (seen.Count != n) e.Add(p + "các nguyên tử không liên thông");
            if (string.IsNullOrEmpty(m.Formula) || string.IsNullOrEmpty(m.NameVi) || string.IsNullOrEmpty(m.ShapeVi))
                e.Add(p + "thiếu công thức, tên hoặc hình dạng");
            return e;
        }

        static IEnumerable<string> CheckIonic(MoleculeDatabase db, IonicCompoundData c)
        {
            string p = c.Id + ": ";
            int charge = c.Ions.Sum(i => db.Ions[i.IonId].Charge);
            if (charge != 0) yield return p + $"tổng điện tích {charge} khác 0";
            foreach (var t in c.Transfers)
            {
                if (t.From < 0 || t.From >= c.Ions.Count || t.To < 0 || t.To >= c.Ions.Count)
                { yield return p + "chuyển electron sai chỉ số"; continue; }
                if (db.Ions[c.Ions[t.From].IonId].Charge <= 0) yield return p + "nguyên tử nhường electron phải là cation";
            }
            // Mỗi cation nhường đúng số electron bằng điện tích; mỗi anion nhận đúng bằng |điện tích|.
            for (int i = 0; i < c.Ions.Count; i++)
            {
                var ion = db.Ions[c.Ions[i].IonId];
                int given = c.Transfers.Where(t => t.From == i).Sum(t => t.Electrons);
                int taken = c.Transfers.Where(t => t.To == i).Sum(t => t.Electrons);
                if (ion.Charge > 0 && given != ion.Charge) yield return p + $"{ion.Label} nhường {given} electron, cần {ion.Charge}";
                if (ion.Charge < 0 && taken != -ion.Charge) yield return p + $"{ion.Label} nhận {taken} electron, cần {-ion.Charge}";
            }
            // Khoảng cách giữa hai ion nối nhau bằng tổng bán kính.
            foreach (var l in c.Links)
            {
                var a = c.Ions[l.A]; var b = c.Ions[l.B];
                float expect = db.Ions[a.IonId].Radius + db.Ions[b.IonId].Radius;
                float got = Math.Abs(a.X - b.X);
                if (Math.Abs(expect - got) > 0.02f) yield return p + $"khoảng cách {a.IonId}–{b.IonId} = {got:0.000}, cần {expect:0.000}";
            }
        }

        static IEnumerable<string> CheckHBonds(MoleculeDatabase db)
        {
            foreach (var card in db.MoleculeCards)
                if (db.Molecule(card.MoleculeId) == null) yield return $"{card.CardId}: không có phân tử {card.MoleculeId}";
            foreach (var hb in db.HBondPairs)
            {
                string p = hb.Id + ": ";
                if (db.Molecule(hb.MoleculeA) == null || db.Molecule(hb.MoleculeB) == null) { yield return p + "thiếu phân tử"; continue; }
                if (!hb.HasBond) continue;
                var donor = db.Molecule(hb.DonorMolecule);
                var acceptor = db.Molecule(hb.AcceptorMolecule);
                if (donor == null || acceptor == null) { yield return p + "thiếu phân tử cho hoặc nhận"; continue; }
                if (hb.DonorH < 0 || hb.DonorH >= donor.Atoms.Count || donor.Atoms[hb.DonorH].El != Element.H) yield return p + "H cho không phải H";
                else
                {
                    var heavy = donor.Bonds.Where(b => b.A == hb.DonorH || b.B == hb.DonorH)
                        .Select(b => donor.Atoms[b.A == hb.DonorH ? b.B : b.A].El).FirstOrDefault();
                    if (heavy != Element.N && heavy != Element.O && heavy != Element.F) yield return p + "H cho phải gắn với N, O hoặc F";
                }
                if (hb.AcceptorAtom < 0 || hb.AcceptorAtom >= acceptor.Atoms.Count) { yield return p + "nguyên tử nhận sai chỉ số"; continue; }
                var acc = acceptor.Atoms[hb.AcceptorAtom];
                if (acc.LonePairs == 0 || (acc.El != Element.N && acc.El != Element.O && acc.El != Element.F))
                    yield return p + "nguyên tử nhận phải là N, O, F có cặp electron riêng";
            }
        }

        static IEnumerable<string> CheckQuiz(MoleculeDatabase db)
        {
            var known = new HashSet<string>(db.Templates.Select(t => t.Id).Concat(db.HBondPairs.Select(h => h.Id)));
            foreach (var t in db.Tasks)
            {
                foreach (var id in t.AcceptedIds)
                    if (!known.Contains(id)) yield return $"{t.TaskId}: đáp án {id} không có trong dữ liệu";
                if (t.HintsVi.Count != 3) yield return $"{t.TaskId}: cần đủ 3 mức gợi ý";
            }
            foreach (var q in db.Questions)
                if (q.Answer < 0 || q.Answer >= q.Options.Count) yield return $"{q.Id}: đáp án ngoài phạm vi";
        }

        /// <summary>Kiểm tra lessons.json: mã không trùng, đáp án trong phạm vi, chất và hình có thật.</summary>
        public static List<string> CheckLessons(LessonBook book, MoleculeDatabase db)
        {
            var e = new List<string>();
            var known = new HashSet<string>(db.Templates.Select(t => t.Id));
            foreach (var g in book.Nodes.GroupBy(n => n.Id)) if (g.Count() > 1) e.Add($"trùng mã phần {g.Key}");
            foreach (var g in book.Items.Where(i => i.Id != null).GroupBy(i => i.Id)) if (g.Count() > 1) e.Add($"trùng mã câu {g.Key}");
            foreach (var u in book.Units)
            {
                if (u.Goals.Count == 0 || u.Summary.Count == 0 || string.IsNullOrEmpty(u.IntroQuestion)) e.Add($"{u.Id}: thiếu mục tiêu, câu mở đầu hoặc tổng kết");
                foreach (var n in u.Nodes)
                {
                    if (n.Kind == NodeKind.Section && n.Items.Count == 0) e.Add($"{n.Id}: không có mục nào");
                    for (int k = 0; k < n.Items.Count; k++) CheckItem(n.Items[k], n.Items[k].Id ?? $"{n.Id}[{k}]", known, e);
                }
            }
            return e;
        }

        static void CheckItem(LessonItem i, string p, HashSet<string> known, List<string> e)
        {
            if (i.Figure != null && !LessonBook.FigureIds.Contains(i.Figure)) e.Add($"{p}: không có hình {i.Figure}");
            foreach (var t in i.Targets) if (!known.Contains(t)) e.Add($"{p}: chất {t} không có trong dữ liệu");
            switch (i.Kind)
            {
                case ItemKind.Read:
                    if (string.IsNullOrEmpty(i.Title) || (i.Paragraphs.Count == 0 && i.Definition == null)) e.Add($"{p}: đoạn đọc thiếu nội dung");
                    break;
                case ItemKind.Question:
                    if (i.Id == null) e.Add($"{p}: câu hỏi thiếu mã");
                    if (i.Options.Count < 2 || i.Answer < 0 || i.Answer >= i.Options.Count) e.Add($"{p}: đáp án ngoài phạm vi");
                    if (string.IsNullOrEmpty(i.Explanation)) e.Add($"{p}: thiếu giải thích");
                    break;
                case ItemKind.Classify:
                    if (i.Id == null || i.Rows.Count == 0) e.Add($"{p}: câu phân loại thiếu mã hoặc dòng");
                    foreach (var r in i.Rows) if (r.Answer < 0 || r.Answer >= i.Categories.Count) e.Add($"{p}: dòng {r.Label} có đáp án ngoài phạm vi");
                    break;
                case ItemKind.Build:
                    if (i.Id == null || i.Targets.Count == 0) e.Add($"{p}: bài ghép thiếu mã hoặc chất cần ghép");
                    break;
                case ItemKind.Activity:
                    if (i.Activity == ActivityKind.Assemble && i.Targets.Count != 1) e.Add($"{p}: cần đúng một chất");
                    if (i.Activity == ActivityKind.Shells && i.Elements.Count == 0) e.Add($"{p}: thiếu thẻ cần quét");
                    if ((i.Activity == ActivityKind.Lose || i.Activity == ActivityKind.Gain) && (i.Elements.Count != 1 || i.Electrons < 1))
                        e.Add($"{p}: cần một nguyên tố và số electron");
                    break;
            }
        }
    }
}
