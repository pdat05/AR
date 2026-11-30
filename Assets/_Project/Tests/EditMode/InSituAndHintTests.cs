using System.Linq;
using MoleculeAR.Core;
using NUnit.Framework;
using static MoleculeAR.Tests.TestData;

namespace MoleculeAR.Tests
{
    public class InSituAndHintTests
    {
        static readonly string[] Covalent = { "H2", "Cl2", "HCl", "H2O", "NH3", "CH4", "O2", "CO2", "N2", "C2H2", "CO", "NH4", "H3O", "C2H4" };

        [Test]
        public void EveryCovalentMoleculeGetsAnswerableQuestion([Values(0, 1, 2, 3)] int seed)
        {
            foreach (var id in Covalent)
            {
                var m = Db.Molecule(id);
                Assert.NotNull(m, id);
                var q = InSituQuestion.For(m, seed);
                Assert.NotNull(q, id);
                Assert.That(q.Answer, Is.InRange(0, q.Options.Count - 1), id);
                Assert.AreEqual(q.Options.Count, q.Options.Distinct().Count(), id + ": lựa chọn bị trùng");
                Assert.IsNotEmpty(q.ExplanationVi, id);
            }
        }

        [Test]
        public void CountAnswersMatchData()
        {
            var h2o = Db.Molecule("H2O");
            Assert.AreEqual("2", Opt(InSituQuestion.Build(h2o, InSituQuestion.Kind.LonePairs)));
            Assert.AreEqual("2", Opt(InSituQuestion.Build(h2o, InSituQuestion.Kind.Sigma)));
            var n2 = Db.Molecule("N2");
            Assert.AreEqual("2", Opt(InSituQuestion.Build(n2, InSituQuestion.Kind.Pi)));
            Assert.AreEqual("1", Opt(InSituQuestion.Build(n2, InSituQuestion.Kind.Sigma)));
            var co2 = Db.Molecule("CO2");
            Assert.AreEqual("2", Opt(InSituQuestion.Build(co2, InSituQuestion.Kind.Pi)));
        }

        [Test]
        public void PolarityMatchesData()
        {
            Assert.AreEqual("Phân cực", Opt(InSituQuestion.Build(Db.Molecule("HCl"), InSituQuestion.Kind.Polarity)));
            Assert.AreEqual("Không phân cực", Opt(InSituQuestion.Build(Db.Molecule("Cl2"), InSituQuestion.Kind.Polarity)));
        }

        [Test]
        public void PiQuestionOnlyForMultipleBonds()
        {
            // H₂O không có liên kết π nên không bao giờ bị hỏi số π.
            for (int seed = 0; seed < 6; seed++)
                Assert.AreNotEqual(InSituQuestion.Kind.Pi, InSituQuestion.For(Db.Molecule("H2O"), seed).Type);
        }

        [Test]
        public void NonCovalentGetsNoQuestion()
        {
            Assert.IsNull(InSituQuestion.For(null, 0));
            // HF chỉ có ở dạng thẻ phân tử (không có thẻ F), không bao giờ được ghép từ thẻ nguyên tử.
            Assert.IsNull(InSituQuestion.For(Db.Molecule("HF"), 0));
        }

        [Test]
        public void ZeroAnswerHasNoNegativeOptions()
        {
            var q = InSituQuestion.Build(Db.Molecule("H2"), InSituQuestion.Kind.Pi);
            Assert.AreEqual("0", Opt(q));
            Assert.That(q.Options.Select(int.Parse), Is.All.GreaterThanOrEqualTo(0));
        }

        [Test]
        public void HintsOpenOverTimeWithoutErrors()
        {
            var s = new TaskSession(Db, new TaskSpec { TaskId = "T04", AcceptedIds = new[] { "H2O" } }, 0f);
            Assert.AreEqual(0, s.HintLevelAt(10f));
            Assert.AreEqual(1, s.HintLevelAt(TaskSession.HintSeconds + 1));
            Assert.AreEqual(2, s.HintLevelAt(TaskSession.HintSeconds * 2 + 1));
            Assert.AreEqual(3, s.HintLevelAt(1000f), "tối đa 3 mức");
            Assert.AreEqual(3, s.Stars, "gợi ý theo thời gian không trừ sao");
        }

        static string Opt(InSituQuestion q) => q.Options[q.Answer];
    }
}
