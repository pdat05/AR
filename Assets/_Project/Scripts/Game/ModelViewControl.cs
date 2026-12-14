using MoleculeAR.View;
using UnityEngine;
using UnityEngine.EventSystems;
#if INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace MoleculeAR.Game
{
    /// <summary>
    /// Xoay mô hình 360° bằng tay: vuốt một ngón (chỗ không có nút) để xoay,
    /// chụm hai ngón hoặc lăn chuột để phóng to/thu nhỏ; nút "Tự xoay" quay mô hình liên tục, nút "Đặt lại" về góc nhìn gốc.
    /// Góc xoay áp lên mọi mô hình qua <see cref="MoleculeRenderer.UserRotation"/>.
    /// </summary>
    public sealed class ModelViewControl : MonoBehaviour
    {
        public float DegreesPerPixel = 0.25f;
        public float AutoDegreesPerSecond = 40f;

        float _yaw, _pitch;
        bool _dragging;
        Vector2 _last;
        float _pinchStart, _zoomStart;

        public bool AutoRotate { get; private set; }

        /// <summary>Chạm (không phải vuốt): nhả tay trong 0,3 giây, di chuyển dưới 10 px, không trúng nút hay thẻ mô phỏng.</summary>
        public event System.Action<Vector2> Tapped;
        public float TapSeconds = 0.3f;
        public float TapPixels = 10f;

        bool _held, _tapCandidate;
        float _tapStart;
        Vector2 _tapPos;

        /// <summary>Bật/tắt tự xoay quanh trục đứng.</summary>
        public void ToggleAuto() => AutoRotate = !AutoRotate;

        /// <summary>Về góc nhìn và cỡ gốc, tắt tự xoay.</summary>
        public void ResetView()
        {
            _yaw = _pitch = 0;
            MoleculeRenderer.UserZoom = 1f;
            AutoRotate = false;
            Apply();
        }

        void Apply() => MoleculeRenderer.UserRotation = Quaternion.Euler(_pitch, _yaw, 0);

#if UNITY_EDITOR
        AR.CardSimulator _sim;
#endif

        bool Blocked(Vector2 screen, int pointerId)
        {
            var es = EventSystem.current;
            if (es != null && es.IsPointerOverGameObject(pointerId)) return true;
            if (es != null && es.IsPointerOverGameObject()) return true;
#if UNITY_EDITOR
            // Bàn mô phỏng: bấm trúng thẻ là kéo thẻ, không xoay mô hình.
            if (_sim == null) _sim = FindAnyObjectByType<AR.CardSimulator>();
            if (_sim != null && _sim.IsOverCard(screen)) return true;
#endif
            return false;
        }

        void Update()
        {
            if (AutoRotate) { _yaw += AutoDegreesPerSecond * Time.deltaTime; Apply(); }
#if INPUT_SYSTEM
            var ts = Touchscreen.current;
            if (ts != null && ts.touches.Count > 1 && ts.touches[0].isInProgress && ts.touches[1].isInProgress)
            {
                // Chụm hai ngón: phóng to/thu nhỏ.
                float d = Vector2.Distance(ts.touches[0].position.ReadValue(), ts.touches[1].position.ReadValue());
                if (_pinchStart <= 0) { _pinchStart = Mathf.Max(20, d); _zoomStart = MoleculeRenderer.UserZoom; }
                MoleculeRenderer.UserZoom = Mathf.Clamp(_zoomStart * d / _pinchStart, 0.4f, 4f);
                _dragging = false;
                _tapCandidate = false;
                return;
            }
            _pinchStart = 0;

            Vector2 pos; bool down, held;
            if (ts != null && (ts.primaryTouch.isInProgress || ts.primaryTouch.press.wasReleasedThisFrame))
            {
                // Gồm cả khung hình nhấc ngón tay, để nhận ra cú chạm.
                pos = ts.primaryTouch.position.ReadValue();
                down = ts.primaryTouch.press.wasPressedThisFrame;
                held = ts.primaryTouch.press.isPressed;
            }
            else if (Mouse.current != null)
            {
                pos = Mouse.current.position.ReadValue();
                down = Mouse.current.leftButton.wasPressedThisFrame;
                held = Mouse.current.leftButton.isPressed;
                float scroll = Mouse.current.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f && !Blocked(pos, -1))
                    MoleculeRenderer.UserZoom = Mathf.Clamp(MoleculeRenderer.UserZoom * (1 + Mathf.Sign(scroll) * 0.1f), 0.4f, 4f);
            }
            else return;
#else
            Vector2 pos = Input.mousePosition;
            bool down = Input.GetMouseButtonDown(0), held = Input.GetMouseButton(0);
#endif
            if (down)
            {
                _dragging = !Blocked(pos, 0);
                _last = pos;
                _tapCandidate = _dragging;
                _tapStart = Time.unscaledTime;
                _tapPos = pos;
            }
            if (!held)
            {
                if (_held && _tapCandidate && Time.unscaledTime - _tapStart <= TapSeconds && (pos - _tapPos).magnitude < TapPixels)
                    Tapped?.Invoke(pos);
                _held = _tapCandidate = _dragging = false;
                return;
            }
            _held = true;
            if ((pos - _tapPos).magnitude >= TapPixels) _tapCandidate = false;
            if (!_dragging) return;
            var delta = pos - _last;
            _last = pos;
            if (delta.sqrMagnitude < 0.01f) return;
            AutoRotate = false; // tự tay xoay thì dừng tự xoay
            _yaw -= delta.x * DegreesPerPixel;
            _pitch += delta.y * DegreesPerPixel;
            Apply();
        }

        void OnDestroy()
        {
            MoleculeRenderer.UserRotation = Quaternion.identity;
            MoleculeRenderer.UserZoom = 1f;
        }
    }
}
