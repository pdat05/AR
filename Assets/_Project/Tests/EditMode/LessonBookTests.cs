using System.Linq;
using MoleculeAR.Core;
using NUnit.Framework;
using static MoleculeAR.Tests.TestData;

namespace MoleculeAR.Tests
{
    /// <summary>Nội dung lessons.json: đủ bài, đủ mục, dữ liệu hợp lệ.</summary>
    public class LessonBookTests
    {
        [Test]
        public void DataHasNoErrors() => CollectionAssert.IsEmpty(DataChecker.CheckLessons(Lessons, Db));

        [Test]
        public void UnitsAndNodes()
        {
            CollectionAssert.AreEqual(new[] { 10, 11, 12 }, Lessons.Units.Select(u => u.No));
            Assert.AreEqual(15, Lessons.Nodes.Count());
            foreach (var u in Lessons.Units)
            {
                Assert.AreEqual(NodeKind.Intro, u.Nodes.First().Kind);
                Assert.AreEqual(NodeKind.Summary, u.Nodes.Last().Kind);
            }
        }

        [TestCase(ItemKind.Read, 20)]
        [TestCase(ItemKind.Question, 26)]
        [TestCase(ItemKind.Classify, 1)]
        [TestCase(ItemKind.Activity, 18)]
        [TestCase(ItemKind.Build, 4)]
        [TestCase(ItemKind.Conductivity, 1)]
        public void ItemCounts(ItemKind kind, int expected) => Assert.AreEqual(expected, Lessons.Items.Count(i => i.Kind == kind));

        [Test]
        public void TwentyTwoItemsUseAr() => Assert.AreEqual(22, Lessons.Items.Count(i => i.UsesAr));

        [Test]
        public void FieldsAreRead()
        {
            var shells = Lessons.Node("b10-1").Items.First(i => i.UsesAr);
            Assert.AreEqual(ActivityKind.Shells, shells.Activity);
            CollectionAssert.AreEqual(new[] { Element.Na, Element.Cl, Element.O }, shells.Elements);

            var mg = Lessons.Node("b11-1").Items.Last(i => i.Activity == ActivityKind.Lose);
            Assert.AreEqual(Element.Mg, mg.Elements.Single());
            Assert.AreEqual(2, mg.Electrons);

            CollectionAssert.AreEqual(new[] { "NaCl", "Na2O", "MgO", "MgCl2" }, Lessons.FindItem("q11-4").Targets);
            Assert.AreEqual("b11", Lessons.UnitOf("q11-4").Id);
            Assert.AreEqual("b12", Lessons.UnitOfNode("b12-3").Id);
            Assert.AreEqual(6, Lessons.FindItem("q12-2").Rows.Count);
            Assert.IsNull(Lessons.FindItem("khong-co"));
        }

        [Test]
        public void CheckerFindsBadAnswerAndUnknownMolecule()
        {
            const string json = @"{""lessons"":[{""id"":""x"",""no"":1,""goals"":[""g""],""summary"":[""s""],""intro"":{""q"":""?""},""sections"":[{""id"":""x-1"",""items"":[
                {""t"":""q"",""id"":""a"",""text"":""?"",""opts"":[""1"",""2""],""a"":2,""ex"":""e""},
                {""t"":""build"",""id"":""a"",""targets"":[""XYZ""]}]}]}]}";
            var errors = DataChecker.CheckLessons(LessonBook.Load(json), Db);
            Assert.AreEqual(3, errors.Count, string.Join("\n", errors)); // trùng mã, đáp án sai, chất lạ
        }
    }
}
