using System;
using System.Collections.Generic;
using System.Linq;

namespace MoleculeAR.Core
{
    /// <summary>Màu khung quanh thẻ: không khung, xanh lá (đúng), vàng (chưa đủ thẻ), đỏ (sai).</summary>
    public enum JudgeState { None, Ok, Partial, Wrong }

    /// <summary>
    /// Một nhóm thẻ trên bàn. Nhóm từ hai thẻ (hoặc thẻ đang giữ mảnh đã khóa) điền Result bằng kết quả ĐÃ ổn định,
    /// chưa ổn định thì để null. Thẻ đứng riêng điền Single hoặc MoleculeCard.
    /// </summary>
    public struct JudgeInput
    {
        /// <summary>Khóa ổn định của nhóm (CardGroup.Key), để một nhóm sai chỉ tính lỗi một lần.</summary>
        public string Key;
        public Element? Single;
        /// <summary>Mã phân tử của thẻ phân tử đứng riêng: "NH3", "HF"...</summary>
        public string MoleculeCard;
        public ValidationResult Result;
    }

    public sealed class JudgeResult
    {
        public JudgeState State;
        public string Title, Message;
        /// <summary>Chất nhận ra được, kể cả khi không phải chất cần ghép.</summary>
        public string MoleculeId;
        /// <summary>Thuộc loại tính lỗi: ghép ra nhóm sai. Đặt nhầm một thẻ hay xếp sai vị trí chỉ nhắc.</summary>
        public bool CountsAsError;
    }

    /// <summary>
    /// Một hoạt động AR đang làm: chấm từng nhóm thẻ, đếm bước và lỗi, biết khi nào xong.
    /// Validator chỉ biết nhóm thẻ có phải một chất hay không; lớp này biết bài đang cần chất nào.
    /// </summary>
    public sealed class ActivitySession
    {
        /// <summary>Bốn kiểu xen phủ orbital của bài 12.</summary>
        public static readonly string[] OrbitalMolecules = { "H2", "HF", "Cl2", "N2" };

        readonly MoleculeDatabase _db;
        readonly HashSet<string> _done = new HashSet<string>(StringComparer.Ordinal);
        readonly HashSet<string> _countedErrors = new HashSet<string>(StringComparer.Ordinal);

        public LessonItem Item { get; }
        public int Step { get; private set; }
        public int StepCount { get; }
        public int Errors { get; private set; }
        public bool Completed { get; private set; }
        /// <summary>Đã có đúng thẻ để bấm Nhường e / Nhận e, hoặc để mở tinh thể.</summary>
        public bool Ready { get; private set; }

        public ActivitySession(MoleculeDatabase db, LessonItem item)
        {
            if (item == null || !item.UsesAr) throw new ArgumentException("Mục này không dùng thẻ AR", nameof(item));
            _db = db;
            Item = item;
            StepCount = item.Activity == ActivityKind.Shells ? item.Elements.Count
                : item.Activity == ActivityKind.Orbital ? OrbitalMolecules.Length
                : item.Kind == ItemKind.Build ? item.Targets.Count : 1;
        }

        bool Combines => Item.Kind == ItemKind.Build || Item.Activity == ActivityKind.Assemble;

        /// <summary>Đã ghép xong chất này (bài ghép nhiều chất) hoặc đã xem kiểu orbital này.</summary>
        public bool IsDone(string moleculeId) => _done.Contains(moleculeId);

        /// <summary>Thẻ tiếp theo phải quét trong hoạt động xem lớp electron, null nếu không còn.</summary>
        public Element? NeededElement =>
            Item.Activity == ActivityKind.Shells ? (Step < Item.Elements.Count ? Item.Elements[Step] : (Element?)null)
            : Item.Elements.Count > 0 ? Item.Elements[0] : (Element?)null;

        /// <summary>Chấm mọi nhóm đang thấy, trả kết quả cùng thứ tự. Gọi mỗi chu kỳ.</summary>
        public IReadOnlyList<JudgeResult> Judge(IReadOnlyList<JudgeInput> groups)
        {
            var results = new List<JudgeResult>(groups.Count);
            foreach (var g in groups)
            {
                var r = JudgeOne(g, groups.Count);
                results.Add(r);
                if (r.CountsAsError && !Completed && _countedErrors.Add(g.Key + "|" + g.Result.StableKey)) Errors++;
            }
            Ready = !Completed && (Item.Activity == ActivityKind.Lose || Item.Activity == ActivityKind.Gain || Item.Activity == ActivityKind.Crystal)
                    && results.Any(r => r.State == JudgeState.Ok);
            return results;
        }

        /// <summary>Gọi khi hiệu ứng nhường hoặc nhận electron chạy xong.</summary>
        public void MarkTransferred()
        {
            if (Item.Activity == ActivityKind.Lose || Item.Activity == ActivityKind.Gain) Finish();
        }

        /// <summary>Gọi khi học sinh chạm ion có đủ 6 ion trái dấu gần nhất.</summary>
        public void MarkCrystalCenter()
        {
            if (Item.Activity == ActivityKind.Crystal) Finish();
        }

        void Finish()
        {
            Step = StepCount;
            Completed = true;
            Ready = false;
        }

        JudgeResult JudgeOne(JudgeInput g, int groupCount)
        {
            // Thẻ giữ mảnh đã khóa tuy đứng một mình nhưng đồ thị có nhiều nguyên tử: xét như một nhóm.
            bool isGroup = g.Result != null && g.Result.State != ValidationState.Idle;
            if (!isGroup && g.Single == null && g.MoleculeCard == null) return New(JudgeState.None); // nhóm chưa ổn định
            if (Combines) return isGroup ? JudgeCombination(g.Result) : JudgeLooseCard(g);
            switch (Item.Activity)
            {
                case ActivityKind.Shells: return isGroup ? OneCardOnly() : JudgeShells(g, groupCount);
                case ActivityKind.Lose:
                case ActivityKind.Gain: return isGroup ? OneCardOnly() : JudgeTransfer(g);
                case ActivityKind.Crystal: return JudgeCrystal(g, isGroup);
                default: return JudgeOrbital(g, isGroup);
            }
        }

        // ---------------- Hoạt động một thẻ ----------------

        JudgeResult OneCardOnly() => Wrong("Sai thẻ", NeededElement != null
            ? $"Hoạt động này chỉ dùng thẻ {Name(NeededElement.Value)}. Cất các thẻ khác đi."
            : "Hoạt động này chỉ dùng từng thẻ một.");

        JudgeResult WrongCard(JudgeInput g) => Wrong("Sai thẻ", $"Đây là thẻ {CardName(g)}" +
            (NeededElement != null ? $", cần thẻ {Name(NeededElement.Value)}." : ".") + " Cất thẻ này đi.");

        JudgeResult JudgeShells(JudgeInput g, int groupCount)
        {
            if (g.Single == null) return WrongCard(g);
            var e = g.Single.Value;
            bool seen = Item.Elements.Take(Step).Contains(e);
            if (!seen && NeededElement != e) return WrongCard(g);
            if (!seen)
            {
                // Từng thẻ một: còn thẻ khác trên bàn thì chưa sang bước.
                if (groupCount > 1)
                    return Step > 0 ? New(JudgeState.None, "Cất thẻ trước", $"Cất thẻ {Name(Item.Elements[Step - 1])} rồi xem thẻ {Name(e)}.")
                                    : New(JudgeState.Ok, $"Đúng thẻ {Name(e)}", "Cất các thẻ khác đi.");
                Step++;
                if (Step >= StepCount) Completed = true;
            }
            var info = Elements.Info(e);
            string msg = $"Lớp ngoài cùng có {info.ValenceElectrons} electron hoá trị.";
            if (Completed) msg += $" Đã quét đủ {StepCount} thẻ.";
            else msg += $" Tiếp theo: cất thẻ {Name(e)} rồi đặt thẻ {Name(NeededElement.Value)}.";
            return New(JudgeState.Ok, $"Đúng thẻ {Name(e)}: {string.Join(", ", info.Shells)}", msg);
        }

        JudgeResult JudgeTransfer(JudgeInput g)
        {
            if (g.Single == null || g.Single != NeededElement) return WrongCard(g);
            if (Completed) return New(JudgeState.Ok, "Hoàn thành", Item.Done);
            return New(JudgeState.Ok, "Đúng thẻ " + CardName(g), $"Bấm “{(Item.Activity == ActivityKind.Lose ? "Nhường e" : "Nhận e")}”.");
        }

        // ---------------- Tinh thể và orbital ----------------

        JudgeResult JudgeCrystal(JudgeInput g, bool isGroup)
        {
            if (isGroup && g.Result.State == ValidationState.Valid && g.Result.MoleculeId == "NaCl")
                return New(JudgeState.Ok, "Đúng: NaCl", Completed ? "Trong tinh thể NaCl, mỗi ion được bao quanh bởi 6 ion trái dấu gần nhất."
                    : "Bấm “Mở tinh thể” để xem tinh thể sodium chloride.", "NaCl");
            if (!isGroup && (g.Single == Element.Na || g.Single == Element.Cl)) return New(JudgeState.None, "Chờ ghép", "Đặt thẻ Na sát thẻ Cl.");
            return Wrong("Sai thẻ", "Hoạt động này cần một thẻ Na và một thẻ Cl.");
        }

        JudgeResult JudgeOrbital(JudgeInput g, bool isGroup)
        {
            string id = isGroup ? (g.Result.State == ValidationState.Valid ? g.Result.MoleculeId : null) : g.MoleculeCard;
            if (id != null && OrbitalMolecules.Contains(id))
            {
                if (_done.Add(id)) Step = _done.Count;
                if (Step >= StepCount) Completed = true;
                return New(JudgeState.Ok, "Đúng: " + OrbitalTitle(id), $"{OrbitalText(id)} (Đã xem {Step}/{StepCount} kiểu)", id);
            }
            if (!isGroup && (g.Single == Element.H || g.Single == Element.Cl || g.Single == Element.N))
                return New(JudgeState.None, "Chờ ghép", "Đặt hai thẻ H, thẻ HF, hai thẻ Cl hoặc hai thẻ N sát nhau.");
            return Wrong("Sai thẻ", "Chỉ dùng hai thẻ H, thẻ HF, hai thẻ Cl hoặc hai thẻ N.");
        }

        public static string OrbitalTitle(string moleculeId)
        {
            switch (moleculeId)
            {
                case "H2": return "Xen phủ s – s (H₂)";
                case "HF": return "Xen phủ s – p (HF)";
                case "Cl2": return "Xen phủ p – p (Cl₂)";
                case "N2": return "Xen phủ bên p – p (N₂)";
                default: return null;
            }
        }

        static string OrbitalText(string moleculeId)
        {
            switch (moleculeId)
            {
                case "H2": return "Hai orbital 1s xen phủ một phần: liên kết σ.";
                case "HF": return "Orbital 1s của H xen phủ với orbital 2p của F theo trục liên kết: liên kết σ.";
                case "Cl2": return "Hai orbital 3p xen phủ theo trục liên kết: liên kết σ.";
                default: return "Trục hai orbital p song song, xen phủ bên: liên kết π.";
            }
        }

        // ---------------- Ghép chất ----------------

        IEnumerable<string> Remaining => Item.Targets.Where(t => !_done.Contains(t));

        bool IsPart(Dictionary<Element, int> composition, string target)
        {
            var t = _db.Template(target);
            return t != null && Signature.IsSubset(composition, t.Composition);
        }

        JudgeResult JudgeLooseCard(JudgeInput g)
        {
            // NH₄⁺ ghép bằng thẻ phân tử NH₃ và thẻ H⁺, nên thẻ NH₃ cũng là thẻ dùng được.
            bool usable = g.Single != null
                ? Item.Targets.Any(t => IsPart(new Dictionary<Element, int> { [g.Single.Value] = 1 }, t))
                : g.MoleculeCard == "NH3" && Item.Targets.Contains("NH4");
            return usable
                ? New(JudgeState.None, "Chờ ghép", "Đưa các thẻ lại gần nhau để ghép.")
                : Wrong("Sai thẻ", $"Không dùng thẻ {CardName(g)} ở hoạt động này. Cất thẻ này đi.");
        }

        JudgeResult JudgeCombination(ValidationResult r)
        {
            if (r.State == ValidationState.Valid && Item.Targets.Contains(r.MoleculeId))
            {
                if (_done.Add(r.MoleculeId)) Step = _done.Count;
                if (Step >= StepCount) Completed = true;
                string name = _db.FormulaOf(r.MoleculeId);
                string msg = Item.Kind == ItemKind.Activity ? Item.Done
                    : !Completed ? $"Đã ghép {name}. Tách các thẻ ra rồi ghép chất tiếp theo."
                    : Errors == 0 ? "Đã ghép đủ các chất, không lần nào sai." : $"Đã ghép đủ, có {Errors} lần ghép sai.";
                return New(JudgeState.Ok, "Đúng: " + name, msg, r.MoleculeId);
            }
            if (r.State == ValidationState.WrongStructure && Item.Targets.Contains(r.MoleculeId))
                return Wrong("Sai cách xếp", $"Đủ thẻ của {_db.FormulaOf(r.MoleculeId)} nhưng xếp chưa đúng. {CenterHint(r.MoleculeId)}".TrimEnd());

            // Xét "một phần của chất cần ghép" trước "sai chất": CO là bước giữa khi ghép CO₂, H₂ khi ghép H₂O.
            if (r.Graph != null)
            {
                var comp = Signature.Composition(r.Graph.Atoms);
                var parts = Remaining.Where(t => IsPart(comp, t)).ToList();
                if (parts.Count > 0)
                {
                    string hint = parts.Count == 1 ? CenterHint(parts[0]) : "";
                    return New(JudgeState.Partial, "Chưa đủ", ("Đây là một phần của chất cần ghép. Thêm thẻ còn thiếu. " + hint).TrimEnd(),
                        r.State == ValidationState.Valid ? r.MoleculeId : null);
                }
            }
            return r.State == ValidationState.Valid
                ? Wrong("Sai chất", $"Các thẻ này tạo thành {_db.FormulaOf(r.MoleculeId)}, không phải chất cần ghép.", true, r.MoleculeId)
                : Wrong("Sai", "Các thẻ này không tạo được chất cần ghép.", true);
        }

        /// <summary>"Đặt thẻ O ở giữa." Chuỗi rỗng nếu chất chỉ có hai nguyên tử.</summary>
        public string CenterHint(string moleculeId)
        {
            var c = _db.Ionic(moleculeId);
            if (c != null) return c.Ions.Count > 2 ? $"Đặt thẻ {Name(_db.Ions[c.Ions[0].IonId].El)} ở giữa." : "";
            var m = _db.Molecule(moleculeId);
            if (m == null) return "";
            var centers = Enumerable.Range(0, m.Atoms.Count).Where(i => m.Bonds.Count(b => b.A == i || b.B == i) > 1).ToList();
            if (centers.Count == 0) return "";
            string el = Name(m.Atoms[centers[0]].El);
            return centers.Count == 1 ? $"Đặt thẻ {el} ở giữa." : $"Đặt hai thẻ {el} cạnh nhau, chia đều thẻ H cho mỗi thẻ {el}.";
        }

        // ---------------- Tiện ích ----------------

        static string Name(Element e) => Elements.Symbol(e);
        string CardName(JudgeInput g) => g.Single != null ? Name(g.Single.Value) : _db.FormulaOf(g.MoleculeCard);

        static JudgeResult New(JudgeState s, string title = null, string message = null, string moleculeId = null) =>
            new JudgeResult { State = s, Title = title, Message = message, MoleculeId = moleculeId };

        static JudgeResult Wrong(string title, string message, bool counts = false, string moleculeId = null) =>
            new JudgeResult { State = JudgeState.Wrong, Title = title, Message = message, CountsAsError = counts, MoleculeId = moleculeId };
    }
}
