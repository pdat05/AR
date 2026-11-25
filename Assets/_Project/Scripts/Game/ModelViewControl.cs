using System;
using MoleculeAR.AR;
using MoleculeAR.View;
using UnityEngine;
using UnityEngine.EventSystems;
#if INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace MoleculeAR.Game
{
    /// <summary>
    /// Xoay mô hình 360° bằng tay (giống bản web): vuốt một ngón (chỗ không có nút và không có thẻ mô phỏng) để xoay,
    /// chụm hai ngón hoặc lăn chuột để phóng to/thu nhỏ, nút "Tự xoay" và "Đặt lại".
    /// Góc xoay áp lên mọi mô hình qua <see cref="MoleculeRenderer.UserRotation"/>.
    /// </summary>
    public sealed class ModelViewControl : MonoBehaviour
    {
        public float DegreesPerPixel = 0.25f;
        public float AutoDegreesPerSecond = 40f;

        float _yaw, _pitch;
        bool _auto, _dragging;
        Vector2 _last;
        float _pinchStart, _zoomStart;
        CardSimulator _sim;

        public event Action<bool> AutoChanged;

        void Start() => _sim = FindAnyObjectByType<CardSimulator>();

        public void ToggleAuto()
        {
            _auto = !_auto;
            AutoChanged?.Invoke(_auto);
        }

        public void ResetView()
        {
            _yaw = _pitch = 0;
            MoleculeRenderer.UserZoom = 1f;
            if (_auto) ToggleAuto();
            Apply();
        }

        void Apply() => MoleculeRenderer.UserRotation = Quaternion.Euler(_pitch, _yaw, 0);

        bool Blocked(Vector2 screen, int pointerId)
        {
            var es = EventSystem.current;
            if (es != null && es.IsPointerOverGameObject(pointerId)) return true;
            if (es != null && es.IsPointerOverGameObject()) return true;
            return _sim != null && _sim.IsOverCard(screen);
        }

        void Update()
        {
            if (_auto) { _yaw += AutoDegreesPerSecond * Time.deltaTime; Apply(); }

#if INPUT_SYSTEM
            var ts = Touchscreen.current;
            if (ts != null && ts.touches.Count > 1 && ts.touches[0].isInProgress && ts.touches[1].isInProgress)
            {
                // Chụm hai ngón: phóng to/thu nhỏ.
                float d = Vector2.Distance(ts.touches[0].position.ReadValue(), ts.touches[1].position.ReadValue());
                if (_pinchStart <= 0) { _pinchStart = Mathf.Max(20, d); _zoomStart = MoleculeRenderer.UserZoom; }
                MoleculeRenderer.UserZoom = Mathf.Clamp(_zoomStart * d / _pinchStart, 0.4f, 4f);
                _dragging = false;
                return;
            }
            _pinchStart = 0;

            Vector2 pos; bool down, held;
            if (ts != null && ts.primaryTouch.isInProgress)
            {
                pos = ts.primaryTouch.position.ReadValue();
                down = ts.primaryTouch.press.wasPressedThisFrame;
                held = true;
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
            if (down) { _dragging = !Blocked(pos, 0); _last = pos; }
            if (!held) { _dragging = false; return; }
            if (!_dragging) return;
            var delta = pos - _last;
            _last = pos;
            if (delta.sqrMagnitude < 0.01f) return;
            if (_auto) ToggleAuto();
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
