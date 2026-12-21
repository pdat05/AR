using System;
using System.Globalization;
using System.IO;
using System.Text;
using MoleculeAR.Game;
using UnityEngine;

namespace MoleculeAR.AR
{
    /// <summary>
    /// Ghi số liệu hiệu năng mỗi giây ra Documents/perf/perf_yyyyMMdd_HHmmss.csv trên máy (chỉ khi có bộ dò ArUco native):
    /// khung hình/giây, khung chậm nhất, số lần dò/giây, thời gian dò, số thẻ thấy và đang khoá, tốc độ xoay máy,
    /// mức nóng iOS, chế độ học, hoạt động bài học và tinh thể có đang mở không.
    /// Mỗi 10 giây in một dòng tóm tắt [Perf] vào log. Lấy file về máy Mac bằng xcrun devicectl (xem README).
    /// Giữ tối đa 10 file gần nhất.
    /// </summary>
    public sealed class PerfMonitor : MonoBehaviour
    {
        const int KeepFiles = 10;
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        ArucoCardTracker _tracker;
        GameModeManager _gm;
        StreamWriter _out;
        float _start, _next, _nextSummary, _worst;
        int _frames;
        // Cộng dồn cho dòng tóm tắt 10 giây.
        int _sumSeconds, _sumFps, _minFps = int.MaxValue, _sumDetect, _maxThermal = -1;

        public string FilePath { get; private set; }

        void Start()
        {
            _tracker = GetComponent<ArucoCardTracker>();
            _start = Time.realtimeSinceStartup;
            _next = _start + 1f;
            _nextSummary = _start + 10f;
            try
            {
                var dir = Path.Combine(Application.persistentDataPath, "perf");
                Directory.CreateDirectory(dir);
                var old = Directory.GetFiles(dir, "perf_*.csv");
                Array.Sort(old, StringComparer.Ordinal);
                for (int i = 0; i + KeepFiles - 1 < old.Length; i++) File.Delete(old[i]);
                FilePath = Path.Combine(dir, "perf_" + DateTime.Now.ToString("yyyyMMdd_HHmmss", Inv) + ".csv");
                _out = new StreamWriter(FilePath, false, new UTF8Encoding(false)) { AutoFlush = false };
                _out.WriteLine("t_s,fps,worst_frame_ms,detect_per_s,detect_ms,submit_every,visible,locked,cam_deg_s,thermal,mode,activity,crystal");
                Debug.Log("[Perf] Ghi số liệu vào " + FilePath);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Perf] Không tạo được file số liệu: " + e.Message);
                _out = null;
            }
        }

        void Update()
        {
            _frames++;
            _worst = Mathf.Max(_worst, Time.unscaledDeltaTime);
            float now = Time.realtimeSinceStartup;
            if (now < _next) return;

            if (_gm == null) _gm = FindAnyObjectByType<GameModeManager>();
            int fps = _frames;
            int detect = _tracker != null ? _tracker.FramesPerSecond : 0;
            int thermal = _tracker != null ? _tracker.ThermalState : -1;
            string mode = _gm != null ? _gm.Mode.ToString() : "";
            string activity = _gm != null && _gm.Stage is LessonStage st && st.Active ? st.Activity.ToString() : "";
            bool crystal = _gm != null && _gm.CrystalShown;

            if (_out != null && _tracker != null)
            {
                _out.WriteLine(string.Join(",",
                    (now - _start).ToString("0.0", Inv), fps.ToString(Inv), (_worst * 1000f).ToString("0.0", Inv),
                    detect.ToString(Inv), _tracker.LastMs.ToString("0.0", Inv), _tracker.SubmitEvery.ToString(Inv),
                    _tracker.VisibleCount.ToString(Inv), _tracker.LockedCount.ToString(Inv),
                    _tracker.CameraAngularSpeed.ToString("0", Inv), thermal.ToString(Inv), mode, activity, crystal ? "1" : "0"));
                _out.Flush();
            }

            _sumSeconds++; _sumFps += fps; _minFps = Mathf.Min(_minFps, fps); _sumDetect += detect;
            _maxThermal = Mathf.Max(_maxThermal, thermal);
            if (now >= _nextSummary)
            {
                Debug.Log($"[Perf] {(now - _start) / 60f:0.0} phút · {_sumFps / (float)_sumSeconds:0} khung/s (thấp nhất {_minFps})" +
                          $" · dò {_sumDetect / (float)_sumSeconds:0}/s · mức nóng {_maxThermal} · {mode} {activity}" + (crystal ? " · tinh thể" : ""));
                _sumSeconds = _sumFps = _sumDetect = 0; _minFps = int.MaxValue; _maxThermal = -1;
                _nextSummary = now + 10f;
            }

            _frames = 0;
            _worst = 0f;
            _next += 1f;
            if (now - _next > 1f) _next = now + 1f;   // app vừa chạy nền quay lại
        }

        void OnApplicationPause(bool paused) { if (paused) _out?.Flush(); }

        void OnDestroy()
        {
            try { _out?.Dispose(); } catch (Exception) { }
            _out = null;
        }
    }
}
