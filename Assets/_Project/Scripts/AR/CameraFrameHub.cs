using System;
using UnityEngine;
#if VUFORIA_ENGINE
using Vuforia;
#endif

namespace MoleculeAR.AR
{
    /// <summary>
    /// Lấy khung hình camera của Vuforia một lần mỗi khung hình rồi chia cho các bộ nhận diện (bàn tay, ArUco).
    /// Đọc ảnh và vị trí camera cùng một lúc (LateUpdate, sau khi Vuforia đã cập nhật) để ảnh và tư thế camera
    /// khớp nhau; tư thế camera được lưu theo số khung hình, bộ nhận diện chạy ở luồng nền trả kết quả về sau
    /// vẫn tra được camera lúc chụp ảnh đó.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public sealed class CameraFrameHub : MonoBehaviour
    {
        public struct Frame
        {
            public IntPtr Pixels;
            public int Width, Height, Stride, Channels;
            public int Id;
            /// <summary>Thông số trong theo pixel của ảnh này (ảnh cảm biến, chưa xoay).</summary>
            public float Fx, Fy, Cx, Cy;
            public bool HasIntrinsics;
            /// <summary>CGImagePropertyOrientation để xoay ảnh về chiều màn hình (6 = máy dựng đứng).</summary>
            public int Orientation;
        }

        public static CameraFrameHub Instance { get; private set; }

        public static CameraFrameHub Ensure()
        {
            if (Instance != null) return Instance;
            return new GameObject("CameraFrames").AddComponent<CameraFrameHub>();
        }

        /// <summary>Gọi trong LateUpdate với khung hình mới; con trỏ ảnh chỉ hợp lệ trong lúc gọi.</summary>
        public event Action<Frame> OnFrame;
        public string Status { get; private set; } = "";
        public int FrameId => _id;

        const int Ring = 64;
        readonly int[] _ringId = new int[Ring];
        readonly Vector3[] _ringPos = new Vector3[Ring];
        readonly Quaternion[] _ringRot = new Quaternion[Ring];
        int _id;
        bool _formatSet, _loggedImage, _loggedK;
        int _missing;
#if VUFORIA_ENGINE
        Vuforia.PixelFormat _format = Vuforia.PixelFormat.RGB888;
#endif

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            for (int i = 0; i < Ring; i++) _ringId[i] = -1;
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        /// <summary>Vị trí camera Unity lúc chụp khung hình id (nếu còn trong bộ nhớ vòng).</summary>
        public bool TryGetCameraPose(int id, out Vector3 position, out Quaternion rotation)
        {
            int k = ((id % Ring) + Ring) % Ring;
            if (id >= 0 && _ringId[k] == id) { position = _ringPos[k]; rotation = _ringRot[k]; return true; }
            position = default; rotation = Quaternion.identity;
            return false;
        }

        void LateUpdate()
        {
#if VUFORIA_ENGINE
            if (OnFrame == null) return;
            if (VuforiaApplication.Instance == null || !VuforiaApplication.Instance.IsRunning || VuforiaBehaviour.Instance == null) return;
            var cam = VuforiaBehaviour.Instance.CameraDevice;
            var unityCam = Camera.main;
            if (cam == null || unityCam == null) return;
            if (!_formatSet)
            {
                // Ảnh màu giúp Vision nhận tay chuẩn hơn; máy không hỗ trợ thì lùi về ảnh xám (ArUco dùng được cả hai).
                _format = Vuforia.PixelFormat.RGB888;
                _formatSet = cam.SetFrameFormat(_format, true);
                if (!_formatSet)
                {
                    _format = Vuforia.PixelFormat.GRAYSCALE;
                    _formatSet = cam.SetFrameFormat(_format, true);
                }
                Status = _formatSet ? "Ảnh " + (_format == Vuforia.PixelFormat.RGB888 ? "màu" : "xám") : "Không lấy được ảnh camera";
                Debug.Log("[Cam] SetFrameFormat " + _format + ": " + _formatSet);
                if (!_formatSet) return;
            }
            var img = cam.GetCameraImage(_format);
            if (img == null || img.PixelBufferPtr == IntPtr.Zero || img.Width <= 0)
            {
                if (_format == Vuforia.PixelFormat.RGB888 && ++_missing > 60)
                {
                    cam.SetFrameFormat(Vuforia.PixelFormat.RGB888, false);
                    _format = Vuforia.PixelFormat.GRAYSCALE;
                    _formatSet = cam.SetFrameFormat(_format, true);
                    _missing = 0;
                    Status = "Ảnh xám";
                    Debug.Log("[Cam] Không có ảnh màu, đổi sang ảnh xám");
                }
                return;
            }
            _missing = 0;
            int channels = _format == Vuforia.PixelFormat.RGB888 ? 3 : 1;
            var f = new Frame
            {
                Pixels = img.PixelBufferPtr,
                Width = img.Width,
                Height = img.Height,
                Stride = img.Stride > 0 ? img.Stride : img.Width * channels,
                Channels = channels,
                Id = ++_id,
                Orientation = OrientationFor(img.Width, img.Height),
            };
            if (!_loggedImage)
            {
                _loggedImage = true;
                Debug.Log($"[Cam] Ảnh camera {img.Width}x{img.Height} stride {img.Stride}, màn hình {Screen.width}x{Screen.height}, xoay {f.Orientation}");
            }
            FillIntrinsics(cam, unityCam, ref f);

            int k = f.Id % Ring;
            _ringId[k] = f.Id;
            _ringPos[k] = unityCam.transform.position;
            _ringRot[k] = unityCam.transform.rotation;
            OnFrame(f);
#endif
        }

#if VUFORIA_ENGINE
        void FillIntrinsics(CameraDevice cam, Camera unityCam, ref Frame f)
        {
            float fx = 0, fy = 0, cx = 0, cy = 0;
            try
            {
                var k = cam.GetCameraIntrinsics();
                var size = k.Size;
                if (size.x > 0 && size.y > 0 && k.FocalLength.x > 0)
                {
                    float sx = f.Width / size.x, sy = f.Height / size.y;
                    bool swapped = (size.x > size.y) != (f.Width > f.Height);
                    if (swapped)
                    {
                        // Thông số đã xoay theo màn hình: đổi trục cho khớp ảnh cảm biến.
                        sx = f.Width / size.y; sy = f.Height / size.x;
                        fx = k.FocalLength.y * sx; fy = k.FocalLength.x * sy;
                        cx = k.PrincipalPoint.y * sx; cy = k.PrincipalPoint.x * sy;
                    }
                    else
                    {
                        fx = k.FocalLength.x * sx; fy = k.FocalLength.y * sy;
                        cx = k.PrincipalPoint.x * sx; cy = k.PrincipalPoint.y * sy;
                    }
                    if (!_loggedK)
                    {
                        _loggedK = true;
                        Debug.Log($"[Cam] Intrinsics size {size.x}x{size.y} f ({k.FocalLength.x:0.0}, {k.FocalLength.y:0.0}) c ({k.PrincipalPoint.x:0.0}, {k.PrincipalPoint.y:0.0}) " +
                                  $"fov {k.FieldOfViewInDeg.x:0.0}x{k.FieldOfViewInDeg.y:0.0} méo {k.DistortionMode} → ảnh {f.Width}x{f.Height}: f ({fx:0.0}, {fy:0.0}) c ({cx:0.0}, {cy:0.0})");
                    }
                }
            }
            catch (Exception ex)
            {
                if (!_loggedK) { _loggedK = true; Debug.LogWarning("[Cam] Không đọc được intrinsics: " + ex.Message); }
            }
            if (fx <= 0)
            {
                // Dự phòng: suy từ góc nhìn của camera Unity (máy dựng đứng: chiều dọc màn hình ứng với chiều ngang ảnh cảm biến).
                float along = f.Orientation >= 5 ? f.Width : f.Height;
                fx = fy = along * 0.5f / Mathf.Tan(unityCam.fieldOfView * 0.5f * Mathf.Deg2Rad);
                cx = f.Width * 0.5f; cy = f.Height * 0.5f;
            }
            f.Fx = fx; f.Fy = fy; f.Cx = cx; f.Cy = cy;
            f.HasIntrinsics = true;
        }
#endif

        /// <summary>
        /// Chiều xoay ảnh camera sau (CGImagePropertyOrientation): cảm biến nằm ngang,
        /// máy dựng đứng thì ảnh phải xoay phải (.right = 6), úp ngược (.left = 8).
        /// </summary>
        public static int OrientationFor(int w, int h)
        {
            bool landscapeImage = w > h;
            switch (Screen.orientation)
            {
                case ScreenOrientation.Portrait: return landscapeImage ? 6 : 1;
                case ScreenOrientation.PortraitUpsideDown: return landscapeImage ? 8 : 3;
                case ScreenOrientation.LandscapeRight: return 3;
                default: return 1;
            }
        }
    }
}
