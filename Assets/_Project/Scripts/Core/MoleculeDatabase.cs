using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using static MoleculeAR.Core.MiniJson;

namespace MoleculeAR.Core
{
    /// <summary>
    /// Mẫu dùng cho bộ kiểm tra: thành phần nguyên tố và tập cặp nối (mục 8.3).
    /// </summary>
    public sealed class MoleculeTemplate
    {
        public string Id;
        public string Formula;
        public string NameVi;
        public bool IsIonic;
        public int AtomCount;
        public Dictionary<Element, int> Composition = new Dictionary<Element, int>();
        public Dictionary<string, int> Pairs = new Dictionary<string, int>(StringComparer.Ordinal);
        public string CompositionKey;
        public string PairsKey;

        public static MoleculeTemplate FromGraph(string id, string formula, string nameVi, bool ionic, IList<Element> atoms, IEnumerable<(int A, int B)> edges)
        {
            var t = new MoleculeTemplate { Id = id, Formula = formula, NameVi = nameVi, IsIonic = ionic, AtomCount = atoms.Count };
            t.Composition = Signature.Composition(atoms);
            t.Pairs = Signature.Pairs(atoms, edges);
            t.CompositionKey = Signature.Key(t.Composition);
            t.PairsKey = Signature.Key(t.Pairs);
            return t;
        }
    }

    /// <summary>Hàm tính chữ ký thành phần và cặp nối.</summary>
    public static class Signature
    {
        public static Dictionary<Element, int> Composition(IEnumerable<Element> atoms)
        {
            var d = new Dictionary<Element, int>();
            foreach (var a in atoms) d[a] = d.TryGetValue(a, out var c) ? c + 1 : 1;
            return d;
        }

        public static Dictionary<string, int> Pairs(IList<Element> atoms, IEnumerable<(int A, int B)> edges)
        {
            var d = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var e in edges)
            {
                var k = Elements.PairKey(atoms[e.A], atoms[e.B]);
                d[k] = d.TryGetValue(k, out var c) ? c + 1 : 1;
            }
            return d;
        }

        public static string Key<T>(Dictionary<T, int> d) =>
            string.Join(",", d.OrderBy(kv => kv.Key.ToString(), StringComparer.Ordinal).Select(kv => kv.Key + ":" + kv.Value));

        public static bool IsSubset<T>(Dictionary<T, int> small, Dictionary<T, int> big)
        {
            foreach (var kv in small)
                if (!big.TryGetValue(kv.Key, out var c) || c < kv.Value) return false;
            return true;
        }

        /// <summary>Nhãn thành phần như phụ lục C: ký hiệu sắp xếp theo thứ tự chữ, nối bằng "+", ví dụ "C+H+H+H+H".</summary>
        public static string CompositionLabel(IEnumerable<Element> atoms) =>
            string.Join("+", atoms.Select(Elements.Symbol).OrderBy(s => s, StringComparer.Ordinal));
    }

    /// <summary>Toàn bộ dữ liệu Hóa học của app, đọc từ Resources/Data/*.json.</summary>
    public sealed class MoleculeDatabase
    {
        public readonly Dictionary<string, MoleculeData> Molecules = new Dictionary<string, MoleculeData>(StringComparer.Ordinal);
        public readonly Dictionary<string, IonData> Ions = new Dictionary<string, IonData>(StringComparer.Ordinal);
        public readonly Dictionary<string, IonicCompoundData> IonicCompounds = new Dictionary<string, IonicCompoundData>(StringComparer.Ordinal);
        public CrystalData Crystal = new CrystalData();
        public readonly List<MoleculeCardData> MoleculeCards = new List<MoleculeCardData>();
        public readonly List<HBondPairData> HBondPairs = new List<HBondPairData>();
        public readonly List<QuizTaskData> Tasks = new List<QuizTaskData>();
        public readonly List<QuizQuestionData> Questions = new List<QuizQuestionData>();
        public readonly List<LessonData> Lessons = new List<LessonData>();
        public readonly List<MoleculeTemplate> Templates = new List<MoleculeTemplate>();

        /// <summary>Thứ tự nhập trong molecules.json.</summary>
        public readonly List<string> MoleculeOrder = new List<string>();

        public static MoleculeDatabase Load(string moleculesJson, string ionicJson = null, string hbondsJson = null, string quizJson = null)
        {
            var db = new MoleculeDatabase();
            db.ParseMolecules(moleculesJson);
            if (ionicJson != null) db.ParseIonic(ionicJson);
            if (hbondsJson != null) db.ParseHBonds(hbondsJson);
            if (quizJson != null) db.ParseQuiz(quizJson);
            db.BuildTemplates();
            return db;
        }

        // ---------------- Truy vấn ----------------

        public MoleculeData Molecule(string id) => id != null && Molecules.TryGetValue(id, out var m) ? m : null;
        public IonicCompoundData Ionic(string id) => id != null && IonicCompounds.TryGetValue(id, out var m) ? m : null;
        public MoleculeTemplate Template(string id) => Templates.FirstOrDefault(t => t.Id == id);

        /// <summary>Công thức hiển thị cho mã chất bất kỳ (phân tử, hợp chất ion, cặp liên kết hydrogen).</summary>
        public string FormulaOf(string id)
        {
            if (Molecules.TryGetValue(id, out var m)) return m.Formula;
            if (IonicCompounds.TryGetValue(id, out var c)) return c.Formula;
            var hb = HBondPairs.FirstOrDefault(p => p.Id == id);
            if (hb != null) return FormulaOf(hb.MoleculeA) + " – " + FormulaOf(hb.MoleculeB);
            return id;
        }

        public string NameOf(string id)
        {
            if (Molecules.TryGetValue(id, out var m)) return m.NameVi;
            if (IonicCompounds.TryGetValue(id, out var c)) return c.NameVi;
            return id;
        }

        public string MoleculeIdForCard(string cardId) => MoleculeCards.FirstOrDefault(c => c.CardId == cardId)?.MoleculeId;

        public HBondPairData FindHBondPair(string moleculeA, string moleculeB) =>
            HBondPairs.FirstOrDefault(p => (p.MoleculeA == moleculeA && p.MoleculeB == moleculeB) ||
                                           (p.MoleculeA == moleculeB && p.MoleculeB == moleculeA));

        public QuizTaskData Task(string id) => Tasks.FirstOrDefault(t => t.TaskId == id);

        // ---------------- Đọc JSON ----------------

        void ParseMolecules(string json)
        {
            var root = Obj(Parse(json));
            foreach (var item in Arr(root?["molecules"]))
            {
                var d = Obj(item);
                var m = new MoleculeData
                {
                    Id = Str(d, "id"),
                    Code = Str(d, "code"),
                    Formula = Str(d, "formula"),
                    NameVi = Str(d, "nameVi"),
                    Kind = ParseKind(Str(d, "kind", "covalent")),
                    ChapterLesson = Str(d, "chapterLesson", "covalent"),
                    Sigma = Int(d, "sigma"),
                    Pi = Int(d, "pi"),
                    LonePairs = Int(d, "lonePairs"),
                    BondPolarity = Str(d, "bondPolarity") == "polar" ? BondPolarity.Polar : BondPolarity.Nonpolar,
                    ShapeVi = Str(d, "shapeVi"),
                    LewisSprite = Str(d, "lewisSprite"),
                    Charge = Int(d, "charge"),
                    NeedsAssemblyLock = Bool(d, "needsAssemblyLock"),
                    NoteVi = Str(d, "noteVi"),
                };
                foreach (var a in Arr(d["atoms"]))
                {
                    var ad = Obj(a);
                    var p = FloatArray(ad["pos"]);
                    m.Atoms.Add(new AtomData { El = Elements.Parse(Str(ad, "el")), Pos = new Vector3(p[0], p[1], p[2]), LonePairs = Int(ad, "lonePairs") });
                }
                foreach (var b in Arr(d["bonds"]))
                {
                    var bd = Obj(b);
                    m.Bonds.Add(new BondData { A = Int(bd, "a"), B = Int(bd, "b"), Order = Int(bd, "order", 1), Dative = Bool(bd, "dative"), Donor = Int(bd, "donor", -1) });
                }
                if (Molecules.ContainsKey(m.Id)) throw new FormatException("Trùng mã phân tử: " + m.Id);
                Molecules[m.Id] = m;
                MoleculeOrder.Add(m.Id);
            }
        }

        static MoleculeKind ParseKind(string s)
        {
            switch (s)
            {
                case "covalent": return MoleculeKind.Covalent;
                case "ionicUnit": return MoleculeKind.IonicUnit;
                case "moleculeCard": return MoleculeKind.MoleculeCard;
                default: throw new FormatException("kind không hợp lệ: " + s);
            }
        }

        void ParseIonic(string json)
        {
            var root = Obj(Parse(json));
            foreach (var item in Arr(root["ions"]))
            {
                var d = Obj(item);
                var ion = new IonData
                {
                    Id = Str(d, "id"), Label = Str(d, "label"), El = Elements.Parse(Str(d, "el")),
                    Charge = Int(d, "charge"), Radius = Float(d, "radius"), EquationVi = Str(d, "equationVi"),
                };
                var shells = Arr(d.TryGetValue("shells", out var sh) ? sh : null);
                ion.Shells = shells.Select(x => (int)(double)x).ToArray();
                Ions[ion.Id] = ion;
            }
            foreach (var item in Arr(root["compounds"]))
            {
                var d = Obj(item);
                var c = new IonicCompoundData
                {
                    Id = Str(d, "id"), Code = Str(d, "code"), Formula = Str(d, "formula"), NameVi = Str(d, "nameVi"),
                    TransferVi = Str(d, "transferVi"), DeltaChi = Float(d, "deltaChi"), NoteVi = Str(d, "noteVi"),
                };
                foreach (var ip in Arr(d["ions"]))
                {
                    var pd = Obj(ip);
                    var ionId = Str(pd, "ion");
                    if (!Ions.ContainsKey(ionId)) throw new FormatException($"{c.Id}: không có ion {ionId}");
                    c.Ions.Add(new IonPlacement { IonId = ionId, X = Float(pd, "x") });
                }
                foreach (var l in Arr(d["links"]))
                {
                    var pair = FloatArray(l);
                    c.Links.Add(((int)pair[0], (int)pair[1]));
                }
                foreach (var t in Arr(d["transfers"]))
                {
                    var td = Obj(t);
                    c.Transfers.Add(new ElectronTransfer { From = Int(td, "from"), To = Int(td, "to"), Electrons = Int(td, "electrons") });
                }
                IonicCompounds[c.Id] = c;
            }
            if (root.TryGetValue("crystal", out var cr) && cr is Dictionary<string, object> cd)
            {
                Crystal = new CrystalData
                {
                    Id = Str(cd, "id", "CR-01"), Step = Float(cd, "step", 2.82f), HalfExtent = Int(cd, "halfExtent", 1),
                    EvenIon = Str(cd, "evenIon", "Cl-"), OddIon = Str(cd, "oddIon", "Na+"),
                };
            }
        }

        void ParseHBonds(string json)
        {
            var root = Obj(Parse(json));
            foreach (var item in Arr(root["moleculeCards"]))
            {
                var d = Obj(item);
                MoleculeCards.Add(new MoleculeCardData { CardId = Str(d, "cardId"), MoleculeId = Str(d, "moleculeId") });
            }
            foreach (var item in Arr(root["pairs"]))
            {
                var d = Obj(item);
                HBondPairs.Add(new HBondPairData
                {
                    Id = Str(d, "id"), MoleculeA = Str(d, "a"), MoleculeB = Str(d, "b"), HasBond = Bool(d, "hasBond"),
                    DonorMolecule = Str(d, "donorMolecule"), DonorH = Int(d, "donorH", -1), DonorHeavy = Int(d, "donorHeavy", -1),
                    AcceptorMolecule = Str(d, "acceptorMolecule"), AcceptorAtom = Int(d, "acceptorAtom", -1),
                    ExplanationVi = Str(d, "explanationVi"),
                });
            }
        }

        void ParseQuiz(string json)
        {
            var root = Obj(Parse(json));
            foreach (var item in Arr(root["lessons"]))
            {
                var d = Obj(item);
                Lessons.Add(new LessonData
                {
                    Id = Str(d, "id"), TitleVi = Str(d, "titleVi"), SummaryVi = Str(d, "summaryVi"),
                    TaskIds = StrList(d, "taskIds"), QuestionIds = StrList(d, "questionIds"),
                });
            }
            foreach (var item in Arr(root["tasks"]))
            {
                var d = Obj(item);
                Tasks.Add(new QuizTaskData
                {
                    TaskId = Str(d, "taskId"), Lesson = Str(d, "lesson"), PromptVi = Str(d, "promptVi"),
                    AcceptedIds = StrList(d, "acceptedIds"), HintsVi = StrList(d, "hintsVi"),
                    RequiresAssemblyLock = Bool(d, "requiresAssemblyLock"), UsesMoleculeCards = Bool(d, "usesMoleculeCards"),
                });
            }
            foreach (var item in Arr(root["questions"]))
            {
                var d = Obj(item);
                Questions.Add(new QuizQuestionData
                {
                    Id = Str(d, "id"), Lesson = Str(d, "lesson"), Level = Str(d, "level"), PromptVi = Str(d, "promptVi"),
                    Options = StrList(d, "options"), Answer = Int(d, "answer"), ExplanationVi = Str(d, "explanationVi"),
                });
            }
        }

        // ---------------- Mẫu cho bộ kiểm tra ----------------

        void BuildTemplates()
        {
            Templates.Clear();
            foreach (var id in MoleculeOrder)
            {
                var m = Molecules[id];
                if (!m.Assemblable) continue;
                Templates.Add(MoleculeTemplate.FromGraph(m.Id, m.Formula, m.NameVi, false,
                    m.Atoms.Select(a => a.El).ToList(), m.Bonds.Select(b => (b.A, b.B))));
            }
            foreach (var c in IonicCompounds.Values)
            {
                var atoms = c.Ions.Select(i => Ions[i.IonId].El).ToList();
                Templates.Add(MoleculeTemplate.FromGraph(c.Id, c.Formula, c.NameVi, true, atoms, c.Links));
            }
        }
    }
}
