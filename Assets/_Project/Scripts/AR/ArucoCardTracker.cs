using System;
using System.Linq;
using System.Runtime.InteropServices;
using MoleculeAR.Core;
using MoleculeAR.View;
using UnityEngine;
using UnityEngine.Rendering;
using SN = System.Numerics;

namespace MoleculeAR.AR
{
    /// <summary>
    /// Theo dõi 21 thẻ bằng marker ArUco (DICT_4X4_50, cạnh 5 cm, id theo thứ tự CardCatalog.All).
    /// Bộ dò chạy native ở luồng nền trên khung hình camera của Vuforia, trả về 6 bậc tự do của từng marker
    /// trong hệ camera; script đổi sang hệ thế giới của Unity bằng vị trí camera lúc chụp (Vuforia + ARKit),
    /// nên thẻ nằm yên trên bàn thì đứng yên trong thế giới dù máy di chuyển.
    /// Mỗi thẻ là một GameObject có AtomCard/MoleculeCard như Image Target cũ: mặt thẻ là mặt phẳng XZ cục bộ,
    /// +Y là pháp tuyến hướng ra khỏi mặt thẻ, +Z hướng về mép trên (dòng chữ tên chất).
    /// Thẻ đang thấy được phủ mặt thẻ ảo (CardFace) che kín marker, như video mẫu.
    /// Trục tọa độ vẽ trên thẻ như OpenCV: X đỏ, Y xanh lá (mép trên), Z xanh dương (pháp tuyến).
    /// </summary>
    [DefaultExecutionOrder(-50)]   // đặt vị trí thẻ trước khi GameModeManager đặt khung và mô hình, để cả ba cùng một khung hình
    public sealed class ArucoCardTracker : MonoBehaviour
    {
        /// <summary>Cạnh marker in trên thẻ (phần đen), mét.</summary>
        public const float MarkerMeters = 0.05f;
        const int PerMarker = 36, MaxMarkers = 32;
        /// <summary>Không thấy lâu hơn thế này thì báo mất thẻ.</summary>
        const float LostAfter = 0.25f;
        /// <summary>
        /// Mặt thẻ ảo còn giữ chừng này giây sau khi mất marker (ngón tay che mép marker, nhòe do rung tay),
        /// để thẻ không chớp tắt. Chỉ là hiển thị: trạng thái thấy thẻ cho phần ghép vẫn theo LostAfter.
        /// </summary>
        const float FaceHold = 0.6f;
        /// <summary>
        /// Thẻ đã nằm yên (bộ lọc đang khoá) mà mất marker thì thường là do tay che một phần: giữ thẻ ở chỗ cũ
        /// chừng này giây, cả cho phần ghép lẫn mặt thẻ ảo, thay vì báo mất sau 0,25 s. Thẻ bị nhấc đi thường
        /// đã chạy (mở khoá) trước khi mất nên không bị giữ lại.
        /// </summary>
        const float LockedHold = 1f;

#if (UNITY_IOS || UNITY_ANDROID) && !UNITY_EDITOR
#if UNITY_IOS
        const string Lib = "__Internal";
#else
        const string Lib = "aruco";   // Assets/Plugins/Android/libs/arm64-v8a/libaruco.so
#endif
        [DllImport(Lib)] static extern int Aruco_Submit(IntPtr pixels, int width, int height, int stride, int channels,
                                                                 float fx, float fy, float cx, float cy, float markerSize, int tag);
        [DllImport(Lib)] static extern int Aruco_Get(float[] output, int maxMarkers, out int tag, out float ms);
        [DllImport(Lib)] static extern int Aruco_IsBusy();
        [DllImport(Lib)] static extern void Aruco_Stats(out int quads, out int decoded);
        const bool Native = true;
#if UNITY_IOS
        [DllImport(Lib)] static extern int Aruco_ThermalState();
        [DllImport(Lib)] static extern void Aruco_ScanInfo(out int fullCount, out int roiCount, out float fullMs, out float roiMs);
#else
        static int Aruco_ThermalState() => -1;   // libaruco.so chưa có hai hàm này (bản Android quét toàn ảnh mỗi lần)
        static void Aruco_ScanInfo(out int fullCount, out int roiCount, out float fullMs, out float roiMs) { fullCount = roiCount = 0; fullMs = roiMs = 0; }
#endif
#else
        static int Aruco_Submit(IntPtr pixels, int width, int height, int stride, int channels, float fx, float fy, float cx, float cy, float markerSize, int tag) => 0;
        static int Aruco_Get(float[] output, int maxMarkers, out int tag, out float ms) { tag = -1; ms = 0; return 0; }
        static int Aruco_IsBusy() => 0;
        static void Aruco_Stats(out int quads, out int decoded) { quads = 0; decoded = 0; }
        static int Aruco_ThermalState() => -1;
        static void Aruco_ScanInfo(out int fullCount, out int roiCount, out float fullMs, out float roiMs) { fullCount = roiCount = 0; fullMs = roiMs = 0; }
        const bool Native = false;
#endif

        public static ArucoCardTracker Instance { get; private set; }
        public static bool Supported => Native;

        /// <summary>
        /// Vẽ trục tọa độ và khung marker lên thẻ đang thấy, để kiểm tra pose. Mặc định tắt; bật bằng nút bia
        /// (lưu giữa các lần mở app). Khóa mới "aruco_axes_v2" để máy đã bật ở bản trước cũng về tắt.
        /// </summary>
        public static bool ShowAxes
        {
            get => PlayerPrefs.GetInt("aruco_axes_v2", 0) == 1;
            set { PlayerPrefs.SetInt("aruco_axes_v2", value ? 1 : 0); PlayerPrefs.Save(); }
        }

        public int VisibleCount { get; private set; }
        public int LockedCount { get; private set; }
        public int FramesPerSecond { get; private set; }
        public float LastMs { get; private set; }
        /// <summary>Mức nóng của máy theo iOS: 0 bình thường, 1 hơi ấm, 2 nóng (serious), 3 rất nóng; -1 không đọc được.</summary>
        public int ThermalState { get; private set; } = -1;
        /// <summary>
        /// Gửi 1 trong N khung hình cho bộ dò: 1 bình thường và khi nóng (mức 2), 2 khi rất nóng (mức 3).
        /// Từ khi dò quanh chỗ cũ, mỗi lần dò chỉ còn vài ms nên giảm khung hình vẽ hiệu quả hơn bỏ khung dò.
        /// </summary>
        public int SubmitEvery { get; private set; } = 1;
        /// <summary>Tốc độ xoay của máy, độ/s (đã làm mượt).</summary>
        public float CameraAngularSpeed { get; private set; }

        sealed class Card
        {
            public string Id;
            public TrackedCard Comp;
            public Transform T;
            public GameObject Gizmo;
            public CardFace Face;
            public readonly CardPoseFilter Filter = new CardPoseFilter();
            public readonly NewCardGate Gate = new NewCardGate();
            public readonly float[] Corners = new float[8];   // 4 góc marker của lần đo trước, để nhận ra ảnh trùng
            public float LastSeen => Filter.LastSeen;
        }

        Card[] _cards;
        readonly float[] _buf = new float[MaxMarkers * PerMarker];
        // Thời điểm gửi từng khung hình (theo số khung, vòng 64), để lần đo mang đúng lúc chụp ảnh.
        readonly float[] _submitTime = new float[64];
        int _lastTag = -1, _fpsCount, _rejected, _ghosts;
        float _fpsStart, _nextLog, _nextThermal;
        Quaternion _lastCamRot;
        bool _haveCamRot;
        CameraFrameHub _hub;

        void Awake()
        {
            Instance = this;
            var ids = CardCatalog.All.ToArray();
            _cards = new Card[ids.Length];
            for (int i = 0; i < ids.Length; i++)
            {
                string id = ids[i];
                var go = new GameObject(id);
                go.transform.SetParent(transform, false);
                TrackedCard comp = id.StartsWith("M-") ? go.AddComponent<MoleculeCard>() : (TrackedCard)go.AddComponent<AtomCard>();
                comp.CardId = id;
                _cards[i] = new Card { Id = id, Comp = comp, T = go.transform, Gizmo = BuildGizmo(go.transform), Face = CardFace.CreateForCard(go.transform, id) };
                _cards[i].Gizmo.SetActive(false);
                _cards[i].Face.SetVisible(false);
            }
            Debug.Log($"[Aruco] {ids.Length} thẻ, marker {MarkerMeters * 100:0} cm, native {Native}: " +
                      string.Join(", ", ids.Select((id, i) => $"{i}={id}")));
            if (Native && GetComponent<PerfMonitor>() == null) gameObject.AddComponent<PerfMonitor>();
        }

        void OnEnable()
        {
            _hub = CameraFrameHub.Ensure();
            _hub.OnFrame += Submit;
        }

        void OnDisable()
        {
            if (_hub != null) _hub.OnFrame -= Submit;
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        void Submit(CameraFrameHub.Frame f)
        {
            if (!Native || !f.HasIntrinsics || Aruco_IsBusy() != 0) return;
            // Máy rất nóng thì dò thưa khung hình hơn để giảm tải CPU; thẻ nằm yên đã được khoá nên không thấy khác.
            if (SubmitEvery > 1 && f.Id % SubmitEvery != 0) return;
            _submitTime[f.Id % _submitTime.Length] = Time.time;
            Aruco_Submit(f.Pixels, f.Width, f.Height, f.Stride, f.Channels, f.Fx, f.Fy, f.Cx, f.Cy, MarkerMeters, f.Id);
        }

        void Update()
        {
            float now = Time.time;
            TrackCameraMotion();
            if (now >= _nextThermal)
            {
                _nextThermal = now + 1f;
                int th = Aruco_ThermalState();
                if (th != ThermalState)
                {
                    ThermalState = th;
                    SubmitEvery = th >= 3 ? 2 : 1;
                    Application.targetFrameRate = th >= 2 ? 30 : 60;
                    Debug.Log($"[Aruco] Mức nóng {th}: dò 1/{SubmitEvery} khung hình, vẽ {Application.targetFrameRate} khung/s");
                }
            }
            int n = Aruco_Get(_buf, MaxMarkers, out int tag, out float ms);
            if (tag >= 0 && tag != _lastTag)
            {
                _lastTag = tag;
                LastMs = ms;
                _fpsCount++;
                if (now - _fpsStart >= 1f) { FramesPerSecond = _fpsCount; _fpsCount = 0; _fpsStart = now; }
                if (_hub != null && _hub.TryGetCameraPose(tag, out var camPos, out var camRot))
                    for (int i = 0; i < n; i++) Apply(i * PerMarker, camPos, camRot, Mathf.Min(now, _submitTime[tag % _submitTime.Length]));
            }

            bool axes = ShowAxes;
            int visible = 0, locked = 0;
            foreach (var c in _cards)
            {
                bool held = c.Filter.Locked;
                bool tracked = now - c.LastSeen < (held ? LockedHold : LostAfter);
                c.Comp.ExternalTracked = tracked;
                if (c.Gizmo.activeSelf != (tracked && axes)) c.Gizmo.SetActive(tracked && axes);
                // Thấy marker thì thẻ "biến" thành thẻ hóa học ảo. Khi bật trục kiểm tra pose thì để lộ marker để so khung.
                c.Face.SetVisible(now - c.LastSeen < (held ? LockedHold : FaceHold) && !axes);
                if (tracked)
                {
                    // Ảnh nền đang hiện chụp ở khung hình này, lần đo thì từ ảnh trước đó: bộ lọc bù đúng khoảng chênh.
                    visible++;
                    if (c.Filter.Locked) locked++;
                    c.T.SetPositionAndRotation(ToUnity(c.Filter.Display(now, 0f)), ToUnity(c.Filter.Rotation));
                    // Báo ngay, không đợi LateUpdate của thẻ: khung và mô hình đặt trong khung hình này sẽ khớp với mặt thẻ.
                    CardRegistry.Instance?.Report(c.Id, true, c.T.position, c.T.rotation);
                }
            }
            VisibleCount = visible;
            LockedCount = locked;

            if (now >= _nextLog)
            {
                _nextLog = now + 2f;
                Aruco_Stats(out int quads, out int decoded);
                Aruco_ScanInfo(out int fullN, out int roiN, out float fullMs, out float roiMs);
                var cam = Camera.main != null ? Camera.main.transform.position : Vector3.zero;
                Debug.Log($"[Aruco] {FramesPerSecond} lần dò/s · {LastMs:0.0} ms · tứ giác {quads} · đọc mã {decoded} · pose {n} · bỏ {_rejected} · chưa xác nhận {_ghosts}" +
                          $" · lọc bỏ {_cards.Sum(c => c.Filter.Rejected)} · khoá {locked} · máy xoay {CameraAngularSpeed:0}°/s" +
                          $" · quét toàn ảnh {fullN} lần {fullMs:0.0} ms, quét vùng {roiN} lần {roiMs:0.0} ms · thấy " +
                          (visible == 0 ? "0" : string.Join(", ", _cards.Where(c => now - c.LastSeen < LostAfter)
                              .Select(c => $"{c.Id} cách {Vector3.Distance(ToUnity(c.Filter.Position), cam):0.00} m"))));
            }
        }

        void TrackCameraMotion()
        {
            var cam = Camera.main;
            if (cam == null) return;
            var r = cam.transform.rotation;
            if (_haveCamRot && Time.deltaTime > 1e-4f)
            {
                float speed = Quaternion.Angle(_lastCamRot, r) / Time.deltaTime;
                CameraAngularSpeed = Mathf.Lerp(CameraAngularSpeed, speed, 0.5f);
            }
            _lastCamRot = r;
            _haveCamRot = true;
        }

        static Vector3 ToUnity(SN.Vector3 v) => new Vector3(v.X, v.Y, v.Z);
        static Quaternion ToUnity(SN.Quaternion q) => new Quaternion(q.X, q.Y, q.Z, q.W);
        static SN.Vector3 ToNum(Vector3 v) => new SN.Vector3(v.x, v.y, v.z);
        static SN.Quaternion ToNum(Quaternion q) => new SN.Quaternion(q.x, q.y, q.z, q.w);

        /// <summary>
        /// Độ tin của một lần đo, 0..1: marker càng nhỏ trên ảnh, càng phải sửa bit, sai số chiếu lại càng lớn
        /// thì tư thế càng rung, nên bộ lọc tin ít hơn.
        /// </summary>
        float Quality(int o, float err)
        {
            float side = Side(o);
            float q = Mathf.Clamp(side / 100f, 0.3f, 1f);
            // Sai số tính theo cỡ marker: lệch 2 px trên marker 300 px là nhỏ, không được làm thẻ ảo đi chậm lại.
            err *= 100f / Mathf.Max(100f, side);
            if (_buf[o + 1] > 0.5f) q *= 0.6f;
            return q / (1f + 0.5f * Mathf.Max(0f, err));
        }

        /// <summary>Hệ camera OpenCV (ảnh cảm biến nằm ngang, x phải y xuống) → hệ camera Unity khi máy dựng đứng.</summary>
        static Vector3 M(float x, float y, float z) => new Vector3(-y, -x, z);

        struct Candidate
        {
            public Vector3 Pos, Normal;
            public Quaternion Rot;
            public float Err;
            public bool FacesCamera;
        }

        Candidate Read(int b, Vector3 camPos, Quaternion camRot)
        {
            var R = _buf;
            var yAxis = M(R[b + 1], R[b + 4], R[b + 7]);
            var zAxis = M(R[b + 2], R[b + 5], R[b + 8]);
            var t = M(R[b + 9], R[b + 10], R[b + 11]);
            var c = new Candidate { Err = R[b + 12] };
            // Mặt có marker phải quay về phía camera (pháp tuyến ngược hướng tia nhìn).
            c.FacesCamera = Vector3.Dot(zAxis, t) < 0f && t.z > 0f;
            c.Pos = camPos + camRot * t;
            c.Normal = camRot * zAxis;
            c.Rot = Quaternion.LookRotation(camRot * yAxis, c.Normal);
            return c;
        }

        /// <summary>Thẻ mới phải được xác nhận trước khi hiện, để hoa văn đọc nhầm không thành thẻ ma (NewCardGate).</summary>
        bool PassGate(Card card, int o, float now)
        {
            float x = 0f, y = 0f;
            for (int k = 0; k < 4; k++) { x += _buf[o + 2 + 2 * k] * 0.25f; y += _buf[o + 3 + 2 * k] * 0.25f; }
            return card.Gate.Accept(Mathf.RoundToInt(_buf[o + 1]), _buf[o + 22], x, y, Side(o), now);
        }

        /// <summary>Cạnh trung bình của marker trên ảnh, pixel.</summary>
        float Side(int o)
        {
            var R = _buf;
            float side = 0f;
            for (int k = 0; k < 4; k++)
            {
                int a = o + 2 + 2 * k, b = o + 2 + 2 * ((k + 1) % 4);
                side += Mathf.Sqrt((R[a] - R[b]) * (R[a] - R[b]) + (R[a + 1] - R[b + 1]) * (R[a + 1] - R[b + 1]));
            }
            return side * 0.25f;
        }

        /// <summary>Camera chậm hơn khung vẽ thì cùng một ảnh được dò hai lần: 4 góc trùng khít. Ảnh mới luôn có nhiễu.</summary>
        bool SameImage(Card card, int o)
        {
            bool same = true;
            for (int k = 0; k < 8; k++)
            {
                if (Mathf.Abs(card.Corners[k] - _buf[o + 2 + k]) > 1e-3f) same = false;
                card.Corners[k] = _buf[o + 2 + k];
            }
            return same;
        }

        /// <summary>now: lúc chụp ảnh của lần đo này.</summary>
        void Apply(int o, Vector3 camPos, Quaternion camRot, float now)
        {
            int id = Mathf.RoundToInt(_buf[o]);
            if (id < 0 || id >= _cards.Length) return;
            var card = _cards[id];
            var f = card.Filter;
            // Ảnh trùng mà đưa vào bộ lọc thì vận tốc bị tính bằng 0 rồi gấp đôi, thẻ chạy giật cục.
            // Ảnh trùng cũng không được tính là lần xác nhận thứ hai của thẻ mới.
            if (SameImage(card, o)) { f.Touch(now); return; }
            if (!PassGate(card, o, now)) { _ghosts++; return; }
            var a = Read(o + 10, camPos, camRot);
            var b = Read(o + 23, camPos, camRot);
            bool aOk = a.FacesCamera, bOk = b.FacesCamera && b.Err < 3f;
            if (!aOk && !bOk) { _rejected++; return; }

            // Marker phẳng có hai tư thế gần đúng như nhau (lật quanh tia nhìn), nhất là khi ở xa hoặc nhìn thẳng.
            // Nghiệm B rõ ràng kém hơn thì bỏ; còn lại chọn nghiệm có pháp tuyến gần với lần thấy trước.
            bool useB;
            if (!aOk) useB = true;
            else if (!bOk || b.Err > a.Err * 3f + 0.6f) useB = false;
            else if (f.RecentlySeen(now))
            {
                var normal = ToUnity(f.Normal);
                useB = Vector3.Angle(b.Normal, normal) < Vector3.Angle(a.Normal, normal);
            }
            else useB = false;
            var p = useB ? b : a;

            // Bộ lọc khoá thẻ nằm yên, bỏ lần đo nhảy bất thường, lọc One Euro khi thẻ di chuyển (CardPoseFilter).
            f.Add(new CardPoseFilter.Measurement
            {
                Position = ToNum(p.Pos),
                Rotation = ToNum(p.Rot),
                Time = now,
                Quality = Quality(o, p.Err),
                CameraAngularSpeed = CameraAngularSpeed,
            });
        }

        // ---------------- Trục tọa độ trên thẻ ----------------

        static GameObject BuildGizmo(Transform card)
        {
            var root = new GameObject("PoseAxes");
            root.transform.SetParent(card, false);
            const float len = 0.04f, thick = 0.0025f, lift = 0.0012f;
            var o = new Vector3(0, lift, 0);
            Bar(root.transform, o, o + new Vector3(len, 0, 0), thick, new Color(1f, 0.16f, 0.16f));        // X: phải
            Bar(root.transform, o, o + new Vector3(0, 0, len), thick, new Color(0.15f, 0.95f, 0.25f));     // Y: mép trên thẻ
            Bar(root.transform, o, o + new Vector3(0, len, 0), thick, new Color(0.2f, 0.45f, 1f));         // Z: pháp tuyến
            // Khung marker (cạnh 5 cm) để thấy góc dò được khớp hình in.
            float h = MarkerMeters * 0.5f;
            var corners = new[] { new Vector3(-h, lift, h), new Vector3(h, lift, h), new Vector3(h, lift, -h), new Vector3(-h, lift, -h) };
            var frame = new Color(1f, 0.85f, 0.2f);
            for (int i = 0; i < 4; i++) Bar(root.transform, corners[i], corners[(i + 1) % 4], 0.0012f, frame);
            return root;
        }

        static void Bar(Transform parent, Vector3 from, Vector3 to, float thick, Color color)
        {
            var bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bar.name = "Axis";
            Destroy(bar.GetComponent<Collider>());
            bar.transform.SetParent(parent, false);
            var d = to - from;
            bar.transform.localPosition = (from + to) * 0.5f;
            bar.transform.localRotation = Quaternion.LookRotation(d.normalized, Mathf.Abs(d.normalized.y) > 0.9f ? Vector3.forward : Vector3.up);
            bar.transform.localScale = new Vector3(thick, thick, d.magnitude + thick);
            var r = bar.GetComponent<MeshRenderer>();
            r.sharedMaterial = MaterialLibrary.Unlit;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            MaterialLibrary.SetColor(r, color);
        }
    }
}
