using System;
using System.Numerics;
using MoleculeAR.Core;
using NUnit.Framework;

namespace MoleculeAR.Tests
{
    public class CardPoseFilterTests
    {
        const float Dt = 1f / 30f;   // bộ dò chạy khoảng 30 lần/giây trên iPhone

        static CardPoseFilter.Measurement M(Vector3 p, float t, float camSpeed = 0f, Quaternion? r = null) =>
            new CardPoseFilter.Measurement { Position = p, Rotation = r ?? Quaternion.Identity, Time = t, Quality = 1f, CameraAngularSpeed = camSpeed };

        /// <summary>Nhiễu đều ±amp mét trên mỗi trục, cố định hạt giống để kết quả lặp lại.</summary>
        static Vector3 Noise(Random rng, float amp) =>
            new Vector3((float)(rng.NextDouble() * 2 - 1) * amp, (float)(rng.NextDouble() * 2 - 1) * amp, (float)(rng.NextDouble() * 2 - 1) * amp);

        /// <summary>Cho thẻ nằm yên tại p với nhiễu ±2 mm trong `seconds` giây, trả về thời điểm kế tiếp.</summary>
        static float Rest(CardPoseFilter f, Vector3 p, float t, float seconds, Random rng, float camSpeed = 0f)
        {
            for (float end = t + seconds; t < end; t += Dt) f.Add(M(p + Noise(rng, 0.002f), t, camSpeed));
            return t;
        }

        [Test]
        public void StillCardLocksAndIgnoresNoise()
        {
            var f = new CardPoseFilter();
            var rng = new Random(1);
            var p = new Vector3(0.1f, 0f, 0.3f);
            float t = Rest(f, p, 0f, 1f, rng);
            Assert.IsTrue(f.Locked, "nằm yên 1 s phải khoá");

            // Đang khoá: thêm 2 s nhiễu, vị trí hiển thị gần như không đổi.
            var before = f.Position;
            float maxMove = 0f;
            for (float end = t + 2f; t < end; t += Dt)
            {
                f.Add(M(p + Noise(rng, 0.003f), t));
                maxMove = Math.Max(maxMove, Vector3.Distance(f.Position, before));
            }
            Assert.IsTrue(f.Locked);
            Assert.Less(maxMove, 0.0015f, "rung khi khoá phải dưới 1,5 mm");
            Assert.Less(Vector3.Distance(f.Position, p), 0.002f);
        }

        [Test]
        public void SingleJumpIsRejected()
        {
            var f = new CardPoseFilter();
            var rng = new Random(2);
            var p = new Vector3(0f, 0f, 0.3f);
            float t = Rest(f, p, 0f, 0.2f, rng);
            var before = f.Position;
            Assert.IsFalse(f.Add(M(p + new Vector3(0.1f, 0f, 0f), t)), "một lần nhảy 10 cm phải bị bỏ");
            Assert.AreEqual(before, f.Position);
            Assert.AreEqual(1, f.Rejected);
            Assert.IsTrue(f.RecentlySeen(t), "bỏ vị trí nhưng vẫn coi là đang thấy thẻ");
            Assert.IsTrue(f.Add(M(p, t + Dt)));
        }

        [Test]
        public void ConfirmedJumpMovesCard()
        {
            var f = new CardPoseFilter();
            var rng = new Random(3);
            var p = new Vector3(0f, 0f, 0.3f);
            float t = Rest(f, p, 0f, 1f, rng);
            var q = p + new Vector3(0.08f, 0f, 0f);
            f.Add(M(q, t));
            f.Add(M(q, t + Dt));
            Assert.Less(Vector3.Distance(f.Position, q), 0.001f, "hai lần đo cùng chỗ mới thì nhận vị trí mới");
            Assert.IsFalse(f.Locked);
        }

        [Test]
        public void LockedCardFollowsRealMove()
        {
            var f = new CardPoseFilter();
            var rng = new Random(4);
            var p = new Vector3(0f, 0f, 0.3f);
            float t = Rest(f, p, 0f, 1f, rng);
            Assert.IsTrue(f.Locked);
            var q = p + new Vector3(0.025f, 0f, 0f);   // dời 2,5 cm: dưới ngưỡng nghi ngờ, trên ngưỡng mở khoá
            Assert.IsFalse(f.Add(M(q, t)), "lần lệch đầu tiên chưa mở khoá");
            Assert.IsTrue(f.Locked);
            t += Dt;
            Assert.IsTrue(f.Add(M(q, t)));
            Assert.IsFalse(f.Locked, "lệch hai lần liên tiếp thì mở khoá");
            for (int i = 0; i < 15; i++) { t += Dt; f.Add(M(q, t)); }
            Assert.Less(Vector3.Distance(f.Position, q), 0.003f, "sau 0,5 s phải bám tới vị trí mới");
        }

        [Test]
        public void FastCameraDoesNotUnlockOnSmallError()
        {
            var f = new CardPoseFilter();
            var rng = new Random(5);
            var p = new Vector3(0f, 0f, 0.3f);
            float t = Rest(f, p, 0f, 1f, rng);
            var before = f.Position;
            // Máy xoay nhanh 150 độ/s: phép đo lệch 1,1 cm do ảnh nhòe và tư thế máy trễ (máy đứng yên thì đã mở khoá).
            for (int i = 0; i < 10; i++, t += Dt) f.Add(M(p + new Vector3(0.011f, 0f, 0f), t, 150f));
            Assert.IsTrue(f.Locked);
            Assert.AreEqual(before, f.Position, "khi máy xoay nhanh, thẻ khoá không trôi theo phép đo lệch");
        }

        [Test]
        public void SlidingLockedCardStartsMovingQuickly()
        {
            var f = new CardPoseFilter();
            var rng = new Random(9);
            var p = new Vector3(0f, 0f, 0.3f);
            float t = Rest(f, p, 0f, 1f, rng);
            Assert.IsTrue(f.Locked);
            // Kéo thẻ 10 cm/s trên bàn.
            var v = new Vector3(0.1f, 0f, 0f);
            float t0 = t;
            for (; t < t0 + 0.4f; t += Dt) f.Add(M(p + v * (t - t0) + Noise(rng, 0.001f), t));
            var truth = p + v * (t - Dt - t0);
            Assert.IsFalse(f.Locked);
            Assert.Less(Vector3.Distance(f.Position, truth), 0.01f, "kéo 0,4 s thì thẻ ảo cách thẻ thật dưới 1 cm");
        }

        [Test]
        public void LostCardSnapsToNewPlace()
        {
            var f = new CardPoseFilter();
            var rng = new Random(6);
            float t = Rest(f, Vector3.Zero, 0f, 0.5f, rng);
            var q = new Vector3(0.2f, 0f, 0f);
            Assert.IsTrue(f.Add(M(q, t + 1f)), "mất thẻ hơn 0,6 s thì lần thấy lại đặt thẳng");
            Assert.AreEqual(q, f.Position);
        }

        [Test]
        public void MovingCardIsPredictedAhead()
        {
            var f = new CardPoseFilter();
            var v = new Vector3(0.2f, 0f, 0f);   // trượt thẻ 20 cm/s
            float t = 0f;
            for (int i = 0; i < 20; i++, t += Dt) f.Add(M(v * t, t));
            float last = t - Dt;
            Assert.IsFalse(f.Locked);
            var shown = f.PredictPosition(last + 0.01f, 0.03f);
            Assert.Greater(shown.X, f.Position.X, "thẻ đang chạy thì vị trí hiển thị đi trước");
            Assert.LessOrEqual(shown.X - f.Position.X, v.X * f.S.MaxPredict + 1e-4f);
            // Thẻ đứng yên (đã khoá) thì không dự đoán.
            var g = new CardPoseFilter();
            Rest(g, Vector3.Zero, 0f, 1f, new Random(7));
            Assert.AreEqual(g.Position, g.PredictPosition(1.05f, 0.03f));
        }

        /// <summary>
        /// Học sinh đưa nhanh thẻ đang nằm yên đi 30 cm trong 0,5 s (đỉnh 1,1 m/s): vẽ 60 khung/s, kết quả dò tới sau một khung,
        /// dropEvery > 0 thì cứ chừng ấy ảnh mất một ảnh vì nhòe. Trả về bước nhảy lớn nhất giữa hai khung và độ lệch lớn nhất.
        /// </summary>
        static (float step, float error, float overshoot) FastMove(int dropEvery)
        {
            const float frame = 1f / 60f, dist = 0.3f, dur = 0.5f;
            float X(float t)
            {
                float s = Math.Max(0f, Math.Min(1f, (t - 1f) / dur));
                return dist * s * s * s * (10f - 15f * s + 6f * s * s);
            }
            var f = new CardPoseFilter();
            var rng = new Random(10);
            float step = 0f, error = 0f, over = 0f, prev = 0f;
            for (int k = 1; k < 150; k++)
            {
                float now = k * frame, shot = now - frame;
                bool lost = dropEvery > 0 && shot > 1f && shot < 1f + dur && k % dropEvery == 0;
                if (!lost) f.Add(M(new Vector3(X(shot), 0f, 0.3f) + Noise(rng, 0.001f), shot));
                float x = f.Display(now, 0f).X;
                if (now > 1f)
                {
                    step = Math.Max(step, Math.Abs(x - prev));
                    error = Math.Max(error, Math.Abs(x - X(now)));
                    over = Math.Max(over, x - dist);
                }
                prev = x;
            }
            return (step, error, over);
        }

        [Test]
        public void FastMovedCardDoesNotFreezeAndJump()
        {
            var (step, error, over) = FastMove(0);   // thẻ thật đi tối đa 1,9 cm mỗi khung
            Assert.Less(step, 0.035f, "thẻ ảo không được nhảy cóc");
            Assert.Less(error, 0.04f, "thẻ ảo không được tụt lại quá 4 cm");
            Assert.Less(over, 0.02f, "dừng tay thì thẻ ảo không vọt quá 2 cm");
        }

        [Test]
        public void FastMovedCardSurvivesBlurredFrames()
        {
            var (step, error, _) = FastMove(3);   // cứ ba ảnh mất một
            Assert.Less(step, 0.04f);
            Assert.Less(error, 0.05f);
        }

        [Test]
        public void RandomFarJumpsStayRejectedWhileStill()
        {
            var f = new CardPoseFilter();
            var rng = new Random(11);
            float t = Rest(f, Vector3.Zero, 0f, 1f, rng);
            // Hai lần đo sai liên tiếp về hai phía ngược nhau: không phải thẻ bị dời.
            Assert.IsFalse(f.Add(M(new Vector3(0.05f, 0f, 0f), t)));
            Assert.IsFalse(f.Add(M(new Vector3(-0.05f, 0f, 0f), t + Dt)));
            Assert.IsTrue(f.Locked);
            Assert.Less(f.Position.Length(), 0.003f);
        }

        [Test]
        public void RotationNoiseIsDampedWhenLocked()
        {
            var f = new CardPoseFilter();
            var rng = new Random(8);
            var p = new Vector3(0f, 0f, 0.3f);
            float t = 0f;
            Quaternion Wobble() => Quaternion.CreateFromYawPitchRoll((float)(rng.NextDouble() * 2 - 1) * 0.03f, (float)(rng.NextDouble() * 2 - 1) * 0.03f, 0f);
            for (; t < 1f; t += Dt) f.Add(M(p, t, 0f, Wobble()));
            Assert.IsTrue(f.Locked);
            var r0 = f.Rotation;
            float maxTurn = 0f;
            for (; t < 3f; t += Dt)
            {
                f.Add(M(p, t, 0f, Wobble()));
                maxTurn = Math.Max(maxTurn, CardPoseFilter.Angle(r0, f.Rotation));
            }
            Assert.Less(maxTurn, 0.6f, "nghiêng ±1,7° do nhiễu, thẻ khoá chỉ xoay dưới 0,6°");
        }
    }
}
