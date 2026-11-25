using UnityEngine;
#if VUFORIA_ENGINE
using Vuforia;
#endif

namespace MoleculeAR.AR
{
    /// <summary>
    /// Gắn vào một ImageTarget của Vuforia (hoặc thẻ mô phỏng). Báo vị trí và trạng thái TRACKED cho CardRegistry.
    /// Chỉ trạng thái TRACKED được tính là thấy thẻ; LIMITED và EXTENDED_TRACKED coi như mất thẻ (mục 8.2 bước 1).
    /// </summary>
    public abstract class TrackedCard : MonoBehaviour
    {
        [Tooltip("Mã thẻ, trùng tên target, ví dụ H-A, M-H2O-A")]
        public string CardId;

        [Tooltip("Thẻ mô phỏng trong Editor: bật/tắt trạng thái theo dõi bằng code")]
        public bool Simulated;

        public bool SimulatedTracked;

        bool _vuforiaTracked;

        public bool IsTracked => Simulated ? SimulatedTracked : _vuforiaTracked;

        protected virtual void Start()
        {
            if (string.IsNullOrEmpty(CardId)) CardId = gameObject.name;
            Registry?.Register(CardId, transform);
#if VUFORIA_ENGINE
            if (!Simulated)
            {
                var observer = GetComponent<ObserverBehaviour>();
                if (observer != null)
                {
                    observer.OnTargetStatusChanged += OnStatusChanged;
                    OnStatusChanged(observer, observer.TargetStatus);
                }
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
