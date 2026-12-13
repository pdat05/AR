using System.Collections.Generic;
using System.Linq;
using MoleculeAR.Core;
using NUnit.Framework;
using static MoleculeAR.Tests.TestData;

namespace MoleculeAR.Tests
{
    /// <summary>Khung xanh/vàng/đỏ cho từng hoạt động thẻ, dùng đúng đồ thị khoảng cách và bộ kiểm tra của app.</summary>
    public class ActivitySessionTests
    {
        static readonly MoleculeValidator Validator = new MoleculeValidator(Db);

        static LessonItem Activity(string node, ActivityKind kind, string target = null, Element? el = null) =>
            Lessons.Node(node).Items.First(i => i.Activity == kind && (target == null || i.Targets.Contains(target)) && (el == null || i.Elements.Contains(el.Value)));

        static ActivitySession For(LessonItem item) => new ActivitySession(Db, item);
        static ActivitySession Build(string id) => For(Lessons.FindItem(id));

        static JudgeInput Card(Element e) => new JudgeInput { Key = e + "-A", Single = e };
        static JudgeInput Molecule(string id) => new JudgeInput { Key = "M-" + id + "-A", MoleculeCard = id };

        /// <summary>Xếp thẻ lên bàn rồi dựng đầu vào như GameModeManager.</summary>
        static List<JudgeInput> Table(params (string El, float X, float Y)[] cards) =>
            new ProximityGraph().Build(Layout(cards)).Select(g => new JudgeInput
            {
                Key = g.Key,
                Single = g.Nodes.Count == 1 ? g.Nodes[0].Element : (Element?)null,
                Result = g.Nodes.Count > 1 ? Validator.Validate(g) : null,
            }).ToList();

        static List<JudgeInput> Row(params string[] els) => Table(Line(7f, els).ToArray());

        static JudgeResult One(ActivitySession s, List<JudgeInput> table)
        {
            Assert.AreEqual(1, table.Count, "phải là một nhóm");
            return s.Judge(table)[0];
        }

        static JudgeResult One(ActivitySession s, JudgeInput g) => One(s, new List<JudgeInput> { g });

        // ---------------- Một thẻ ----------------

        [Test]
        public void Shells_OneCardAtATimeInOrder()
        {
            var s = For(Activity("b10-1", ActivityKind.Shells));
            var wrong = One(s, Card(Element.Cl));
            Assert.AreEqual(JudgeState.Wrong, wrong.State);
            StringAssert.Contains("Đây là thẻ Cl, cần thẻ Na", wrong.Message);

            Assert.AreEqual(JudgeState.Ok, One(s, Card(Element.Na)).State);
            Assert.AreEqual(1, s.Step);

            // Đặt Cl khi Na còn trên bàn: chưa sang bước.
            var both = s.Judge(new[] { Card(Element.Na), Card(Element.Cl) });
            CollectionAssert.AreEqual(new[] { JudgeState.Ok, JudgeState.None }, both.Select(r => r.State));
            Assert.AreEqual(1, s.Step);

            One(s, Card(Element.Cl));
            Assert.IsFalse(s.Completed);
            One(s, Card(Element.O));
            Assert.IsTrue(s.Completed);
            Assert.AreEqual((3, 0), (s.Step, s.Errors));
        }

        [TestCase(ActivityKind.Lose, Element.Na, Element.Cl)]
        [TestCase(ActivityKind.Gain, Element.Cl, Element.Na)]
        [TestCase(ActivityKind.Lose, Element.Mg, Element.Na)]
        public void Transfer(ActivityKind kind, Element right, Element wrong)
        {
            var s = For(Activity("b11-1", kind, el: right));
            Assert.AreEqual(JudgeState.Wrong, One(s, Card(wrong)).State);
            Assert.IsFalse(s.Ready);
            Assert.AreEqual(JudgeState.Ok, One(s, Card(right)).State);
            Assert.IsTrue(s.Ready);
            Assert.IsFalse(s.Completed);
            s.MarkTransferred();
            Assert.IsTrue(s.Completed);
            Assert.IsFalse(s.Ready);
        }

        // ---------------- Ghép chất ----------------

        [Test]
        public void EveryTargetCanBeBuiltFromCards()
        {
            var tables = new Dictionary<string, List<JudgeInput>>
            {
                ["Cl2"] = Row("Cl", "Cl"), ["HCl"] = Row("H", "Cl"), ["H2O"] = Row("H", "O", "H"), ["O2"] = Row("O", "O"), ["N2"] = Row("N", "N"),
                ["CO2"] = Row("O", "C", "O"), ["NaCl"] = Row("Na", "Cl"), ["Na2O"] = Row("Na", "O", "Na"), ["MgO"] = Row("Mg", "O"),
                ["MgCl2"] = Row("Cl", "Mg", "Cl"), ["C2H2"] = Row("H", "C", "C", "H"),
                ["NH3"] = Table(Around("N", 7f, ("H", 90), ("H", 210), ("H", 330)).ToArray()),
                ["CH4"] = Table(Around("C", 7f, ("H", 0), ("H", 90), ("H", 180), ("H", 270)).ToArray()),
                ["NH4"] = Table(Around("N", 7f, ("H", 0), ("H", 90), ("H", 180), ("H+", 270)).ToArray()),
                ["C2H4"] = new List<JudgeInput> { new JudgeInput { Key = "C2H4", Result = new ValidationResult { State = ValidationState.Valid, MoleculeId = "C2H4" } } },
            };
            foreach (var item in Lessons.Items.Where(i => i.Targets.Count > 0))
            {
                var s = For(item);
                foreach (var t in item.Targets) Assert.AreEqual(JudgeState.Ok, One(s, tables[t]).State, (item.Id ?? item.Hint) + " " + t);
                Assert.IsTrue(s.Completed);
                Assert.AreEqual((item.Targets.Count, 0), (s.Step, s.Errors));
            }
        }

        [Test]
        public void IntermediateMoleculeIsPartialNotWrong()
        {
            var s = For(Activity("b12-1", ActivityKind.Assemble, "CO2"));
            var r = One(s, Row("C", "O"));
            Assert.AreEqual(JudgeState.Partial, r.State);
            StringAssert.Contains("Đặt thẻ C ở giữa", r.Message);
            Assert.AreEqual(0, s.Errors);
        }

        [Test]
        public void WrongMoleculeCountsOnceWhileItStaysOnTheTable()
        {
            var s = For(Activity("b12-1", ActivityKind.Assemble, "HCl"));
            for (int i = 0; i < 20; i++)
            {
                var r = One(s, Row("Cl", "Cl"));
                Assert.AreEqual((JudgeState.Wrong, "Sai chất"), (r.State, r.Title));
            }
            Assert.AreEqual(1, s.Errors);
        }

        [Test]
        public void NotAMoleculeIsWrong()
        {
            var s = Build("q11-5b");
            Assert.AreEqual(JudgeState.Wrong, One(s, Row("Na", "Mg")).State);
            Assert.AreEqual(1, s.Errors);
        }

        [Test]
        public void LooseWrongCardIsRedButNotCounted()
        {
            var s = For(Activity("b10-2", ActivityKind.Assemble, "H2O"));
            var r = s.Judge(new[] { Card(Element.H), Card(Element.Na), Molecule("CH4") });
            CollectionAssert.AreEqual(new[] { JudgeState.None, JudgeState.Wrong, JudgeState.Wrong }, r.Select(x => x.State));
            Assert.AreEqual(0, s.Errors);
        }

        [Test]
        public void WrongArrangementIsRedButNotCounted()
        {
            var s = For(Activity("b12-1", ActivityKind.Assemble, "CO2"));
            var g = MoleculeGraph.Of(Element.C, Element.O, Element.O).Link(0, 1).Link(1, 2); // C – O – O
            var r = One(s, new JudgeInput { Key = "k", Result = Validator.Validate(g) });
            Assert.AreEqual((JudgeState.Wrong, "Sai cách xếp"), (r.State, r.Title));
            StringAssert.Contains("Đặt thẻ C ở giữa", r.Message);
            Assert.AreEqual(0, s.Errors);
        }

        [Test]
        public void BuildKeepsFinishedMoleculeGreenAndCountsSteps()
        {
            var s = Build("q11-4");
            One(s, Row("Na", "Cl"));
            Assert.AreEqual(1, s.Step);
            Assert.AreEqual(JudgeState.Ok, One(s, Row("Na", "Cl")).State);
            Assert.AreEqual(1, s.Step);
            Assert.IsTrue(s.IsDone("NaCl"));
            Assert.AreEqual(JudgeState.Partial, One(s, Row("Na", "O")).State); // đang ghép Na₂O
        }

        [Test]
        public void UnstableGroupHasNoFrame()
        {
            var s = For(Activity("b12-1", ActivityKind.Assemble, "HCl"));
            Assert.AreEqual(JudgeState.None, One(s, new JudgeInput { Key = "Cl-A|Cl-B" }).State);
        }

        [Test]
        public void AmmoniaCardIsUsableOnlyForAmmonium()
        {
            Assert.AreEqual(JudgeState.None, One(For(Activity("b12-1", ActivityKind.Assemble, "NH4")), Molecule("NH3")).State);
            Assert.AreEqual(JudgeState.Wrong, One(Build("q12-1"), Molecule("NH3")).State); // NH₃ phải ghép từ N và H
        }

        [Test]
        public void LockedFragmentCountsAsGroup()
        {
            // C giữ mảnh đã khóa (2 H ảo) đứng một mình khi ghép C₂H₄.
            var g = MoleculeGraph.Of(Element.C, Element.H, Element.H).Link(0, 1).Link(0, 2);
            var r = One(Build("h12-1"), new JudgeInput { Key = "C-A", Single = Element.C, Result = Validator.Validate(g) });
            Assert.AreEqual(JudgeState.Partial, r.State);
        }

        // ---------------- Tinh thể và orbital ----------------

        [Test]
        public void Crystal()
        {
            var s = For(Activity("b11-3", ActivityKind.Crystal));
            Assert.AreEqual(JudgeState.None, One(s, Card(Element.Na)).State);
            Assert.AreEqual(JudgeState.Wrong, One(s, Card(Element.O)).State);
            Assert.AreEqual(JudgeState.Ok, One(s, Row("Na", "Cl")).State);
            Assert.IsTrue(s.Ready);
            Assert.IsFalse(s.Completed);
            s.MarkCrystalCenter();
            Assert.IsTrue(s.Completed);
        }

        [Test]
        public void Orbital_FourKindsInAnyOrder()
        {
            var s = For(Activity("b12-3", ActivityKind.Orbital));
            Assert.AreEqual(JudgeState.Wrong, One(s, Row("H", "Cl")).State);
            Assert.AreEqual(JudgeState.Ok, One(s, Molecule("HF")).State);
            One(s, Row("N", "N"));
            One(s, Row("N", "N"));
            Assert.AreEqual(2, s.Step);
            One(s, Row("H", "H"));
            One(s, Row("Cl", "Cl"));
            Assert.IsTrue(s.Completed);
        }
    }
}
