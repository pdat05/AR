using System;
using System.Linq;
using MoleculeAR.Core;
using NUnit.Framework;
using static MoleculeAR.Tests.TestData;

namespace MoleculeAR.Tests
{
    /// <summary>Phát bài, mở khoá, sao và Ôn tập.</summary>
    public class LessonPlayerTests
    {
        LessonProgress _p;

        [SetUp]
        public void Reset() => _p = new LessonProgress();

        /// <summary>Làm mục hiện tại đúng hoặc sai.</summary>
        static void Do(LessonPlayer pl, bool ok)
        {
            var i = pl.Current;
            switch (i.Kind)
            {
                case ItemKind.Question: pl.AnswerQuestion(ok ? i.Answer : (i.Answer + 1) % i.Options.Count); break;
                case ItemKind.Classify: pl.AnswerClassify(i.Rows.Select(r => ok ? r.Answer : (r.Answer + 1) % i.Categories.Count).ToList()); break;
                case ItemKind.Read: break;
                default: pl.FinishActivity(ok ? 0 : 1); break;
            }
        }

        NodeResult Play(string nodeId, Func<LessonItem, bool> ok = null)
        {
            var pl = LessonPlayer.ForNode(Lessons, _p, nodeId);
            while (pl.Current != null) { Do(pl, ok == null || pl.IsRetry || ok(pl.Current)); pl.Next(); }
            return pl.Finish();
        }

        void PlayUnit(int no, Func<LessonItem, bool> ok = null)
        {
            foreach (var n in Lessons.Units.First(u => u.No == no).Nodes) Play(n.Id, ok);
        }

        [Test]
        public void NodesOpenOneByOne()
        {
            var order = Lessons.Nodes.Select(n => n.Id).ToList();
            for (int i = 0; i < order.Count; i++)
            {
                Assert.AreEqual(order[i], _p.NextNode(Lessons));
                CollectionAssert.AreEqual(order.Take(i + 1), order.Where(id => _p.NodeOpen(Lessons, id)));
                var r = Play(order[i]);
                bool last = Lessons.Node(order[i]).Kind == NodeKind.Summary;
                Assert.AreEqual(last ? null : order[i + 1], r.NextNodeId);
            }
            Assert.IsNull(_p.NextNode(Lessons));
            Assert.AreEqual(9, _p.TotalStars);
            Assert.AreEqual(0, _p.Review.Count);
        }

        [Test]
        public void WrongAnswersAreAskedAgainOnceAtTheEndOfTheUnit()
        {
            var nodes = Lessons.Units.First(u => u.No == 10).Nodes;
            foreach (var n in nodes.Where(n => n.Kind != NodeKind.Summary))
            {
                var section = LessonPlayer.ForNode(Lessons, _p, n.Id);
                int count = section.Count;
                while (section.Current != null)
                {
                    Assert.IsFalse(section.IsRetry, "chưa học hết bài thì chưa hỏi lại");
                    Do(section, section.Current.Id != "q10-1" && section.Current.Id != "q10-4");
                    section.Next();
                }
                Assert.AreEqual(count, section.Count);
                var r = section.Finish();
                if (n.Id == "b10-1") Assert.AreEqual((1, 2, 1), (r.Right, r.Total, r.AddedToReview));
            }

            var pl = LessonPlayer.ForNode(Lessons, _p, nodes.Last().Id);
            Assert.AreEqual(2, pl.Count);
            Assert.AreEqual("q10-1", pl.Current.Id);
            Assert.IsTrue(pl.IsRetry);
            Do(pl, true);
            Assert.IsTrue(pl.Next());
            Assert.AreEqual("q10-4", pl.Current.Id);
            Do(pl, false);
            Assert.IsFalse(pl.Next(), "câu hỏi lại vẫn sai thì không hỏi thêm");
            Assert.IsFalse(pl.IsRetry);
            pl.Finish();
            Assert.IsTrue(_p.UnitDone(Lessons.Units.First(u => u.No == 10)));
            Assert.AreEqual(1, _p.Review["q10-4"], "làm lại không cộng thêm lần sai");
            Assert.IsFalse(_p.FirstTry["q10-1"], "làm lại đúng không đổi sao");
        }

        [Test]
        public void PreviousGoesBackWithoutGradingAgain()
        {
            var pl = LessonPlayer.ForNode(Lessons, _p, "b10-1");
            Assert.IsFalse(pl.Previous(), "mục đầu thì không lùi được");
            while (pl.Current.Id != "q10-1") { Do(pl, true); pl.Next(); }
            Do(pl, false);
            int at = pl.Index;
            Assert.IsTrue(pl.Previous());
            Assert.AreEqual(at - 1, pl.Index);
            Assert.IsTrue(pl.IsRevisit);
            Do(pl, true); // hoạt động AR đã làm: không đếm thêm
            pl.Next();
            Assert.AreEqual("q10-1", pl.Current.Id);
            Assert.IsTrue(pl.IsRevisit, "câu đã trả lời rồi mới lùi thì không chấm lại");
            Do(pl, true);
            pl.Next();
            Assert.IsFalse(pl.IsRevisit);
            Do(pl, true);
            Assert.IsFalse(pl.Next());
            var r = pl.Finish();
            Assert.AreEqual((1, 2, 1, 1), (r.Right, r.Total, r.Activities, r.AddedToReview));
            Assert.IsFalse(_p.FirstTry["q10-1"]);
            Assert.AreEqual(1, _p.Review["q10-1"]);
        }

        [Test]
        public void RetryCanBeSkipped()
        {
            var unit = Lessons.Units.First(u => u.No == 10);
            foreach (var n in unit.Nodes.Where(n => n.Kind != NodeKind.Summary)) Play(n.Id, i => i.Id != "q10-1");
            var pl = LessonPlayer.ForNode(Lessons, _p, unit.Nodes.Last().Id);
            pl.SkipRetry();
            Assert.IsNull(pl.Current);
            Assert.IsTrue(pl.Previous(), "lùi từ màn tổng kết về lại lượt làm lại");
            Assert.AreEqual((0, true), (pl.Index, pl.IsRetry));
            pl.SkipRetry();
            Assert.Throws<InvalidOperationException>(() => pl.SkipRetry());
            pl.Finish();
            Assert.IsTrue(_p.UnitDone(unit));
            Assert.AreEqual(1, _p.Review["q10-1"], "bỏ qua thì câu sai vẫn ở Ôn tập");
        }

        [Test]
        public void RightOnRetryStaysInReview()
        {
            PlayUnit(10, i => i.Id != "q10-1");
            CollectionAssert.AreEqual(new[] { "q10-1" }, _p.Review.Keys);
            Assert.IsFalse(_p.FirstTry["q10-1"]);
        }

        [Test]
        public void BuildWithErrorsGoesToReviewButIsNotAskedAgain()
        {
            var pl = LessonPlayer.ForNode(Lessons, _p, "b11-2");
            int baseCount = pl.Count;
            while (pl.Current != null) { Do(pl, pl.Current.Id != "q11-4"); pl.Next(); }
            Assert.AreEqual(baseCount, pl.Count);
            CollectionAssert.AreEqual(new[] { "q11-4" }, _p.Review.Keys);
            var summary = Lessons.Units.First(u => u.No == 11).Nodes.Last();
            Assert.IsNull(LessonPlayer.ForNode(Lessons, _p, summary.Id).Current, "bài ghép thẻ không hỏi lại ở cuối bài");
        }

        [Test]
        public void SkippedActivityIsNotGraded()
        {
            var pl = LessonPlayer.ForNode(Lessons, _p, "b11-2");
            while (pl.Current != null)
            {
                if (pl.Current.UsesAr) pl.SkipActivity(); else Do(pl, true);
                pl.Next();
            }
            Assert.AreEqual(0, pl.Finish().Activities);
            Assert.IsFalse(_p.FirstTry.ContainsKey("q11-4"));
            Assert.AreEqual(0, _p.Review.Count);
        }

        [Test]
        public void StudyingAgainKeepsFirstTry()
        {
            Play("b10-1", i => i.Id != "q10-1");
            Play("b10-1");
            Assert.IsFalse(_p.FirstTry["q10-1"]);
        }

        [Test]
        public void AnswerTwiceCountsOnce()
        {
            var pl = LessonPlayer.ForNode(Lessons, _p, "b10-1");
            while (pl.Current.Kind != ItemKind.Question) { Do(pl, true); pl.Next(); }
            Do(pl, false);
            Do(pl, true);
            Assert.IsFalse(_p.FirstTry[pl.Current.Id]);
            Assert.AreEqual(1, _p.Review[pl.Current.Id]);
        }

        [TestCase(10, 9, 3)]
        [TestCase(10, 8, 2)]
        [TestCase(10, 7, 2)]
        [TestCase(10, 6, 1)]
        [TestCase(0, 0, 3)]
        public void StarThresholds(int answered, int right, int stars)
        {
            var u = Lessons.Units.First(x => x.No == 11);
            var ids = u.Nodes.SelectMany(n => n.Items).Where(i => i.Id != null).Select(i => i.Id).ToList();
            for (int i = 0; i < answered; i++) _p.FirstTry[ids[i]] = i < right;
            Assert.AreEqual(stars, _p.Score(u).Stars);
        }

        [Test]
        public void ReviewRemovesRightAndKeepsWrong()
        {
            PlayUnit(10, i => i.Id != "q10-1" && i.Id != "q10-4");
            var pl = LessonPlayer.ForReview(Lessons, _p);
            Assert.IsTrue(pl.IsReview);
            Assert.AreEqual(2, pl.Count);
            while (pl.Current != null) { Assert.AreEqual(10, pl.Unit.No); Do(pl, pl.Current.Id == "q10-1"); pl.Next(); }
            Assert.AreEqual(2, pl.Count, "lượt ôn không hỏi lại ở cuối");
            CollectionAssert.AreEqual(new[] { "q10-4" }, _p.Review.Keys);
            Assert.AreEqual(2, _p.Review["q10-4"]);
            Assert.IsFalse(_p.FirstTry["q10-1"], "ôn đúng không đổi sao");
        }

        [Test]
        public void EmptyReview() => Assert.IsNull(LessonPlayer.ForReview(Lessons, _p).Current);

        [Test]
        public void SaveAndLoad()
        {
            PlayUnit(10, i => i.Id != "q10-1");
            Play("b11-intro");
            var q = LessonProgress.FromJson(_p.ToJson());
            CollectionAssert.AreEquivalent(_p.NodesDone, q.NodesDone);
            CollectionAssert.AreEquivalent(_p.LessonStars, q.LessonStars);
            CollectionAssert.AreEquivalent(_p.FirstTry, q.FirstTry);
            CollectionAssert.AreEquivalent(_p.Review, q.Review);
            Assert.AreEqual("b11-1", q.NextNode(Lessons));
            Assert.AreEqual(0, LessonProgress.FromJson("").NodesDone.Count);
            Assert.Throws<FormatException>(() => LessonProgress.FromJson("{hỏng"));
        }
    }
}
