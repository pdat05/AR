using UnityEngine;
#if VUFORIA_ENGINE
using Vuforia;
#endif

namespace MoleculeAR.AR
{
    /// <summary>
    /// Neo mô hình vào không gian thực. Bật Device Tracking của Vuforia (trên iPhone là ARKit) để camera
    /// có vị trí trong thế giới; mô hình đặt bằng tay giữ cố định trong thế giới, nên bỏ thẻ đi,
    /// quay camera chỗ khác rồi quay lại thì mô hình vẫn ở đúng chỗ.
    /// </summary>
    public static class WorldAnchors
    {
        static int _count;
        static bool _wasTracked;
        /// <summary>Tăng mỗi khi tracking thiết bị bị gián đoạn.</summary>
        public static int Epoch { get; private set; }
        public static string DeviceStatus { get; private set; } = "chưa bật";

        /// <summary>Gắn DevicePoseBehaviour vào camera AR (scene gốc chưa có).</summary>
        public static void EnsureDeviceTracking(Camera cam)
        {
#if VUFORIA_ENGINE
            if (cam == null) return;
            var vb = cam.GetComponent<VuforiaBehaviour>();
            if (vb == null) return;
            var dp = cam.GetComponent<DevicePoseBehaviour>();
            if (dp == null) dp = cam.gameObject.AddComponent<DevicePoseBehaviour>();
            dp.enabled = true;
            dp.OnTargetStatusChanged += (_, s) =>
            {
                // Mỗi lần rời TRACKED (mất định vị, relocalize, reset) thế giới có thể bị dời → tăng Epoch.
                if (s.Status != Status.TRACKED && _wasTracked) Epoch++;
                _wasTracked = s.Status == Status.TRACKED;
                DeviceStatus = s.Status + "/" + s.StatusInfo;
                Debug.Log("[Anchor] Device pose: " + DeviceStatus);
            };
#endif
        }

        public static bool DeviceTracked
        {
            get
            {
#if VUFORIA_ENGINE
                var vb = VuforiaBehaviour.Instance;
                var dp = vb != null ? vb.DevicePoseBehaviour : null;
                return dp != null && dp.enabled && dp.TargetStatus.Status == Status.TRACKED;
#else
                return false;
#endif
            }
        }

        /// <summary>
        /// Tạo điểm neo trong hệ tọa độ thế giới của Unity. Khi Device Tracking đang TRACKED, Vuforia di chuyển
        /// camera còn thế giới đứng yên, nên một GameObject đặt cố định là đứng yên so với căn phòng.
        /// Không dùng AnchorBehaviour của Vuforia: nó hiểu vị trí theo hệ tọa độ riêng (camera ở gốc), trong khi
        /// camera Unity bắt đầu ở (0, 1, -10) → mô hình bị đẩy ra xa ~10 m sau khi thả.
        /// </summary>
        public static Transform Create(Vector3 position, Quaternion rotation)
        {
            var go = new GameObject("Placed" + (++_count));
            go.transform.SetPositionAndRotation(position, rotation);
            return go.transform;
        }

        public static void Destroy(Transform anchor)
        {
            if (anchor != null) UnityEngine.Object.Destroy(anchor.gameObject);
        }
    }
}
