using UnityEngine;
#if VUFORIA_ENGINE
using Vuforia;
#endif

namespace MoleculeAR.AR
{
    /// <summary>
    /// Gắn vào một thẻ (marker ArUco, hoặc ImageTarget của Vuforia). Báo vị trí và trạng thái TRACKED cho CardRegistry.
    /// Chỉ trạng thái TRACKED được tính là thấy thẻ; LIMITED và EXTENDED_TRACKED coi như mất thẻ (mục 8.2 bước 1).
    /// </summary>
    public abstract class TrackedCard : MonoBehaviour
    {
        [Tooltip("Mã thẻ, trùng tên target, ví dụ H-A, M-H2O-A")]
        public string CardId;

        bool _vuforiaTracked;

        /// <summary>Do bộ dò ngoài (ArUco) đặt khi thẻ không phải Image Target của Vuforia.</summary>
        public bool ExternalTracked { get; set; }

        public bool IsTracked => _vuforiaTracked || ExternalTracked;

        protected virtual void Start()
        {
            if (string.IsNullOrEmpty(CardId)) CardId = gameObject.name;
            Registry?.Register(CardId, transform);
#if VUFORIA_ENGINE
            var observer = GetComponent<ObserverBehaviour>();
            if (observer != null)
            {
                observer.OnTargetStatusChanged += OnStatusChanged;
                OnStatusChanged(observer, observer.TargetStatus);
            }
#endif
        }

        protected virtual void OnDestroy()
        {
#if VUFORIA_ENGINE
            var observer = GetComponent<ObserverBehaviour>();
            if (observer != null) observer.OnTargetStatusChanged -= OnStatusChanged;
#endif
        }

#if VUFORIA_ENGINE
        void OnStatusChanged(ObserverBehaviour behaviour, TargetStatus status)
        {
            _vuforiaTracked = status.Status == Status.TRACKED;
        }
#endif

        static CardRegistry Registry => CardRegistry.Instance;

        protected virtual void LateUpdate()
        {
            Registry?.Report(CardId, IsTracked, transform.position, transform.rotation);
        }
    }
}
