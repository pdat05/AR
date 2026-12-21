using System;
using System.Numerics;

namespace MoleculeAR.Core
{
    /// <summary>
    /// Làm mượt tư thế một thẻ ArUco trong hệ thế giới (C# thuần, dùng System.Numerics để kiểm thử ngoài Unity).
    /// Ba việc:
    /// 1. Thẻ nằm yên đủ lâu thì khoá: rung nhỏ của phép đo (nhất là khi đang di máy) bị bỏ qua, chỉ chỉnh rất chậm.
    ///    Lệch lớn liên tiếp vài lần mới mở khoá, nên một lần đo sai không làm thẻ giật.
    /// 2. Một lần đo nhảy xa bất thường bị bỏ; phải có lần đo thứ hai cùng chỗ mới coi là thẻ đã bị dời.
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
            /// <summary>Nhảy xa hơn thế này (m) là nghi ngờ; lần đo sau cách lần nghi ngờ dưới OutlierConfirm thì nhận.</summary>
            public float OutlierJump = 0.04f, OutlierConfirm = 0.015f;
            /// <summary>Lọc One Euro: tần số cắt tối thiểu (Hz) và hệ số theo tốc độ cho vị trí (m/s) và góc (độ/s).</summary>
            public float MinCutoff = 1.5f, Beta = 25f, RotBeta = 0.06f;
            /// <summary>Máy xoay nhanh hơn thế này (độ/s) thì ảnh dễ nhòe, tư thế máy dễ lệch: giảm tin vào lần đo.</summary>
            public float FastCamera = 90f;
            /// <summary>Dự đoán theo vận tốc tối đa chừng này giây, chỉ khi thẻ chạy nhanh hơn PredictMinSpeed (m/s).</summary>
            public float MaxPredict = 0.05f, PredictMinSpeed = 0.05f;
        }

        public struct Measurement
        {
            public Vector3 Position;
            public Quaternion Rotation;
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

        float _lastUpdate, _restSince = -1f;
        Vector3 _restPos, _lastRaw;
        Quaternion _restRot = Quaternion.Identity;
        int _unlockCount, _pendingCount;
        Vector3 _pendingPos;

        public CardPoseFilter(Settings settings = null) { S = settings ?? new Settings(); }

        /// <summary>Hướng pháp tuyến (+Y cục bộ) theo tư thế đã lọc.</summary>
        public Vector3 Normal => Vector3.Transform(Vector3.UnitY, Rotation);

        public bool RecentlySeen(float now) => Initialized && now - LastSeen < S.SnapAfter;

        /// <summary>Đưa một lần đo vào. Trả về false nếu lần đo bị bỏ (nhảy bất thường, hoặc lệch khi đang khoá).</summary>
        public bool Add(Measurement m)
        {
            if (!Initialized || m.Time - LastSeen > S.SnapAfter) { Reset(m); return true; }

            float dt = Math.Max(1e-3f, m.Time - _lastUpdate);
            float dPos = Vector3.Distance(m.Position, Position);
            float dAng = Angle(m.Rotation, Rotation);
            bool fastCam = m.CameraAngularSpeed > S.FastCamera;

            if (dPos > S.OutlierJump)
            {
                if (_pendingCount > 0 && Vector3.Distance(m.Position, _pendingPos) < S.OutlierConfirm) _pendingCount++;
                else { _pendingPos = m.Position; _pendingCount = 1; }
                if (_pendingCount < 2)
                {
                    LastSeen = m.Time;   // vẫn thấy thẻ, chỉ bỏ vị trí đo
                    Rejected++;
                    return false;
                }
                Reset(m);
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
                        LastSeen = m.Time;
                        Rejected++;
                        return false;
                    }
                    Locked = false;
                    _unlockCount = 0;
                    _restSince = -1f;
                    // Thẻ vừa bị kéo: lấy sẵn vận tốc theo độ lệch để bộ lọc bắt kịp ngay, không trôi chậm.
                    Velocity = (m.Position - Position) / Math.Max(dt, S.UnlockFrames / 30f) * 0.5f;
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
            Velocity = Vector3.Lerp(Velocity, (m.Position - _lastRaw) / dt, Alpha(1f, dt));
            Position = Vector3.Lerp(Position, m.Position, Alpha((S.MinCutoff + S.Beta * Velocity.Length()) * q, dt));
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

        /// <summary>Vị trí hiển thị lúc now: thẻ đang chạy thì đẩy theo vận tốc để bù trễ, tối đa MaxPredict giây.</summary>
        public Vector3 PredictPosition(float now, float latency)
        {
            if (!Initialized || Locked || Velocity.Length() < S.PredictMinSpeed) return Position;
            float ahead = Math.Min(S.MaxPredict, Math.Max(0f, now - _lastUpdate + latency));
            return Position + Velocity * ahead;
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
