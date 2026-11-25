using System;
using System.Collections.Generic;

namespace MoleculeAR.Core
{
    /// <summary>
    /// Chống nhấp nháy (mục 8.1): kết quả của một nhóm chỉ đổi khi kết quả mới giữ ổn định 0,5 giây.
    /// Nhóm được nhận diện theo khóa (mã thẻ đã sắp xếp).
    /// </summary>
    public sealed class ResultStabilizer
    {
        public float StableSeconds = 0.5f;

        sealed class Entry
        {
            public ValidationResult Shown;
            public ValidationResult Pending;
            public float PendingSince;
            public float LastTouched;
        }

        readonly Dictionary<string, Entry> _entries = new Dictionary<string, Entry>(StringComparer.Ordinal);

        /// <summary>Số lần kết quả hiển thị đổi (chỉ số của thí nghiệm TR-2).</summary>
        public int ShownChanges { get; private set; }

        public event Action<string, ValidationResult> ResultChanged;

        /// <summary>Đưa kết quả thô; trả về kết quả đã ổn định (null nếu nhóm mới chưa đủ 0,5 giây).</summary>
        public ValidationResult Push(string key, ValidationResult raw, float now)
        {
            if (!_entries.TryGetValue(key, out var e))
            {
                e = new Entry { Pending = raw, PendingSince = now };
                _entries[key] = e;
            }
            e.LastTouched = now;

            if (e.Pending == null || e.Pending.StableKey != raw.StableKey)
            {
                e.Pending = raw;
                e.PendingSince = now;
            }
            else
            {
                e.Pending = raw; // cập nhật đồ thị mới nhất, cùng khóa
            }

            if (e.Shown != null && e.Shown.StableKey == raw.StableKey)
            {
                e.Shown = raw;
            }
            else if (now - e.PendingSince + 1e-4f >= StableSeconds)
            {
                e.Shown = raw;
                ShownChanges++;
                ResultChanged?.Invoke(key, raw);
            }
            return e.Shown;
        }

        /// <summary>Xóa các nhóm không còn xuất hiện ở chu kỳ hiện tại.</summary>
        public void Sweep(float now, float maxAge = 0.25f)
        {
            var dead = new List<string>();
            foreach (var kv in _entries) if (now - kv.Value.LastTouched > maxAge) dead.Add(kv.Key);
            foreach (var k in dead) _entries.Remove(k);
        }

        public void Clear()
        {
            _entries.Clear();
            ShownChanges = 0;
        }
    }

    /// <summary>
    /// Xoay mô hình theo yaw của thẻ trung tâm (mục 8.5): lưu gốc khi Valid, bỏ qua lệch dưới 3°, nội suy 0,15.
    /// </summary>
    public sealed class YawTracker
    {
        public float DeadZoneDegrees = 3f;
        public float Smoothing = 0.15f;

        float? _baseYaw;
        float _target;
        public float Current { get; private set; }

        public bool HasBase => _baseYaw.HasValue;

        public void SetBase(float yawDegrees)
        {
            _baseYaw = yawDegrees;
            _target = 0f;
            Current = 0f;
        }

        public void Reset() { _baseYaw = null; _target = 0; Current = 0; }

        /// <summary>Cập nhật bằng yaw đo được của thẻ, trả về góc áp vào trục Y của mô hình.</summary>
        public float Update(float yawDegrees)
        {
            if (!_baseYaw.HasValue) SetBase(yawDegrees);
            float delta = DeltaAngle(_baseYaw.Value, yawDegrees);
            if (Math.Abs(DeltaAngle(_target, delta)) >= DeadZoneDegrees) _target = delta;
            Current += DeltaAngle(Current, _target) * Smoothing;
            return Current;
        }

        public static float DeltaAngle(float from, float to)
        {
            float d = (to - from) % 360f;
            if (d > 180f) d -= 360f;
            if (d < -180f) d += 360f;
            return d;
        }
    }

    /// <summary>Trạng thái hiển thị khi mất thẻ giữa chừng (mục 8.6).</summary>
    public enum LostCardStage { Visible, Holding, Fading, Dissolved }

    public static class LostCardPolicy
    {
        public const float HoldSeconds = 0.3f;
        public const float DissolveSeconds = 2.0f;

        public static LostCardStage Stage(float secondsSinceLost)
        {
            if (secondsSinceLost <= 0f) return LostCardStage.Visible;
            if (secondsSinceLost < HoldSeconds) return LostCardStage.Holding;
            if (secondsSinceLost <= DissolveSeconds) return LostCardStage.Fading;
            return LostCardStage.Dissolved;
        }
    }
}
