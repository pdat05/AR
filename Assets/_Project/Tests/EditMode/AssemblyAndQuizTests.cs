using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using MoleculeAR.Core;
using NUnit.Framework;
using static MoleculeAR.Tests.TestData;

namespace MoleculeAR.Tests
{
    /// <summary>Ghép dần (mục 8.4), chống nhấp nháy, xoay thẻ, chấm nhiệm vụ.</summary>
    public class AssemblyAndQuizTests
    {
        sealed class Rig
        {
            public readonly ProximityGraph Graph = new ProximityGraph();
            public readonly MoleculeValidator Validator = new MoleculeValidator(Db);
            public readonly AssemblyLock Lock;
            public float Now;
            public Rig(int maxCards = 4) { Lock = new AssemblyLock(Validator) { MaxSimultaneousCards = maxCards }; }

            /// <summary>Chạy n chu kỳ 0,1 giây, trả về kết quả của các nhóm ở chu kỳ cuối.</summary>
            public List<ValidationResult> Run(List<CardNode> cards, int ticks = 12)
            {
                List<ValidationResult> results = null;
                for (int i = 0; i < ticks; i++)
                {
                    Now += 0.1f;
                    var groups = Graph.Build(cards);
                    Lock.Update(groups, cards.Where(c => c.IsVisible).Select(c => c.CardId).ToList(), Now);
                    results = groups.Select(g => Validator.Validate(Lock.Augment(g))).ToList();
                }
                return results;
            }
        }

        static CardNode Card(string id, float xCm, float yCm)
        {
            Elements.TryParseCardId(id, out var el);
            return new CardNode(id, el, new Vector3(xCm / 100f, 0, yCm / 100f));
        }

        /// <summary>Mọi chất trong bài đều ghép được bằng 5 thẻ nên app không khoá mảnh: thẻ đã cất đi không được tính nữa.</summary>
        [Test]
        public void NoMoleculeNeedsLock()
        {
            foreach (var t in Db.Templates) Assert.LessOrEqual(t.AtomCount, CardCatalog.MaxSimultaneous, t.Id);
        }

        [Test]
        public void RemovedCardsAreNotCounted()
        {
            var rig = new Rig(CardCatalog.MaxSimultaneous);
            var c = Card("C-A", 0, 0);
            rig.Run(new List<CardNode> { c, Card("H-A", 7, 0), Card("H-B", -7, 0) });
            Assert.AreEqual(LockState.Idle, rig.Lock.StateOf("C-A"));
            // Cất hai thẻ H cũ, đặt hai thẻ H khác: bàn chỉ có 2 H nên chưa phải CH₄.
            var r = rig.Run(new List<CardNode> { c, Card("H-C", 7, 0), Card("H-D", -7, 0) });
            Assert.AreEqual((ValidationState.Incomplete, "C+H+H"), (r[0].State, r[0].CompositionLabel));
        }

        [Test]
        public void C2H2_RightAfterCH4()
        {
            var rig = new Rig(CardCatalog.MaxSimultaneous);
            var c = Card("C-A", 0, 0);
            rig.Run(new List<CardNode> { c, Card("H-A", -7, 0), Card("H-B", 0, 7) });
            var r = rig.Run(new List<CardNode> { c, Card("H-A", -7, 0), Card("H-B", 0, 7), Card("H-C", 0, -7), Card("H-D", 7, 0) });
            Assert.AreEqual("CH4", r[0].MoleculeId);
            r = rig.Run(new List<CardNode> { c, Card("C-B", 7, 0), Card("H-C", -7, 0), Card("H-D", 14, 0) });
            Assert.AreEqual("C2H2", r[0].MoleculeId);
        }

        // Cơ chế khóa mảnh vẫn giữ trong code: thử bằng giới hạn giả 4 thẻ (CH₄ cần 5).

        [Test]
        public void LockedCardsReturningAreNotDoubleCounted()
        {
            var rig = new Rig();
            var cards = new List<CardNode> { Card("C-A", 0, 0), Card("H-A", 7, 0), Card("H-B", -7, 0) };
            rig.Run(cards);
            Assert.AreEqual(LockState.Locked, rig.Lock.StateOf("C-A"));
            var r = rig.Run(cards);
            Assert.AreEqual("C+H+H", r[0].CompositionLabel, "Thẻ H đã khóa vẫn nằm cạnh C không được đếm hai lần");
        }

        [Test]
        public void CH4_StillWorksAfterPartialLock()
        {
            var rig = new Rig();
            var cards = new List<CardNode> { Card("C-A", 0, 0), Card("H-A", 7, 0), Card("H-B", -7, 0) };
            rig.Run(cards);
            cards.Add(Card("H-C", 0, 7));
            cards.Add(Card("H-D", 0, -7));
            var r = rig.Run(cards, 3);
            Assert.AreEqual("CH4", r[0].MoleculeId);
        }

        [Test]
        public void NoLockForMoleculesThatFitInFiveCards()
        {
            var rig = new Rig();
            rig.Run(new List<CardNode> { Card("O-A", 0, 0), Card("H-A", 7, 0) });
            Assert.AreEqual(LockState.Idle, rig.Lock.StateOf("O-A"));
        }

        [Test]
        public void LockClearedWhenCenterAbsentOver3Seconds()
        {
            var rig = new Rig();
            var cards = new List<CardNode> { Card("C-A", 0, 0), Card("H-A", 7, 0) };
            rig.Run(cards);
            Assert.AreEqual(LockState.Locked, rig.Lock.StateOf("C-A"));
            cards[0].IsVisible = false;
            rig.Run(cards, 25);
            Assert.AreEqual(LockState.Locked, rig.Lock.StateOf("C-A"), "Vắng 2,5 giây vẫn giữ");
            rig.Run(cards, 10);
            Assert.AreEqual(LockState.Idle, rig.Lock.StateOf("C-A"));
        }

        [Test]
        public void UnlockButtonClearsFragment()
        {
            var rig = new Rig();
            rig.Run(new List<CardNode> { Card("C-A", 0, 0), Card("H-A", 7, 0) });
            rig.Lock.Unlock("C-A");
            Assert.AreEqual(LockState.Idle, rig.Lock.StateOf("C-A"));
        }

        // ---------------- Chống nhấp nháy ----------------

        [Test]
        public void Stabilizer_WaitsHalfSecond()
        {
            var v = new MoleculeValidator(Db);
            var s = new ResultStabilizer();
            var water = v.Validate(MoleculeGraph.Of(Element.O, Element.H, Element.H).Link(0, 1).Link(0, 2));
            var oh = v.Validate(MoleculeGraph.Of(Element.O, Element.H).Link(0, 1));

            Assert.IsNull(s.Push("k", oh, 0.0f));
            Assert.AreEqual(ValidationState.Incomplete, s.Push("k", oh, 0.5f).State);
            Assert.AreEqual(ValidationState.Incomplete, s.Push("k", water, 0.6f).State, "chưa đủ 0,5 giây");
            Assert.AreEqual(ValidationState.Incomplete, s.Push("k", oh, 0.7f).State);
            Assert.AreEqual(ValidationState.Incomplete, s.Push("k", water, 0.8f).State);
            Assert.AreEqual(ValidationState.Valid, s.Push("k", water, 1.3f).State);
            Assert.AreEqual(2, s.ShownChanges);
        }

        // ---------------- Xoay thẻ ----------------

        [Test]
        public void YawTracker_DeadZoneAndConvergence()
        {
            var y = new YawTracker();
            y.SetBase(30f);
            for (int i = 0; i < 50; i++) y.Update(32f);
            Assert.AreEqual(0f, y.Current, 1e-3f, "Lệch dưới 3° bị bỏ qua");
            for (int i = 0; i < 100; i++) y.Update(120f);
            Assert.AreEqual(90f, y.Current, 1f, "Xoay thẻ 90° thì mô hình xoay 90°");
            Assert.AreEqual(-20f, YawTracker.DeltaAngle(10f, 350f), 1e-4f);
        }

        [Test]
        public void LostCardStages()
        {
            Assert.AreEqual(LostCardStage.Holding, LostCardPolicy.Stage(0.2f));
            Assert.AreEqual(LostCardStage.Fading, LostCardPolicy.Stage(1.0f));
            Assert.AreEqual(LostCardStage.Dissolved, LostCardPolicy.Stage(2.5f));
        }

        // ---------------- Nhiệm vụ ----------------

        [Test]
        public void Task_IntermediateCO_IsNotAnErrorWhenBuildingCO2()
        {
            var v = new MoleculeValidator(Db);
            var task = new TaskSession(Db, TaskSpec.From(Db.Task("T02")), 0f);
            var co = v.Validate(MoleculeGraph.Of(Element.C, Element.O).Link(0, 1));
            Assert.AreEqual(TaskEventKind.None, task.Observe(co, 1f).Kind);
            var co2 = v.Validate(MoleculeGraph.Of(Element.C, Element.O, Element.O).Link(0, 1).Link(0, 2));
            Assert.AreEqual(TaskEventKind.Success, task.Observe(co2, 5f).Kind);
            Assert.AreEqual(3, task.Stars);
            Assert.AreEqual(5f, task.Seconds(10f), 1e-4f);
        }

        [Test]
        public void Task_ErrorsCountedOncePerDistinctResult_AndStars()
        {
            var v = new MoleculeValidator(Db);
            var task = new TaskSession(Db, TaskSpec.From(Db.Task("T03")), 0f);
            var wrong = v.Validate(MoleculeGraph.Of(Element.H, Element.H).Link(0, 1)); // H₂: không có liên kết ba
            Assert.AreEqual(TaskEventKind.Error, task.Observe(wrong, 1f).Kind);
            Assert.AreEqual(TaskEventKind.None, task.Observe(wrong, 1.1f).Kind, "cùng kết quả không đếm lại");
            Assert.AreEqual(1, task.HintLevel);
            var over = v.Validate(MoleculeGraph.Of(Element.O, Element.H, Element.H, Element.H).Link(0, 1).Link(0, 2).Link(0, 3));
            task.Observe(over, 2f);
            Assert.AreEqual(1, task.Stars);
            Assert.AreEqual(new[] { "WrongMolecule", "OverBonded" }, task.Errors.ToArray());
            var n2 = v.Validate(MoleculeGraph.Of(Element.N, Element.N).Link(0, 1));
            Assert.AreEqual(TaskEventKind.Success, task.Observe(n2, 3f).Kind);
            Assert.AreEqual("N2", task.AcceptedId);
            Assert.AreEqual(3, task.Attempts);
        }

        [Test]
        public void Task_StarsTable()
        {
            Assert.AreEqual(3, TaskSession.StarsFor(0));
            Assert.AreEqual(2, TaskSession.StarsFor(1));
            Assert.AreEqual(1, TaskSession.StarsFor(2));
            Assert.AreEqual(0, TaskSession.StarsFor(5));
        }

        [Test]
        public void Task_HBondPair()
        {
            var task = new TaskSession(Db, TaskSpec.From(Db.Task("T12")), 0f);
            Assert.AreEqual(TaskEventKind.Error, task.ObservePair("HB-04", 1f).Kind);
            Assert.AreEqual(TaskEventKind.Success, task.ObservePair("HB-02", 2f).Kind);
        }
    }
}
