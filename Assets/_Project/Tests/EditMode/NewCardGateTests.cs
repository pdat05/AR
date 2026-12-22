using MoleculeAR.Core;
using NUnit.Framework;

namespace MoleculeAR.Tests
{
    public class NewCardGateTests
    {
        const float Dt = 1f / 16f;   // bộ dò chạy khoảng 16 lần/giây trên Android

        static bool See(NewCardGate g, float t, int bits = 0, float err = 0.2f, float x = 500f) => g.Accept(bits, err, x, 300f, 60f, t);

        [Test]
        public void RealCardAcceptedOnSecondSighting()
        {
            var g = new NewCardGate();
            Assert.IsFalse(See(g, 0f));
            Assert.IsTrue(See(g, Dt));
        }

        [Test]
        public void SingleFlashIsIgnored()
        {
            var g = new NewCardGate();
            for (int i = 0; i < 10; i++) Assert.IsFalse(See(g, i), "mỗi giây lóe một lần không phải thẻ");
        }

        [Test]
        public void CorrectedCodeOrBadFitNeverStartsACard()
        {
            var g = new NewCardGate();
            for (int i = 0; i < 10; i++) Assert.IsFalse(See(g, i * Dt, bits: 1));
            for (int i = 10; i < 20; i++) Assert.IsFalse(See(g, i * Dt, err: 2.3f));
        }

        [Test]
        public void SightingsAtDifferentPlacesDoNotAddUp()
        {
            var g = new NewCardGate();
            for (int i = 0; i < 10; i++) Assert.IsFalse(See(g, i * Dt, x: i % 2 == 0 ? 200f : 900f));
        }

        [Test]
        public void TrackedCardKeepsWeakSightingsUntilLost()
        {
            var g = new NewCardGate();
            See(g, 0f); See(g, Dt);
            Assert.IsTrue(See(g, 0.5f, bits: 1, err: 3f), "đang theo dõi thì nhận cả lần đọc kém");
            Assert.IsTrue(See(g, 1.4f, x: 900f), "mất dưới 1 s thì nhận lại ngay");
            Assert.IsFalse(See(g, 2.6f), "mất quá 1 s thì phải xác nhận lại");
            Assert.IsTrue(See(g, 2.6f + Dt));
        }
    }
}
