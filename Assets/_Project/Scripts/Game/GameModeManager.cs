using System.Collections.Generic;
using System.Linq;
using MoleculeAR.AR;
using MoleculeAR.Core;
using MoleculeAR.View;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MoleculeAR.Game
{
    /// <summary>
    /// Điều phối scene ARMain (mục 7.3): CardRegistry → ProximityGraph → AssemblyLock → MoleculeValidator
    /// → ResultStabilizer → hiển thị theo chế độ (Khám phá, Ghép, Nhiệm vụ, Bài học, Hướng dẫn).
    /// Ở chế độ Bài học, <see cref="LessonStage"/> chấm từng nhóm thẻ và giao diện bài học vẽ phản hồi thay cho FeedbackUI.
    /// </summary>
    public sealed class GameModeManager : MonoBehaviour
    {
        [Header("Chu kỳ và ngưỡng (mục 8.1)")]
        public float TickSeconds = 0.1f;
        public float ConnectThreshold = 0.085f;
        public float DisconnectThreshold = 0.105f;
        public float MoleculeCardThreshold = 0.11f;

        [Header("Nguồn thẻ")]
        public bool ShowDebugGraph;

        public AppSession.Mode Mode { get; private set; }

        /// <summary>Phần AR của bài học: giao diện bài học gọi Begin/End và nghe StatusChanged, Completed.</summary>
        public ILessonStage Stage => _stage;
        /// <summary>Gốc giao diện (vùng an toàn) để màn bài học và hướng dẫn gắn vào.</summary>
        public RectTransform HudRoot => _hudRoot;
        /// <summary>Cột nút bên phải (tự xoay, đặt lại góc nhìn): màn bài học thêm nút Nhường e, Mở tinh thể vào đây.</summary>
        public RectTransform SideButtons => _side;
        public ModelViewControl ViewControl => _view;
        /// <summary>Nhóm thẻ và kết quả chu kỳ gần nhất (màn hướng dẫn đọc để biết thẻ đã ghép chưa).</summary>
        public IReadOnlyList<(CardGroup Group, ValidationResult Raw, ValidationResult Stable)> Results => _results;

        MoleculeDatabase _db;
        MoleculeValidator _validator;
        CardRegistry _registry;
        readonly ProximityGraph _graph = new ProximityGraph();
        AssemblyLock _lock;
        readonly ResultStabilizer _stabilizer = new ResultStabilizer();
        float _nextTick;

        // Kết quả chu kỳ gần nhất.
        readonly List<(CardGroup Group, ValidationResult Raw, ValidationResult Stable)> _results = new List<(CardGroup, ValidationResult, ValidationResult)>();

        // Hiển thị.
        readonly Dictionary<string, GroupPresenter> _presenters = new Dictionary<string, GroupPresenter>();
        readonly Dictionary<string, CardDecor> _decor = new Dictionary<string, CardDecor>();
        /// <summary>Thẻ thuộc một chất đã ghép xong: mặt thẻ ảo chuyển xám, thẻ ghép hiện ở giữa (như video mẫu).</summary>
        readonly HashSet<string> _mergedCards = new HashSet<string>();
        HBondView _hbond;
        CrystalBuilder _crystal;
        Canvas _canvas;
        FeedbackUI _feedback;
        InfoPanel _info;
        QuizManager _quiz;
        Button _unlockButton;
        TextMeshProUGUI _modeLabel, _debugText;
        RectTransform _hudRoot;
        Image _liveDot;
        ModelViewControl _view;
        Image _autoIcon;
        static bool _rotateHinted; // nhắc cách xoay một lần mỗi lần mở app
        DebugGraphView _debugView;
        string _lastInfoId;
        LessonStage _stage;
        LessonScreen _lesson;
        TutorialScreen _tutorial;
        RectTransform _top, _side;
        readonly List<JudgeInput> _judgeIn = new List<JudgeInput>();
        readonly Dictionary<string, JudgeState> _judgeByKey = new Dictionary<string, JudgeState>();
        /// <summary>Thẻ phân tử NH₃ đang ghép với thẻ H⁺ thành NH₄⁺ (không vẽ và chấm riêng nữa).</summary>
        readonly HashSet<string> _nh4Cards = new HashSet<string>();
        ValidationResult _nh4Result;

        // Bộ nhớ dùng lại mỗi khung hình (tránh cấp phát rác trên điện thoại).
        readonly Dictionary<string, string> _loggedErrors = new Dictionary<string, string>();
        readonly HashSet<string> _logKeysSeen = new HashSet<string>();
        readonly HashSet<string> _activeKeys = new HashSet<string>();
        readonly HashSet<string> _decorated = new HashSet<string>();
        readonly HashSet<string> _visibleMol = new HashSet<string>();
        readonly HashSet<string> _paired = new HashSet<string>();
        readonly List<string> _keysTmp = new List<string>();
        readonly List<CardRegistry.Entry> _molCards = new List<CardRegistry.Entry>();
        Element? _exploreElement;
        string _exploreTitle, _exploreMessage;
        int _statusTracked = -1, _statusLocks = -1;

        void Awake()
        {
            // 60 khung hình/giây để thẻ đang kéo trông mượt (vị trí được dự đoán giữa hai lần dò);
            // ArucoCardTracker hạ về 30 khi máy nóng.
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            _db = GameData.Db;
            _validator = GameData.Validator;
            _lock = new AssemblyLock(_validator) { MaxSimultaneousCards = CardCatalog.MaxSimultaneous };
            _graph.ConnectThreshold = ConnectThreshold;
            _graph.DisconnectThreshold = DisconnectThreshold;

            _registry = CardRegistry.Instance != null ? CardRegistry.Instance : new GameObject("CardRegistry").AddComponent<CardRegistry>();
            ViewFactory.Ensure();
            if (Simulated) DisableArCamera(); // bàn mô phỏng tự đặt camera nhìn xuống bàn
            else SetupArCamera();
            SetupCardSource();
            _lock.FragmentLocked += f => { if (!LessonLike) _feedback?.Toast(ValidationState.Incomplete, "Đã khóa mảnh",
                $"{Elements.Symbol(f.Center)} giữ {f.Total} nguyên tử ảo. Nhả thẻ ra để dùng lại cho mảnh sau.", 2.5f); };
        }

        /// <summary>Bài học và Hướng dẫn: giao diện riêng vẽ phản hồi, không dùng FeedbackUI và InfoPanel cũ.</summary>
        bool LessonLike => Mode == AppSession.Mode.Lesson || Mode == AppSession.Mode.Tutorial;

        /// <summary>
        /// Camera AR phải xóa nền bằng màu đặc: hình webcam của Vuforia không ghi depth, nên nếu để Skybox
        /// thì URP vẽ bầu trời đè lên hình camera. Mặt phẳng gần 2 cm để thẻ đưa sát camera không bị cắt.
        /// </summary>
        static void SetupArCamera()
        {
            var cam = Camera.main;
            if (cam == null) return;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.nearClipPlane = 0.02f;
            cam.farClipPlane = 50f;
            WorldAnchors.EnsureDeviceTracking(cam); // camera có vị trí trong thế giới → neo được mô hình vào không gian
        }

        /// <summary>Trong Editor bộ dò ArUco không chạy (chỉ có bản iPhone) nên dùng bàn thẻ mô phỏng.</summary>
        static bool Simulated
        {
            get
            {
#if UNITY_EDITOR
                return !ArucoCardTracker.Supported;
#else
                return false;
#endif
            }
        }

        /// <summary>Tắt Vuforia trên camera để nó không ghi đè vị trí camera của bàn mô phỏng.</summary>
        static void DisableArCamera()
        {
#if VUFORIA_ENGINE
            var cam = Camera.main;
            var vb = cam != null ? cam.GetComponent<Vuforia.VuforiaBehaviour>() : null;
            if (vb != null) vb.enabled = false;
#endif
        }

        void SetupCardSource()
        {
#if UNITY_EDITOR
            if (Simulated)
            {
                // Chỉ tạo một nguồn thẻ: tạo cả bộ dò ArUco thì mỗi mã thẻ bị đăng ký hai lần.
                if (FindAnyObjectByType<CardSimulator>() == null) new GameObject("CardSimulator").AddComponent<CardSimulator>();
                return;
            }
#endif
#if VUFORIA_ENGINE
            // Chỉ dùng camera qua Vuforia. Thiếu license key thì camera không quét được thẻ.
            if (string.IsNullOrEmpty(Vuforia.VuforiaConfiguration.Instance.Vuforia.LicenseKey))
                Debug.LogWarning("[AR] Chưa có Vuforia license key nên camera không quét được thẻ. " +
                                 "Lấy Basic key ở developer.vuforia.com, lưu vào vuforia_license.txt rồi chạy MoleculeAR ▸ Cấu hình Vuforia.");
            // Thẻ là marker ArUco (như OpenCV): bộ dò riêng chạy trên khung hình camera của Vuforia, tính đủ 6 bậc tự do.
            // Vuforia vẫn lo camera và Device Tracking (ARKit) để thẻ và mô hình đứng yên trong không gian.
            if (FindAnyObjectByType<ArucoCardTracker>() == null) new GameObject("ArucoCards").AddComponent<ArucoCardTracker>();
#else
            Debug.LogError("[AR] Chưa cài gói Vuforia (com.ptc.vuforia.engine). App chỉ chạy bằng camera qua Vuforia.");
#endif
        }

        void Start()
        {
            BuildHud();
            _hbond = new GameObject("HBondView").AddComponent<HBondView>();
            _hbond.Hide();
            _crystal = new GameObject("Crystal").AddComponent<CrystalBuilder>();
            _debugView = new GameObject("DebugGraph").AddComponent<DebugGraphView>();
            _stage = gameObject.AddComponent<LessonStage>();
            _stage.Init(this);
            SetMode(AppSession.CurrentMode);
        }

        // ---------------- Giao diện chung ----------------

        void BuildHud()
        {
            _canvas = UIFactory.CreateCanvas("HUD");
            _hudRoot = UIFactory.Empty(_canvas.transform, "SafeRoot");
            UIFactory.Anchor(_hudRoot, 0, 0, 1, 1);

            // Thanh trên: nút đóng · nhãn chế độ (chấm xanh khi thấy thẻ) · Mở khóa · Đồ thị.
            var top = _top = UIFactory.Empty(_hudRoot, "TopBar");
            UIFactory.Anchor(top, 0, 1, 1, 1);
            top.pivot = new Vector2(0.5f, 1);
            top.sizeDelta = new Vector2(-72, 130);
            top.anchoredPosition = new Vector2(0, -60);
            var th = UIFactory.Horizontal(top, 22, 0, false);
            th.childForceExpandHeight = false;
            UIFactory.RoundButton(top, "close", () => SceneManager.LoadScene("Menu"), 130);
            var chipHolder = UIFactory.Empty(top, "ModeHolder");
            var ch = UIFactory.Horizontal(chipHolder, 0, 0, false);
            ch.childAlignment = TextAnchor.MiddleCenter;
            ch.childForceExpandHeight = false;
            UIFactory.Width(chipHolder, 0, 1);
            UIFactory.Size(chipHolder, 130, 130);
            var chip = UIFactory.Box(chipHolder, "ModeChip", new Color(1, 1, 1, 0.97f), 60);
            UIFactory.Float(chip);
            var chh = UIFactory.Horizontal(chip.rectTransform, 18, 0, false);
            UIFactory.Pad(chh, 40, 44, 28, 28);
            _liveDot = UIFactory.Icon(chip.rectTransform, "circle", 30, UIFactory.Text3);
            _modeLabel = UIFactory.Label(chip.rectTransform, "", UIFactory.FontBody, Weight.Black, TextAlignmentOptions.Center);
            _modeLabel.textWrappingMode = TextWrappingModes.NoWrap;
            chip.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            _unlockButton = UIFactory.Button(top, "Mở khóa", () => { _lock.UnlockAll(); _crystal.Clear(); }, ButtonStyle.Yellow, UIFactory.FontSmall, 110);
            UIFactory.Width(_unlockButton, 250);
            var debug = UIFactory.RoundButton(top, "graph", () => ShowDebugGraph = !ShowDebugGraph, 130);
#if !(UNITY_EDITOR || DEVELOPMENT_BUILD)
            debug.gameObject.SetActive(false); // màn hình debug chỉ bật bằng cờ build (A-403)
#endif

            // Cột dưới đáy: một thẻ chung, phản hồi ở trên, bảng thông tin chất ở dưới.
            var bottom = UIFactory.Empty(_hudRoot, "Bottom");
            UIFactory.Anchor(bottom, 0, 0, 1, 0);
            bottom.pivot = new Vector2(0.5f, 0);
            bottom.offsetMin = new Vector2(36, 50);
            bottom.offsetMax = new Vector2(-36, 50);
            var bv = UIFactory.Vertical(bottom, 26, 0, false, TextAnchor.LowerCenter);
            bottom.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            _feedback = FeedbackUI.CreateWithInfo(bottom, false, out _info);

            _debugText = UIFactory.Label(_hudRoot, "", UIFactory.FontTiny, Weight.Bold, TextAlignmentOptions.TopLeft, Color.white);
            _debugText.outlineWidth = 0.2f;
            _debugText.outlineColor = new Color32(0, 0, 0, 200);
            UIFactory.Anchor(_debugText.rectTransform, 0, 0.62f, 1, 0.86f, 40);

            _view = gameObject.AddComponent<ModelViewControl>(); // vuốt để xoay, chụm để phóng to

            // Cột nút bên phải: Tự xoay (sáng màu khi đang bật) và Đặt lại góc nhìn.
            var side = _side = UIFactory.Empty(_hudRoot, "ViewButtons");
            UIFactory.Anchor(side, 1, 0.5f, 1, 0.5f);
            side.pivot = new Vector2(1, 0.5f);
            side.sizeDelta = new Vector2(130, 450);
            side.anchoredPosition = new Vector2(-36, 160);
            UIFactory.Vertical(side, 30, 0, false, TextAnchor.MiddleCenter);
            var auto = UIFactory.RoundButton(side, "rotate", _view.ToggleAuto, 130);
            _autoIcon = auto.transform.GetChild(0).GetComponent<Image>();
            UIFactory.RoundButton(side, "recenter", _view.ResetView, 130);
            var axesBtn = UIFactory.RoundButton(side, "target", ToggleAxes, 130);
            _axesIcon = axesBtn.transform.GetChild(0).GetComponent<Image>();
        }

        Image _axesIcon;

        void ToggleAxes()
        {
            ArucoCardTracker.ShowAxes = !ArucoCardTracker.ShowAxes;
            _feedback.Toast(ValidationState.Idle, ArucoCardTracker.ShowAxes ? "Hiện trục tọa độ thẻ" : "Ẩn trục tọa độ thẻ",
                "Trục trên mỗi marker: X đỏ, Y xanh lá (mép trên thẻ), Z xanh dương (vuông góc mặt thẻ).", 2.5f);
        }

        public void SetMode(AppSession.Mode mode)
        {
            Mode = mode;
            _modeLabel.text = mode == AppSession.Mode.Explore ? "Khám phá" : mode == AppSession.Mode.Assemble ? "Ghép thẻ"
                : mode == AppSession.Mode.Lesson ? "Bài học" : mode == AppSession.Mode.Tutorial ? "Hướng dẫn" : "Nhiệm vụ";
            // Bài học và Hướng dẫn có thanh trên, khung phản hồi và bảng thông tin riêng.
            bool own = mode == AppSession.Mode.Lesson || mode == AppSession.Mode.Tutorial;
            _top.gameObject.SetActive(!own);
            _feedback.Frame.SetActive(!own);
            if (mode != AppSession.Mode.Lesson && _stage.Active) _stage.End();
            if (mode == AppSession.Mode.Mission && _quiz == null)
            {
                _quiz = gameObject.AddComponent<QuizManager>();
                _quiz.Init(_db, _hudRoot, _feedback, AppSession.LessonId, 220);
                _quiz.TaskStarted += _ => { _lock.UnlockAll(); _crystal.Clear(); };
            }
            // Chưa chọn phần học (mở thẳng ARMain trong Editor) thì không dựng màn bài học.
            if (mode == AppSession.Mode.Lesson && _lesson == null &&
                (AppSession.LessonNode == AppSession.ReviewLesson || GameData.Lessons.Node(AppSession.LessonNode) != null))
            {
                _lesson = gameObject.AddComponent<LessonScreen>();
                _lesson.Init(_hudRoot, AppSession.LessonNode);
            }
            if (mode == AppSession.Mode.Tutorial && _tutorial == null)
            {
                _tutorial = gameObject.AddComponent<TutorialScreen>();
                _tutorial.Init(this);
            }
            _info.Hide();
            ClearAllViews();
        }

        /// <summary>Dọn bàn khi bắt đầu hoặc kết thúc một hoạt động bài học.</summary>
        internal void ResetLessonTable()
        {
            ClearAllViews();
            _judgeByKey.Clear();
            _nh4Cards.Clear();
        }

        void ClearAllViews()
        {
            foreach (var p in _presenters.Values) p.Destroy();
            _presenters.Clear();
            foreach (var d in _decor.Values) d.Destroy();
            _decor.Clear();
            _hbond.Hide();
            _crystal.Clear();
            _stabilizer.Clear();
            _lock.UnlockAll();
        }

        // ---------------- Vòng lặp ----------------

        void Update()
        {
            if (Time.time >= _nextTick)
            {
                _nextTick = Time.time + TickSeconds;
                Tick();
            }
            UpdateViews();
        }

        void Tick()
        {
            float now = Time.time;
            _results.Clear();
            if (Mode == AppSession.Mode.Explore) return;

            var nodes = _registry.AtomNodes();
            var groups = _graph.Build(nodes);
            var visibleIds = nodes.Where(n => n.IsVisible).Select(n => n.CardId).ToList();
            _lock.Enabled = true;
            _lock.Update(groups, visibleIds, now);
            var nh4 = Mode == AppSession.Mode.Lesson && _stage.Active ? AmmoniumGroup(groups) : null;
            if (nh4 == null) _nh4Cards.Clear();
            foreach (var g in groups)
            {
                if (nh4 != null && g.Nodes.Count == 1 && g.Nodes[0].CardId == nh4.Nodes[1].CardId) continue; // thẻ H⁺ đã vào NH₄⁺
                var raw = _validator.Validate(_lock.Augment(g));
                var stable = _stabilizer.Push(g.Key, raw, now);
                _results.Add((g, raw, stable));
            }
            if (nh4 != null)
            {
                // Qua bộ chống nhấp nháy như nhóm thường: đưa hai thẻ lại gần 0,5 giây mới hiện NH₄⁺.
                var raw = AmmoniumResult();
                _results.Add((nh4, raw, _stabilizer.Push(nh4.Key, raw, now)));
            }
            _stabilizer.Sweep(now);
            ObserveResults();
            if (Mode == AppSession.Mode.Lesson) JudgeLesson();
        }

        /// <summary>
        /// Thẻ phân tử không đi qua đồ thị khoảng cách. Ở bài học, thẻ NH₃ đặt cạnh thẻ H⁺ (đứng riêng, cách dưới 11 cm)
        /// được ghép thành nhóm hai nút: nút NH₃ mang nguyên tố N và là trung tâm, nút còn lại là H⁺.
        /// </summary>
        CardGroup AmmoniumGroup(IReadOnlyList<CardGroup> groups)
        {
            _nh4Cards.Clear();
            CardNode hp = null;
            foreach (var g in groups)
                if (g.Nodes.Count == 1 && g.Nodes[0].Element == Element.HPlus && _lock.GetLock(g.Nodes[0].CardId) == null) { hp = g.Nodes[0]; break; }
            if (hp == null) return null;
            var hpPos = hp.Position.ToUnity();
            CardRegistry.Entry nh3 = null;
            float best = MoleculeCardThreshold;
            foreach (var c in _registry.VisibleMoleculeCards(_molCards))
            {
                if (c.MoleculeId != "NH3") continue;
                float d = Vector3.Distance(c.Position, hpPos);
                if (d < best) { best = d; nh3 = c; }
            }
            if (nh3 == null) return null;
            _nh4Cards.Add(nh3.CardId);
            var n = new CardNode(nh3.CardId, Element.N, nh3.Position.ToNumerics()) { Rotation = nh3.Rotation.ToNumerics() };
            return new CardGroup
            {
                Nodes = new[] { n, hp },
                Edges = new[] { (0, 1) },
                Centroid = (n.Position + hp.Position) * 0.5f,
                CentralIndex = 0,
            };
        }

        /// <summary>Kết quả hợp lệ NH₄⁺ (có Graph của ion để vẽ), dựng một lần từ dữ liệu.</summary>
        ValidationResult AmmoniumResult()
        {
            if (_nh4Result != null) return _nh4Result;
            var m = _db.Molecule("NH4");
            var g = new MoleculeGraph();
            foreach (var a in m.Atoms) g.AddAtom(a.El);
            foreach (var b in m.Bonds) g.AddEdge(b.A, b.B);
            _nh4Result = _validator.Validate(g);
            if (_nh4Result.State != ValidationState.Valid || _nh4Result.MoleculeId != "NH4")
                Debug.LogError("[Bài học] Đồ thị NH₄⁺ không hợp lệ: " + _nh4Result);
            return _nh4Result;
        }

        /// <summary>
        /// Đổi các nhóm thẻ thành đầu vào chấm: thẻ đứng riêng điền Single; nhóm nhiều thẻ, hoặc thẻ giữ mảnh đã khóa,
        /// điền kết quả đã ổn định (chưa ổn định thì null). Mỗi thẻ phân tử đang thấy là một nhóm riêng.
        /// </summary>
        void JudgeLesson()
        {
            _judgeByKey.Clear();
            if (!_stage.Active) return;
            _judgeIn.Clear();
            foreach (var (group, _, stable) in _results)
            {
                bool multi = group.Nodes.Count > 1 || _lock.GetLock(group.Nodes[0].CardId) != null;
                _judgeIn.Add(multi ? new JudgeInput { Key = group.Key, Result = stable }
                                   : new JudgeInput { Key = group.Key, Single = group.Nodes[0].Element });
            }
            foreach (var c in _registry.VisibleMoleculeCards(_molCards))
                if (!_nh4Cards.Contains(c.CardId)) _judgeIn.Add(new JudgeInput { Key = c.CardId, MoleculeCard = c.MoleculeId });
            var res = _stage.Judge(_judgeIn);
            for (int i = 0; i < res.Count; i++) _judgeByKey[_judgeIn[i].Key] = res[i].State;
        }

        /// <summary>Hoạt động xen phủ orbital, nhóm được chấm đúng: phân tử cần hiện orbital (H₂, HF, Cl₂, N₂), ngược lại null.</summary>
        MoleculeData OrbitalFor(string key, string moleculeId) =>
            _stage.Activity == ActivityKind.Orbital && JudgeOf(key) == JudgeState.Ok && System.Array.IndexOf(ActivitySession.OrbitalMolecules, moleculeId) >= 0
                ? _db.Molecule(moleculeId) : null;

        JudgeState JudgeOf(string key) => _judgeByKey.TryGetValue(key, out var s) ? s : JudgeState.None;

        /// <summary>Màn hướng dẫn: khung theo kết quả ghép (Na + Mg không thành chất thì đỏ).</summary>
        static JudgeState ToJudge(ValidationState s)
        {
            switch (s)
            {
                case ValidationState.Valid: return JudgeState.Ok;
                case ValidationState.Incomplete: return JudgeState.Partial;
                case ValidationState.WrongStructure:
                case ValidationState.OverBonded:
                case ValidationState.Unsupported: return JudgeState.Wrong;
                default: return JudgeState.None;
            }
        }

        /// <summary>
        /// Chấm nhiệm vụ và ghi log lỗi mỗi chu kỳ một lần. Chỉ chấm nhóm thẻ lớn nhất: nếu chấm mọi nhóm,
        /// thẻ lẻ (Idle) sẽ xóa bộ nhớ lỗi của nhóm ghép sai và lỗi bị đếm lại liên tục.
        /// </summary>
        void ObserveResults()
        {
            ValidationResult main = null;
            int mainSize = 0;
            _logKeysSeen.Clear();
            foreach (var (group, _, stable) in _results)
            {
                if (stable == null) continue;
                if (group.Nodes.Count > mainSize) { mainSize = group.Nodes.Count; main = stable; }
                _logKeysSeen.Add(group.Key);
                LogErrorOnce(group.Key, stable);
            }
            // Quên các nhóm đã tách ra để lần ghép sai sau vẫn được ghi.
            _keysTmp.Clear();
            foreach (var k in _loggedErrors.Keys) if (!_logKeysSeen.Contains(k)) _keysTmp.Add(k);
            foreach (var k in _keysTmp) _loggedErrors.Remove(k);
            if (Mode == AppSession.Mode.Mission && main != null) _quiz.Observe(main);
        }

        void UpdateViews()
        {
            _mergedCards.Clear();
            switch (Mode)
            {
                case AppSession.Mode.Explore: UpdateExplore(); break;
                case AppSession.Mode.Lesson: UpdateLesson(); break;
                default: UpdateAssemble(); break;
            }
            UpdateMoleculeCards();
            CardFace.DimOnly(_mergedCards);
            UpdateDebug();
            _unlockButton.gameObject.SetActive(Mode != AppSession.Mode.Explore && (_lock.Locks.Count > 0 || _crystal.IsShown));
            _liveDot.color = _registry.TrackedCount() > 0 ? UIFactory.Green : UIFactory.Text3;
            _autoIcon.color = _view.AutoRotate ? UIFactory.Primary : UIFactory.Text2;
            _axesIcon.color = ArucoCardTracker.ShowAxes ? UIFactory.Primary : UIFactory.Text2;
            // Lần đầu có mô hình nổi trên thẻ: nhắc cách xoay (một lần mỗi lần mở app).
            if (!_rotateHinted && !LessonLike && (_decor.Count > 0 || _presenters.Count > 0))
            {
                _rotateHinted = true;
                _feedback.Toast(ValidationState.Idle, "Xoay mô hình",
                    "Vuốt để xoay 360°, chụm hai ngón để phóng to. Nút bên phải: tự xoay và đặt lại.", 5f);
            }
        }

        // ---------------- Khám phá ----------------

        void UpdateExplore()
        {
            _decorated.Clear();
            CardRegistry.Entry shown = null; // thẻ có mã nhỏ nhất: chọn cố định, không nhảy qua lại giữa các thẻ
            foreach (var e in _registry.Entries)
            {
                if (e.IsMoleculeCard || e.Node == null || !e.Tracked) continue;
                _decorated.Add(e.CardId);
                var d = Decor(e.CardId);
                d.ShowShells(e.Element);
                d.Place(e.Position, e.Rotation);
                if (shown == null || string.CompareOrdinal(e.CardId, shown.CardId) < 0) shown = e;
            }
            RemoveDecorExcept(_decorated);
            if (shown != null)
            {
                var info = Elements.Info(shown.Element);
                if (_exploreElement != shown.Element)
                {
                    _exploreElement = shown.Element;
                    _exploreTitle = $"{info.Symbol} · {info.NameVi}";
                    _exploreMessage = FeedbackText.ExploreMessage(shown.Element);
                    _info.ShowText($"{info.Symbol}  <size=60%><color=#9DB0C8>{info.NameVi}</color></size>",
                        $"<b>Lớp electron:</b> {string.Join(", ", info.Shells)}\n<b>Electron hóa trị:</b> {info.ValenceElectrons}\n" +
                        $"<b>Độ âm điện:</b> {info.Electronegativity:0.00}\n".Replace('.', ',') +
                        (info.IsMetal ? "Kim loại: dễ nhường electron, tạo ion dương." : $"Cần thêm {info.OctetTarget - info.ValenceElectrons} electron để đạt octet."));
                }
                _feedback.ShowExplore(_exploreTitle, _exploreMessage);
            }
            else
            {
                // Không còn thẻ: ẩn bảng thông tin cũ để không hiện nhầm nguyên tố đã rời khung hình.
                if (_exploreElement != null) { _exploreElement = null; _info.Hide(); }
                _feedback.Show(ValidationState.Idle, "Khám phá", "Hướng camera vào một thẻ nguyên tử để xem lớp electron.");
            }
        }

        // ---------------- Bài học ----------------

        void UpdateLesson()
        {
            if (!_stage.Active)
            {
                // Màn đọc hoặc câu hỏi: không vẽ gì trên thẻ.
                if (_decor.Count > 0 || _presenters.Count > 0) ClearAllViews();
                return;
            }
            if (_stage.UsesShells) UpdateLessonShells();
            else UpdateAssemble();
        }

        /// <summary>Tâm tinh thể NaCl trong bài học: tinh thể cao khoảng 12 cm nên đặt cao hơn mô hình thường.</summary>
        public float LessonCrystalHeight = 0.08f;

        internal bool CrystalShown => _crystal.IsShown;
        internal bool CrystalSolid => _crystal.IsShown && _crystal.Solid;

        internal void ShowLessonCrystal(bool open)
        {
            if (open) { if (!_crystal.IsShown) _crystal.Build(_db); }
            else _crystal.Clear();
        }

        internal void SetLessonCrystalSolid(bool solid) => _crystal.SetSolid(solid);

        internal bool TrySelectCrystalIon(Vector2 screen, out CrystalBuilder.Selection s)
        {
            s = default;
            var cam = Camera.main;
            return cam != null && _crystal.TrySelect(cam.ScreenPointToRay(screen), out s);
        }

        /// <summary>Có thẻ đang chạy hiệu ứng nhường/nhận electron.</summary>
        internal bool TransferPlaying
        {
            get
            {
                foreach (var d in _decor.Values) if (d.TransferPlaying) return true;
                return false;
            }
        }

        /// <summary>Chạy hiệu ứng thành ion trên thẻ đứng riêng của nguyên tố e đang được chấm đúng. False nếu không có thẻ đó.</summary>
        internal bool PlayTransfer(Element e, IonData ion, System.Action onDone)
        {
            foreach (var (group, _, _) in _results)
            {
                if (group.Nodes.Count != 1 || group.Nodes[0].Element != e || JudgeOf(group.Key) != JudgeState.Ok) continue;
                if (!_decor.TryGetValue(group.Nodes[0].CardId, out var d)) continue;
                d.PlayTransfer(ion, onDone);
                return true;
            }
            return false;
        }

        /// <summary>Quét thẻ, nhường, nhận electron: mỗi thẻ nguyên tử hiện mô hình lớp electron và khung chấm.</summary>
        void UpdateLessonShells()
        {
            _decorated.Clear();
            foreach (var (group, _, _) in _results)
            {
                var state = JudgeOf(group.Key);
                foreach (var n in group.Nodes)
                {
                    var e = _registry.Get(n.CardId);
                    if (e == null) continue;
                    _decorated.Add(n.CardId);
                    var d = Decor(n.CardId);
                    if (_stage.Activity == ActivityKind.Shells) d.ShowShells(n.Element);
                    else d.ShowIonAtom(n.Element);
                    d.SetJudge(state);
                    d.SetLocked(null);
                    d.Place(e.Position, e.Rotation);
                }
            }
            RemoveDecorExcept(_decorated);
            foreach (var p in _presenters.Values) p.Destroy();
            _presenters.Clear();
        }

        // ---------------- Ghép và Nhiệm vụ ----------------

        void UpdateAssemble()
        {
            _activeKeys.Clear();
            _decorated.Clear();
            (CardGroup Group, ValidationResult Stable)? primary = null;

            foreach (var (group, raw, stable) in _results)
            {
                var shown = stable ?? raw;
                bool showModel = stable != null && stable.State == ValidationState.Valid;
                if (showModel)
                {
                    _activeKeys.Add(group.Key);
                    if (!_presenters.TryGetValue(group.Key, out var p))
                    {
                        p = new GroupPresenter(group.Key, transform);
                        _presenters[group.Key] = p;
                    }
                    p.Update(group, stable, _db, _registry);
                    if (Mode == AppSession.Mode.Lesson) p.SetOrbital(OrbitalFor(group.Key, stable.MoleculeId));
                    // Viền màu chỉ bao thẻ ghép (công thức chất): xanh đúng, vàng chưa đủ, đỏ sai theo bài.
                    p.SetBorder(Mode == AppSession.Mode.Lesson ? JudgeOf(group.Key) : JudgeState.Ok);
                }
                // Thẻ không thuộc mô hình hoàn chỉnh: nguyên tử nổi trên thẻ và khung màu theo trạng thái.
                foreach (var n in group.Nodes)
                {
                    var e = _registry.Get(n.CardId);
                    if (e == null) continue;
                    _decorated.Add(n.CardId);
                    if (showModel) _mergedCards.Add(n.CardId);
                    var d = Decor(n.CardId);
                    // Thẻ NH₃ trong nhóm NH₄⁺: chưa thành ion thì vẫn hiện phân tử NH₃ của thẻ.
                    if (e.IsMoleculeCard) { if (showModel) d.HideModel(); else d.ShowMolecule(_db.Molecule(e.MoleculeId)); }
                    else d.ShowAtom(n.Element, !showModel);
                    if (showModel) d.ClearHighlight(); // thẻ thành phần không có khung riêng, tránh hai lớp viền
                    else if (Mode == AppSession.Mode.Lesson) d.SetJudge(JudgeOf(group.Key));
                    else if (Mode == AppSession.Mode.Tutorial) d.SetJudge(group.Nodes.Count > 1 ? ToJudge(shown.State) : JudgeState.None);
                    // Nhóm thẻ chưa đủ / sai: mỗi thẻ một khung kín riêng (vàng, đỏ ✕), ngoài phạm vi khung xám.
                    else if (group.Nodes.Count > 1 && shown.State == ValidationState.Unsupported) d.SetBox(CardHighlight.ColorFor(shown.State));
                    else if (group.Nodes.Count > 1 && ToJudge(shown.State) != JudgeState.None) d.SetJudge(ToJudge(shown.State));
                    else d.SetHighlight(ValidationState.Idle);
                    d.SetLocked(_lock.GetLock(n.CardId));
                    d.Place(e.Position, e.Rotation);
                }
                if (group.Nodes.Count > 1 && (primary == null || group.Nodes.Count > primary.Value.Group.Nodes.Count))
                    primary = (group, shown);
            }
            RemoveDecorExcept(_decorated);

            // Mô hình có thẻ vừa mất: mờ dần tới 2 giây rồi giải tán (mục 8.6).
            bool anyLost = false;
            _keysTmp.Clear();
            _keysTmp.AddRange(_presenters.Keys);
            foreach (var key in _keysTmp)
            {
                if (_activeKeys.Contains(key)) continue;
                var p = _presenters[key];
                float lost = p.SecondsSinceAnyCardLost(_registry);
                var stage = LostCardPolicy.Stage(lost);
                if (stage == LostCardStage.Fading) { p.SetAlpha(0.35f); anyLost = true; }
                else if (stage == LostCardStage.Holding) { /* giữ nguyên */ }
                else { p.Destroy(); _presenters.Remove(key); }
            }
            foreach (var key in _activeKeys)
            {
                _presenters[key].SetAlpha(1f);
                _presenters[key].SetModelHidden(Mode == AppSession.Mode.Lesson && _crystal.IsShown); // tinh thể thay cho mô hình NaCl nhỏ
            }

            if (_crystal.IsShown && primary != null)
                _crystal.transform.position = primary.Value.Group.Centroid.ToUnity() +
                    Vector3.up * (Mode == AppSession.Mode.Lesson ? LessonCrystalHeight : 0.05f);
            if (LessonLike) return;

            // Phản hồi và bảng thông tin theo nhóm lớn nhất.
            if (anyLost && primary == null) _feedback.ShowLost();
            else if (primary != null && primary.Value.Stable != null) _feedback.Show(primary.Value.Stable, _db);
            else if (Mode == AppSession.Mode.Mission && _quiz?.CurrentTask != null)
                _feedback.Show(ValidationState.Idle, "Nhiệm vụ", "Đặt các thẻ lại gần nhau để ghép theo đề bài.");
            else _feedback.Show(ValidationState.Idle, FeedbackText.Title(ValidationState.Idle), FeedbackText.WaitCards);

            UpdateInfo(primary?.Stable);
            int tracked = _registry.TrackedCount();
            if (tracked != _statusTracked || _lock.Locks.Count != _statusLocks)
            {
                _statusTracked = tracked;
                _statusLocks = _lock.Locks.Count;
                _feedback.SetStatus($"Đang thấy {tracked}/{CardCatalog.MaxSimultaneous} thẻ" +
                    (_lock.Locks.Count > 0 ? " · Mảnh đã khóa: " + string.Join(", ", _lock.Locks.Values) : ""));
            }
        }

        void UpdateInfo(ValidationResult r)
        {
            string id = r != null && r.State == ValidationState.Valid ? r.MoleculeId : null;
            if (id == _lastInfoId) return;
            _lastInfoId = id;
            if (id == null) { _info.Hide(); return; }
            var m = _db.Molecule(id);
            if (m != null) { _info.ShowMolecule(m); return; }
            var c = _db.Ionic(id);
            if (c != null) _info.ShowIonic(c, _db, () => _crystal.Build(_db));
        }

        /// <summary>Ghi lỗi ghép (B-803) một lần cho mỗi nhóm đến khi kết quả đổi. Chế độ Nhiệm vụ do QuizManager ghi.</summary>
        void LogErrorOnce(string groupKey, ValidationResult r)
        {
            if (Mode == AppSession.Mode.Mission) return;
            if (r.State != ValidationState.WrongStructure && r.State != ValidationState.OverBonded && r.State != ValidationState.Unsupported) return;
            if (_loggedErrors.TryGetValue(groupKey, out var last) && last == r.StableKey) return;
            _loggedErrors[groupKey] = r.StableKey;
            ResultLogger.LogError(Mode.ToString(), r);
        }

        // ---------------- Thẻ phân tử (liên kết hydrogen) ----------------

        void UpdateMoleculeCards()
        {
            if (Mode == AppSession.Mode.Explore) { _hbond.Hide(); return; }
            if (Mode == AppSession.Mode.Lesson && !_stage.Active) { _hbond.Hide(); return; }
            var cards = _registry.VisibleMoleculeCards(_molCards);
            CardRegistry.Entry a = null, b = null;
            // Bài học và Hướng dẫn không ghép liên kết hydrogen: mỗi thẻ phân tử là một nhóm riêng.
            float best = LessonLike ? 0f : MoleculeCardThreshold;
            for (int i = 0; i < cards.Count; i++)
            for (int j = i + 1; j < cards.Count; j++)
            {
                float d = Vector3.Distance(cards[i].Position, cards[j].Position);
                if (d < best) { best = d; a = cards[i]; b = cards[j]; }
            }
            _paired.Clear();
            if (a != null)
            {
                var pair = _db.FindHBondPair(a.MoleculeId, b.MoleculeId);
                var up = a.Rotation * Vector3.up;
                _hbond.Show(_db.Molecule(a.MoleculeId), a.Position, _db.Molecule(b.MoleculeId), b.Position, pair, up);
                _paired.Add(a.CardId); _paired.Add(b.CardId);
                if (Mode == AppSession.Mode.Mission) _quiz.ObservePair(pair?.Id);
                if (Mode == AppSession.Mode.Assemble && pair != null)
                    _feedback.Show(pair.HasBond ? ValidationState.Valid : ValidationState.Unsupported,
                        pair.HasBond ? $"Có liên kết hydrogen ({pair.Id})" : $"Không có liên kết hydrogen ({pair.Id})", pair.ExplanationVi);
            }
            else _hbond.Hide();

            // Thẻ phân tử đứng riêng: hiện mô hình phân tử của nó.
            foreach (var c in cards)
            {
                if (_nh4Cards.Contains(c.CardId)) continue;   // đã vẽ trong nhóm NH₄⁺
                if (_paired.Contains(c.CardId)) { if (_decor.TryGetValue(c.CardId, out var dd)) dd.HideModel(); continue; }
                var d = Decor(c.CardId);
                d.ShowMolecule(_db.Molecule(c.MoleculeId));
                if (Mode == AppSession.Mode.Lesson)
                {
                    d.SetJudge(JudgeOf(c.CardId));
                    d.ShowOrbital(OrbitalFor(c.CardId, c.MoleculeId)); // HF: thẻ phân tử đứng một mình
                }
                d.Place(c.Position, c.Rotation);
            }
        }

        // ---------------- Màn hình debug (A-403) ----------------

        void UpdateDebug()
        {
            _debugView.gameObject.SetActive(ShowDebugGraph);
            _debugText.gameObject.SetActive(ShowDebugGraph);
            if (!ShowDebugGraph) return;
            _debugView.Draw(_results.Select(r => r.Group));
            float fps = 1f / Mathf.Max(1e-3f, Time.smoothDeltaTime);
            _debugText.text = $"FPS {fps:0} · nối {_graph.ConnectThreshold * 100:0.0} cm / tách {_graph.DisconnectThreshold * 100:0.0} cm · " +
                              $"đổi cạnh {_graph.LastEdgeChanges} · đổi kết quả {_stabilizer.ShownChanges}\n" +
                              string.Join("\n", _results.Select(r => _validator.Describe(r.Raw)));
        }

        // ---------------- Tiện ích ----------------

        CardDecor Decor(string cardId)
        {
            if (!_decor.TryGetValue(cardId, out var d)) _decor[cardId] = d = new CardDecor(cardId, transform);
            return d;
        }

        void RemoveDecorExcept(HashSet<string> keep)
        {
            // Thẻ nguyên tử không còn trong nhóm nào, và thẻ phân tử không còn thấy.
            _visibleMol.Clear();
            foreach (var c in _registry.VisibleMoleculeCards(_molCards)) _visibleMol.Add(c.CardId);
            _keysTmp.Clear();
            foreach (var key in _decor.Keys)
            {
                bool isMol = key.StartsWith("M-", System.StringComparison.Ordinal);
                if (isMol ? !_visibleMol.Contains(key) : !keep.Contains(key)) _keysTmp.Add(key);
            }
            foreach (var key in _keysTmp)
            {
                _decor[key].Destroy();
                _decor.Remove(key);
            }
        }

    }
}
