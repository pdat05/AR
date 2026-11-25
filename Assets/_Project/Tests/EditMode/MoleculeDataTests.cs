using System.Linq;
using MoleculeAR.Core;
using NUnit.Framework;
using static MoleculeAR.Tests.TestData;

namespace MoleculeAR.Tests
{
    /// <summary>Kiểm tra dữ liệu Hóa học (mục 5, 12.1 "Dữ liệu: 100% đạt").</summary>
    public class MoleculeDataTests
    {
        [Test]
        public void AllDataPassesChecker()
        {
            var errors = DataChecker.Check(Db);
            Assert.IsEmpty(errors, string.Join("\n", errors));
        }

        [Test]
        public void Counts()
        {
            Assert.AreEqual(15, Db.Molecules.Count, "15 mô hình MO");
            Assert.AreEqual(4, Db.IonicCompounds.Count, "4 sơ đồ IF");
            Assert.AreEqual(4, Db.Ions.Count, "4 ion IO");
            Assert.AreEqual(4, Db.HBondPairs.Count, "4 cặp HB");
            Assert.AreEqual(5, Db.MoleculeCards.Count, "5 thẻ phân tử");
            Assert.AreEqual(12, Db.Tasks.Count, "12 nhiệm vụ");
            Assert.AreEqual(10, Db.Questions.Count, "10 câu trắc nghiệm");
            Assert.AreEqual(4, Db.Lessons.Count, "4 bài");
        }

        [TestCase("H2", 1, 0, 0, "nonpolar")]
        [TestCase("Cl2", 1, 0, 6, "nonpolar")]
        [TestCase("HCl", 1, 0, 3, "polar")]
        [TestCase("H2O", 2, 0, 2, "polar")]
        [TestCase("NH3", 3, 0, 1, "polar")]
        [TestCase("CH4", 4, 0, 0, "nonpolar")]
        [TestCase("O2", 1, 1, 4, "nonpolar")]
        [TestCase("CO2", 2, 2, 4, "polar")]
        [TestCase("N2", 1, 2, 2, "nonpolar")]
        [TestCase("C2H2", 3, 2, 0, "nonpolar")]
        [TestCase("CO", 1, 2, 2, "polar")]
        [TestCase("NH4", 4, 0, 0, "polar")]
        [TestCase("H3O", 3, 0, 1, "polar")]
        [TestCase("C2H4", 5, 1, 0, "nonpolar")]
        [TestCase("HF", 1, 0, 3, "polar")]
        public void Table51(string id, int sigma, int pi, int lone, string polarity)
        {
            var m = Db.Molecule(id);
            Assert.AreEqual(sigma, m.Sigma);
            Assert.AreEqual(pi, m.Pi);
            Assert.AreEqual(lone, m.LonePairs);
            Assert.AreEqual(polarity == "polar" ? BondPolarity.Polar : BondPolarity.Nonpolar, m.BondPolarity);
        }

        [TestCase("H2", 0.00f)]
        [TestCase("HCl", 0.96f)]
        [TestCase("H2O", 1.24f)]
        [TestCase("NH3", 0.84f)]
        [TestCase("CH4", 0.35f)]
        [TestCase("CO2", 0.89f)]
        [TestCase("HF", 1.78f)]
        public void MaxDeltaChi(string id, float expected) =>
            Assert.AreEqual(expected, Db.Molecule(id).MaxDeltaChi, 0.005f);

        [TestCase("H2O", 104.5f)]
        [TestCase("NH3", 107f)]
        [TestCase("CH4", 109.5f)]
        public void BondAngles(string id, float expected)
        {
            var m = Db.Molecule(id);
            var c = m.Atoms[0].Pos;
            var a = m.Atoms[1].Pos - c;
            var b = m.Atoms[2].Pos - c;
            double angle = System.Math.Acos(System.Numerics.Vector3.Dot(a, b) / (a.Length() * b.Length())) * 180 / System.Math.PI;
            Assert.AreEqual(expected, angle, 0.6);
        }

        [Test]
        public void Crystal_14Na_13Cl()
        {
            var sites = CrystalLayout.Generate(Db.Crystal);
            Assert.AreEqual(27, sites.Count);
            Assert.AreEqual(14, sites.Count(s => s.IonId == "Na+"));
            Assert.AreEqual(13, sites.Count(s => s.IonId == "Cl-"));
            Assert.AreEqual(2.82f, sites.Max(s => s.Position.X), 1e-4f);
        }

        [Test]
        public void IonicCompoundsAreLabelledAsIonDiagrams()
        {
            foreach (var c in Db.IonicCompounds.Values)
                StringAssert.Contains("Sơ đồ ion", c.NoteVi);
        }

        [Test]
        public void MoleculeCardsMapToMolecules()
        {
            Assert.AreEqual("H2O", Db.MoleculeIdForCard("M-H2O-B"));
            Assert.AreEqual("HF", Db.MoleculeIdForCard("M-HF-A"));
            Assert.IsTrue(Db.FindHBondPair("H2O", "HF").HasBond);
            Assert.IsFalse(Db.FindHBondPair("H2O", "CH4").HasBond);
        }

        [Test]
        public void CardIdParsing()
        {
            Assert.IsTrue(Elements.TryParseCardId("Cl-B", out var e1)); Assert.AreEqual(Element.Cl, e1);
            Assert.IsTrue(Elements.TryParseCardId("HP-A", out var e2)); Assert.AreEqual(Element.HPlus, e2);
            Assert.IsFalse(Elements.TryParseCardId("M-H2O-A", out _));
        }

        [Test]
        public void MiniJson_RoundTrip()
        {
            var json = MiniJson.Serialize(new System.Collections.Generic.Dictionary<string, object>
            {
                ["participant"] = "A07", ["errors"] = new[] { "Incomplete", "WrongStructure" }, ["seconds"] = 41.5, ["stars"] = 2,
            });
            var back = MiniJson.Obj(MiniJson.Parse(json));
            Assert.AreEqual("A07", back["participant"]);
            Assert.AreEqual(41.5, back["seconds"]);
            Assert.AreEqual(2, MiniJson.Arr(back["errors"]).Count);
        }
    }
}
