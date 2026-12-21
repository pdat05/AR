using MoleculeAR.Core;
using NUnit.Framework;

namespace MoleculeAR.Tests
{
    /// <summary>Ngắt dòng: '~' trong chuỗi mong đợi là dấu cách không ngắt.</summary>
    public class TextFlowTests
    {
        [TestCase("Còn 2 câu trả lời sai. Em muốn làm lại ngay không?", "Còn 2~câu trả~lời sai. Em muốn làm~lại ngay~không?")]
        [TestCase("Đặt lần lượt từng thẻ để xem electron hoá trị.", "Đặt lần~lượt từng thẻ để xem electron hoá~trị.")]
        [TestCase("Mỗi nguyên tử góp 1 electron để đạt cấu hình bền vững", "Mỗi nguyên~tử góp 1~electron để đạt cấu~hình bền~vững")]
        [TestCase("Khoảng cách là 74 pm, ngắn hơn tổng bán kính", "Khoảng cách là 74~pm, ngắn hơn tổng bán~kính")]
        [TestCase("Làm lại câu sai", "Làm lại câu sai")]
        [TestCase("e hoá trị", "e hoá trị")]
        [TestCase("", "")]
        [TestCase(null, null)]
        public void Tidy(string text, string expected) => Assert.AreEqual(expected?.Replace('~', '\u00a0'), TextFlow.Tidy(text));

        [Test]
        public void OnlySpacesChange()
        {
            foreach (var i in TestData.Lessons.Items)
                foreach (var s in new[] { i.Text, i.Hint, i.Done, i.Explanation, i.Definition })
                    if (s != null) Assert.AreEqual(s, TextFlow.Tidy(s).Replace('\u00a0', ' '), i.Id);
        }
    }
}
