using System;
using System.Numerics;

namespace MoleculeAR.Core
{
    /// <summary>
    /// Làm mượt tư thế một thẻ ArUco trong hệ thế giới (C# thuần, dùng System.Numerics để kiểm thử ngoài Unity).
    /// Ba việc:
    /// 1. Thẻ nằm yên đủ lâu thì khoá: rung nhỏ của phép đo (nhất là khi đang di máy) bị bỏ qua, chỉ chỉnh rất chậm.
    ///    Lệch lớn liên tiếp vài lần mới mở khoá, nên một lần đo sai không làm thẻ giật.
    /// 2. Một lần đo nhảy xa bất thường (xa cả chỗ cũ lẫn chỗ đoán theo vận tốc) bị bỏ; lần đo sau vẫn nhảy cùng phía,
    ///    cách không quá quãng tay người đẩy kịp, thì nhận. Nhờ vậy thẻ bị đưa nhanh không đứng khựng rồi nhảy.
    /// 3. Khi thẻ đang di chuyển: lọc One Euro, giảm tin vào lần đo kém (marker nhỏ, sai số chiếu lại lớn, máy xoay
    ///    nhanh làm ảnh nhòe), và dự đoán vị trí theo vận tốc để bù độ trễ của bộ dò.
    /// </summary>
    public sealed class CardPoseFilter
    {
        public sealed class Settings
        {
            /// <summary>Mất thẻ lâu hơn thế này thì lần thấy lại đặt thẳng vị trí mới.</summary>
            public float SnapAfter = 0.6f;
            /// <summary>
            /// Điều kiện "nằm yên": mọi lần đo trong RestTime giây đều cách vị trí lúc bắt đầu đếm dưới RestPos (m)
            /// và RestAngle (độ). So với điểm mốc chứ không so với lần trước, nên thẻ trượt chậm vẫn không bị khoá.
            /// </summary>
            public float RestPos = 0.008f, RestAngle = 4f, RestTime = 0.35f;
            /// <summary>
            /// Đang khoá: lệch quá ngưỡng này UnlockFrames lần liên tiếp mới mở khoá. Ngưỡng nhỏ để lúc bắt đầu
            /// kéo thẻ không bị "dính rồi nhảy" (thử trên iPhone ngày 21/12: 1,2 cm là quá lớn).
            /// </summary>
            public float UnlockPos = 0.007f, UnlockAngle = 6f;
            public int UnlockFrames = 2;
            /// <summary>Đang khoá: tần số cắt rất thấp để sửa dần sai lệch nhỏ (Hz).</summary>
            public float DriftCutoff = 0.15f;
            /// <summary>
            /// Nhảy xa hơn OutlierJump (m) là nghi ngờ; lần đo sau cách lần nghi ngờ dưới OutlierConfirm cộng quãng thẻ đi
            /// được với tốc độ MaxCardSpeed (m/s) thì nhận.
            /// </summary>
            public float OutlierJump = 0.04f, OutlierConfirm = 0.015f, MaxCardSpeed = 2.5f;
            /// <summary>Thẻ đang chạy nhanh hơn thế này (m/s) thì ngưỡng nghi ngờ được nới theo quãng đường đi được.</summary>
            public float FastCard = 0.3f;
            /// <summary>Lọc One Euro: tần số cắt tối thiểu (Hz) và hệ số theo tốc độ cho vị trí (m/s) và góc (độ/s).</summary>
            public float MinCutoff = 1.5f, Beta = 25f, RotBeta = 0.06f;
            /// <summary>
            /// Lọc vận tốc: tần số cắt tối thiểu (Hz) và hệ số theo độ lệch vận tốc (Hz trên m/s). Tay đẩy đều thì vận tốc
            /// được làm mượt; vừa tăng tốc hoặc dừng thì theo ngay, nên dự đoán không trễ và không vọt quá chỗ dừng.
            /// </summary>
            public float VelMinCutoff = 1f, VelBeta = 12f;
            /// <summary>Máy xoay nhanh hơn thế này (độ/s) thì ảnh dễ nhòe, tư thế máy dễ lệch: giảm tin vào lần đo.</summary>
            public float FastCamera = 90f;
            /// <summary>Dự đoán theo vận tốc tối đa chừng này giây, chỉ khi thẻ chạy nhanh hơn PredictMinSpeed (m/s).</summary>
            public float MaxPredict = 0.08f, PredictMinSpeed = 0.05f;
            /// <summary>Lần đo mới lệch với chỗ đang hiển thị thì trải phần lệch ra với hằng số thời gian này (s), không nhảy.</summary>
            public float BlendTime = 0.02f;
        }

        public struct Measurement
        {
            public Vector3 Position;
            public Quaternion Rotation;
            /// <summary>Lúc chụp ảnh (không phải lúc nhận kết quả dò), giây.</summary>
            public float Time;
            /// <summary>Độ tin của lần đo, 0..1 (cỡ marker trên ảnh, số bit sửa, sai số chiếu lại).</summary>
            public float Quality;
            /// <summary>Tốc độ xoay của máy lúc chụp, độ/s.</summary>
            public float CameraAngularSpeed;
        }

        public readonly Settings S;
        public Vector3 Position { get; private set; }
        public Quaternion Rotation { get; private set; } = Quaternion.Identity;
        public Vector3 Velocity { get; private set; }
        public bool Initialized { get; private set; }
        public bool Locked { get; private set; }
        public float LastSeen { get; private set; } = -10f;
        public int Rejected { get; private set; }

        float _lastUpdate, _restSince = -1f, _pendingTime, _unlockTime;
        Vector3 _restPos, _lastRaw;
        Quaternion _restRot = Quaternion.Identity;
        int _unlockCount, _pendingCount;
        Vector3 _pendingPos, _unlockPos;
        // Vị trí đang hiển thị (Display) và phần lệch còn phải trải nốt.
        Vector3 _shown, _shownVelocity, _offset;
        float _shownTime;
        bool _haveShown, _measured;

        public CardPoseFilter(Settings settings = null) { S = settings ?? new Settings(); }

        /// <summary>Hướng pháp tuyến (+Y cục bộ) theo tư thế đã lọc.</summary>
        public Vector3 Normal => Vector3.Transform(Vector3.UnitY, Rotation);

        public bool RecentlySeen(float now) => Initialized && now - LastSeen < S.SnapAfter;

        /// <summary>Đưa một lần đo vào. Trả về false nếu lần đo bị bỏ (nhảy bất thường, hoặc lệch khi đang khoá).</summary>
        public bool Add(Measurement m)
        {
            if (!Initialized || m.Time - LastSeen > S.SnapAfter) { Reset(m); _haveShown = false; return true; }
            _measured = true;

            float dt = Math.Max(1e-3f, m.Time - _lastUpdate);
            float dPos = Vector3.Distance(m.Position, Position);
            float dAng = Angle(m.Rotation, Rotation);
            bool fastCam = m.CameraAngularSpeed > S.FastCamera;

            // Thẻ đang chạy nhanh thì đi xa giữa hai lần đo là bình thường: so cả với chỗ đoán theo vận tốc.
            float dExpected = Vector3.Distance(m.Position, _lastRaw + Velocity * dt);
            float jump = S.OutlierJump + (!Locked && Velocity.Length() > S.FastCard ? S.MaxCardSpeed * dt : 0f);
            if (dPos > jump && (Locked || dExpected > jump))
            {
                float gap = m.Time - _pendingTime, moved = Vector3.Distance(m.Position, _pendingPos);
                bool confirmed = _pendingCount > 0 && moved < S.OutlierConfirm + S.MaxCardSpeed * gap
                                 && Vector3.Dot(m.Position - Position, _pendingPos - Position) > 0f;
                if (!confirmed)
                {
                    _pendingPos = m.Position;
                    _pendingTime = m.Time;
                    _pendingCount = 1;
                    LastSeen = m.Time;   // vẫn thấy thẻ, chỉ bỏ vị trí đo
                    Rejected++;
                    return false;
                }
                // Thẻ bị dời thật. Hai lần đo cách nhau rõ thì thẻ còn đang chạy: giữ luôn vận tốc để dự đoán tiếp.
                var v = moved > S.OutlierConfirm ? (m.Position - _pendingPos) / Math.Max(1e-3f, gap) : Vector3.Zero;
                Reset(m);
                Velocity = v;
                return true;
            }
            _pendingCount = 0;

            if (Locked)
            {
                float k = fastCam ? 2f : 1f;
                if (dPos > S.UnlockPos * k || dAng > S.UnlockAngle * k)
                {
                    if (++_unlockCount < S.UnlockFrames)
                    {
                        _unlockPos = m.Position;
                        _unlockTime = m.Time;
                        LastSeen = m.Time;
                        Rejected++;
                        return false;
                    }
                    Locked = false;
                    _unlockCount = 0;
                    _restSince = -1f;
                    // Thẻ vừa bị kéo: lấy sẵn vận tốc để bộ lọc bắt kịp ngay, không trôi chậm.
                    Velocity = (m.Position - Position) / Math.Max(dt, S.UnlockFrames / 30f) * 0.5f;
                    _lastRaw = _unlockPos;
                    dt = Math.Max(1e-3f, m.Time - _unlockTime);
                    // rơi xuống lọc thường bên dưới
                }
                else
                {
                    _unlockCount = 0;
                    if (!fastCam)
                    {
                        float a = Alpha(S.DriftCutoff * Clamp01(m.Quality), dt);
                        Position = Vector3.Lerp(Position, m.Position, a);
                        Rotation = Quaternion.Slerp(Rotation, m.Rotation, a);
                    }
                    LastSeen = _lastUpdate = m.Time;
                    _lastRaw = m.Position;
                    return true;
                }
            }

            float q = Math.Max(0.2f, Clamp01(m.Quality)) * (fastCam ? 0.5f : 1f);
            // Vận tốc lấy từ hai lần đo liên tiếp (không từ vị trí đã lọc, vốn trễ hơn) để dự đoán không vượt quá.
            var rawVelocity = (m.Position - _lastRaw) / dt;
            float change = Vector3.Distance(rawVelocity, Velocity);
            float follow = Math.Max(Velocity.Length(), rawVelocity.Length());
            Velocity = Vector3.Lerp(Velocity, rawVelocity, Alpha(S.VelMinCutoff + S.VelBeta * change, dt));
            Position = Vector3.Lerp(Position, m.Position, Alpha((S.MinCutoff + S.Beta * follow) * q, dt));
            Rotation = Quaternion.Slerp(Rotation, m.Rotation, Alpha((S.MinCutoff + S.RotBeta * dAng / dt) * q, dt));

            if (_restSince >= 0f && Vector3.Distance(m.Position, _restPos) < S.RestPos && Angle(m.Rotation, _restRot) < S.RestAngle)
            {
                if (m.Time - _restSince >= S.RestTime) { Locked = true; Velocity = Vector3.Zero; }
            }
            else
            {
                _restSince = m.Time;
                _restPos = Position;
                _restRot = Rotation;
            }

            LastSeen = _lastUpdate = m.Time;
            _lastRaw = m.Position;
            return true;
        }

        /// <summary>Lần dò cho đúng ảnh cũ (camera chậm hơn khung vẽ): vẫn thấy thẻ, không có vị trí mới.</summary>
        public void Touch(float time) { if (Initialized && time > LastSeen && time - LastSeen < S.SnapAfter) LastSeen = time; }

        /// <summary>Vị trí hiển thị lúc now: thẻ đang chạy thì đẩy theo vận tốc để bù trễ, tối đa MaxPredict giây.</summary>
        public Vector3 PredictPosition(float now, float latency)
        {
            if (!Initialized || Locked || Velocity.Length() < S.PredictMinSpeed) return Position;
            float ahead = Math.Min(S.MaxPredict, Math.Max(0f, now - _lastUpdate + latency));
            return Position + Velocity * ahead;
        }

        /// <summary>
        /// Vị trí để vẽ, gọi một lần mỗi khung hình: PredictPosition cộng phần lệch đang tắt dần, nên khi có lần đo mới
        /// (nhất là sau vài khung mất marker vì ảnh nhòe) thẻ ảo lướt tới chỗ mới thay vì nhảy.
        /// </summary>
        public Vector3 Display(float now, float latency)
        {
            var target = PredictPosition(now, latency);
            float dt = now - _shownTime;
            if (!_haveShown || dt < 0f || dt > S.SnapAfter) _offset = Vector3.Zero;
            else
            {
                if (_measured) _offset = _shown + _shownVelocity * dt - target;
                _offset *= (float)Math.Exp(-dt / Math.Max(1e-3f, S.BlendTime));
            }
            _measured = false;
            bool moving = !Locked && Velocity.Length() >= S.PredictMinSpeed && now - _lastUpdate + latency < S.MaxPredict;
            _shownVelocity = moving ? Velocity : Vector3.Zero;
            _shown = target + _offset;
            _shownTime = now;
            _haveShown = true;
            return _shown;
        }

        void Reset(Measurement m)
        {
            Position = m.Position;
            Rotation = Quaternion.Normalize(m.Rotation);
            Velocity = Vector3.Zero;
            _lastRaw = m.Position;
            Initialized = true;
            Locked = false;
            _restSince = -1f;
            _unlockCount = 0;
            _pendingCount = 0;
            LastSeen = _lastUpdate = m.Time;
        }

        /// <summary>Góc giữa hai tư thế, độ.</summary>
        public static float Angle(Quaternion a, Quaternion b)
        {
            float d = Math.Min(1f, Math.Abs(Quaternion.Dot(Quaternion.Normalize(a), Quaternion.Normalize(b))));
            return (float)(2.0 * Math.Acos(d) * 180.0 / Math.PI);
        }

        /// <summary>Hệ số trộn của bộ lọc thông thấp bậc một với tần số cắt cutoff (Hz) và bước dt (s).</summary>
        public static float Alpha(float cutoff, float dt)
        {
            float tau = 1f / (2f * (float)Math.PI * Math.Max(1e-4f, cutoff));
            return 1f / (1f + tau / dt);
        }

        static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }
}
