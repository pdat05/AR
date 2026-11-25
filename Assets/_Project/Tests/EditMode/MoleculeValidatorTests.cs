using System.Collections.Generic;
using System.Linq;
using MoleculeAR.Core;
using NUnit.Framework;
using static MoleculeAR.Tests.TestData;

namespace MoleculeAR.Tests
{
    /// <summary>Bộ 38 ca kiểm thử luật ở phụ lục C (ngưỡng nối 8,5 cm, thẻ cách nhau 7 cm).</summary>
    public class MoleculeValidatorTests
    {
        static IEnumerable<TestCaseData> AppendixC()
        {
            // ----- Đúng -----
            yield return Case("T01", Line(7, "H", "H"), "H+H: Đúng: H₂");
            yield return Case("T02", Line(7, "Cl", "Cl"), "Cl+Cl: Đúng: Cl₂");
            yield return Case("T03", Line(7, "H", "Cl"), "Cl+H: Đúng: HCl");
            yield return Case("T04", Line(7, "H", "O", "H"), "H+H+O: Đúng: H₂O");
            yield return Case("T05", Around("N", 7, ("H", 90), ("H", 210), ("H", 330)), "H+H+H+N: Đúng: NH₃");
            yield return Case("T06", Around("C", 7, ("H", 0), ("H", 90), ("H", 180), ("H", 270)), "C+H+H+H+H: Đúng: CH₄");
            yield return Case("T07", Line(7, "O", "O"), "O+O: Đúng: O₂");
            yield return Case("T08", Line(7, "O", "C", "O"), "C+O+O: Đúng: CO₂");
            yield return Case("T09", Line(7, "N", "N"), "N+N: Đúng: N₂");
            yield return Case("T10", Line(7, "H", "C", "C", "H"), "C+C+H+H: Đúng: C₂H₂");
            yield return Case("T11", Line(7, "C", "O"), "C+O: Đúng: CO");
            yield return Case("T12", Around("N", 7, ("H", 0), ("H", 90), ("H", 180), ("H+", 270)), "H+H+H+H⁺+N: Đúng: NH₄⁺");
            yield return Case("T13", Around("O", 7, ("H", 90), ("H", 210), ("H+", 330)), "H+H+H⁺+O: Đúng: H₃O⁺");
            yield return Case("T14", Line(7, "Na", "Cl"), "Cl+Na: Đúng: NaCl");
            yield return Case("T15", Line(7, "Na", "O", "Na"), "Na+Na+O: Đúng: Na₂O");
            yield return Case("T16", Line(7, "Mg", "O"), "Mg+O: Đúng: MgO");
            yield return Case("T17", Line(7, "Cl", "Mg", "Cl"), "Cl+Cl+Mg: Đúng: MgCl₂");
            // ----- Chưa đủ -----
            yield return Case("T18", Line(7, "O", "H"), "H+O: Chưa đủ: H₂O, H₃O⁺");
            yield return Case("T19", Line(7, "N", "H"), "H+N: Chưa đủ: NH₃, NH₄⁺");
            yield return Case("T20", Line(7, "H", "N", "H"), "H+H+N: Chưa đủ: NH₃, NH₄⁺");
            yield return Case("T21", Line(7, "C", "H"), "C+H: Chưa đủ: C₂H₂, C₂H₄, CH₄");
            yield return Case("T22", Around("C", 7, ("H", 90), ("H", 210), ("H", 330)), "C+H+H+H: Chưa đủ: C₂H₄, CH₄");
            yield return Case("T23", Line(7, "C", "C"), "C+C: Chưa đủ: C₂H₂, C₂H₄");
            yield return Case("T24", Line(7, "Na", "O"), "Na+O: Chưa đủ: Na₂O");
            yield return Case("T25", Line(7, "Mg", "Cl"), "Cl+Mg: Chưa đủ: MgCl₂");
            // ----- Sai -----
            yield return Case("T26", Line(7, "O", "O", "C"), "C+O+O: Sai cấu trúc (CO₂)");
            yield return Case("T27", Around("N", 7, ("H", 0), ("H", 90), ("H", 180), ("H", 270)), "H+H+H+H+N: Vượt liên kết (N)");
            yield return Case("T28", Around("O", 7, ("H", 90), ("H", 210), ("H", 330)), "H+H+H+O: Vượt liên kết (O)");
            // ----- Tách nhóm / ngoài phạm vi -----
            yield return Case("T29", Line(7, "C", "H", "C"), "C+H: Chưa đủ: C₂H₂, C₂H₄, CH₄; C: Chờ thẻ");
            yield return Case("T30", Line(7, "Cl", "O"), "Cl+O: Ngoài phạm vi");
            yield return Case("T31", Line(7, "H", "C", "N"), "C+H+N: Ngoài phạm vi");
            yield return Case("T32", Line(7, "Na", "Mg"), "Mg+Na: Ngoài phạm vi");
            yield return Case("T33", Line(7, "O", "O", "H"), "H+O+O: Ngoài phạm vi");
            yield return Case("T34", Line(7, "Na", "Na"), "Na+Na: Ngoài phạm vi");
            yield return Case("T35", Line(7, "H", "H", "H"), "H+H: Đúng: H₂; H: Chờ thẻ");
            yield return Case("T36", Line(7, "Cl", "Na", "Cl"), "Cl+Na: Đúng: NaCl; Cl: Chờ thẻ");
            yield return Case("T37", new List<(string, float, float)> { ("H", 0, 0), ("Cl", 7, 0), ("H", 50, 0), ("H", 57, 0) },
                "Cl+H: Đúng: HCl; H+H: Đúng: H₂");
            // 4 H sát quanh C, mỗi H lệch nhau 60°: các H kề nhau cũng chỉ cách 7 cm.
            yield return Case("T38", Around("C", 7, ("H", 0), ("H", 60), ("H", 120), ("H", 180)), "C+H+H+H+H: Đúng: CH₄");
        }

        static TestCaseData Case(string id, List<(string, float, float)> layout, string expected) =>
            new TestCaseData(layout, expected).SetName(id + " " + expected);

        [TestCaseSource(nameof(AppendixC))]
        public void AppendixC_Case(List<(string El, float X, float Y)> layout, string expected)
        {
            var validator = new MoleculeValidator(Db);
            var groups = new ProximityGraph().Build(Layout(layout.ToArray()));
            var actual = validator.Describe(groups.Select(validator.Validate));
            Assert.AreEqual(expected, actual);
        }

        [Test]
        public void AppendixC_Has38Cases() => Assert.AreEqual(38, AppendixC().Count());

        [Test]
        public void HF_IsNotAssemblableFromAtomCards()
        {
            // HF chỉ dùng trên thẻ phân tử, không có thẻ F.
            Assert.IsNull(Db.Template("HF"));
            Assert.AreEqual(18, Db.Templates.Count, "14 phân tử ghép được + 4 hợp chất ion = 18 chất");
        }

        [Test]
        public void Validator_DoesNotClassifyByDeltaChi()
        {
            var hf = Db.Molecule("HF");
            Assert.Greater(hf.MaxDeltaChi, 1.7f);
            Assert.AreEqual(MoleculeKind.MoleculeCard, hf.Kind);
            Assert.AreEqual(BondPolarity.Polar, hf.BondPolarity);
        }

        [Test]
        public void Feedback_SampleSentences()
        {
            var v = new MoleculeValidator(Db);
            Assert.AreEqual("Đã tạo H₂O: 2 liên kết đơn O–H.", FeedbackText.ValidMessage("H2O", Db));
            Assert.AreEqual("Đủ nguyên tử của CO₂ nhưng sai thứ tự, C phải ở giữa.", FeedbackText.WrongStructureMessage("CO2", Db));
            Assert.AreEqual("N chỉ tạo 3 liên kết. Muốn có NH₄⁺, hãy dùng thẻ H⁺.", FeedbackText.OverBondedMessage(Element.N, Db));
            Assert.AreEqual("Tổ hợp này chưa có trong bài học.", FeedbackText.Unsupported);

            var oh = v.Validate(MoleculeGraph.Of(Element.O, Element.H).Link(0, 1));
            StringAssert.StartsWith("O mới có 7/8 electron, cần thêm 1 liên kết.", FeedbackText.Message(oh, Db));
        }

        [Test]
        public void Validator_SingleAtomIsIdle()
        {
            var v = new MoleculeValidator(Db);
            Assert.AreEqual(ValidationState.Idle, v.Validate(MoleculeGraph.Of(Element.O)).State);
        }
    }
}
