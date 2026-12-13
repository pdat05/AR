using System;
using System.IO;
using System.Linq;
using MoleculeAR.Core;
using NUnit.Framework;
using static MoleculeAR.Tests.TestData;

namespace MoleculeAR.Tests
{
    /// <summary>Cấu hình electron, kiểu xen phủ và ảnh 3 dạng công thức.</summary>
    public class ElectronConfigTests
    {
        [TestCase(Element.H, "1s¹")]
        [TestCase(Element.HPlus, "1s⁰")]
        [TestCase(Element.O, "1s²2s²2p⁴")]
        [TestCase(Element.Na, "1s²2s²2p⁶3s¹")]
        [TestCase(Element.Mg, "1s²2s²2p⁶3s²")]
        [TestCase(Element.Cl, "1s²2s²2p⁶3s²3p⁵")]
        public void Atoms(Element e, string expected) => Assert.AreEqual(expected, ElectronConfig.Of(e));

        [TestCase("Na+", "1s²2s²2p⁶", "Ne")]
        [TestCase("Mg2+", "1s²2s²2p⁶", "Ne")]
        [TestCase("O2-", "1s²2s²2p⁶", "Ne")]
        [TestCase("Cl-", "1s²2s²2p⁶3s²3p⁶", "Ar")]
        public void Ions(string id, string expected, string noble)
        {
            Assert.AreEqual(expected, ElectronConfig.Of(Db.Ions[id]));
            Assert.AreEqual(noble, ElectronConfig.NobleGas(Db.Ions[id].Shells.Sum()));
        }

        [Test]
        public void OutOfRange()
        {
            Assert.IsNull(ElectronConfig.NobleGas(11));
            Assert.Throws<ArgumentOutOfRangeException>(() => ElectronConfig.Of(19));
        }

        [Test]
        public void OverlapExactlyForOrbitalActivity() =>
            CollectionAssert.AreEquivalent(ActivitySession.OrbitalMolecules, Db.Molecules.Values.Where(m => m.Overlap != null).Select(m => m.Id));

        [Test]
        public void ThreeFormulaImagesForEveryMolecule()
        {
            var dir = Path.Combine(DataDirectory(), "..", "Lewis");
            foreach (var m in Db.Molecules.Values)
            foreach (var form in new[] { "electron", "lewis", "struct" })
                Assert.IsTrue(File.Exists(Path.Combine(dir, $"{form}_{m.Id.ToLowerInvariant()}.png")), $"thiếu ảnh {form} của {m.Id}");
        }
    }
}
