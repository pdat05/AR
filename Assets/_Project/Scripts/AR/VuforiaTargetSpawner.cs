using MoleculeAR.Core;
using UnityEngine;
#if VUFORIA_ENGINE
using Vuforia;
#endif

namespace MoleculeAR.AR
{
    /// <summary>
    /// Tạo 21 Image Target lúc chạy. Ưu tiên device database "AtomCards" xuất từ Target Manager (A-203);
    /// nếu tắt, tạo target trực tiếp từ ảnh trong Resources/Cards (instant image target).
    /// Số target theo dõi đồng thời đặt trong Vuforia Configuration: Max Simultaneous Tracked Images = 5.
    /// </summary>
    public sealed class VuforiaTargetSpawner : MonoBehaviour
    {
        [Tooltip("Bật khi đã có database AtomCards xuất từ Target Manager; tắt: tạo target trực tiếp từ ảnh Resources/Cards")]
        public bool UseDeviceDatabase = false;
        [Tooltip("Đường dẫn trong StreamingAssets")]
        public string DatabasePath = "Vuforia/AtomCards.xml";

        public bool IsAvailable
        {
            get
            {
#if VUFORIA_ENGINE
                return true;
#else
                return false;
#endif
            }
        }

#if VUFORIA_ENGINE
        void Start()
        {
            if (VuforiaApplication.Instance.IsRunning) CreateTargets();
            else VuforiaApplication.Instance.OnVuforiaStarted += CreateTargets;
        }

        void OnDestroy()
        {
            if (VuforiaApplication.Instance != null) VuforiaApplication.Instance.OnVuforiaStarted -= CreateTargets;
        }

        void CreateTargets()
        {
            VuforiaApplication.Instance.OnVuforiaStarted -= CreateTargets;
            foreach (var id in CardCatalog.All)
            {
                ImageTargetBehaviour target = null;
                try
                {
                    if (UseDeviceDatabase)
                    {
                        target = VuforiaBehaviour.Instance.ObserverFactory.CreateImageTarget(DatabasePath, id);
                    }
                    else
                    {
                        var tex = Resources.Load<Texture2D>("Cards/" + id);
                        if (tex == null) { Debug.LogError("Thiếu ảnh Resources/Cards/" + id); continue; }
                        target = VuforiaBehaviour.Instance.ObserverFactory.CreateImageTarget(tex, CardCatalog.MarkerWidthMeters, id);
                    }
                }
                catch (System.Exception ex)
                {
                    Debug.LogError($"Không tạo được target {id}: {ex.Message}");
                }
                if (target == null) continue;
                target.gameObject.name = id;
                if (id.StartsWith("M-")) target.gameObject.AddComponent<MoleculeCard>().CardId = id;
                else target.gameObject.AddComponent<AtomCard>().CardId = id;
            }
            Debug.Log("Đã tạo target cho " + string.Join(", ", CardCatalog.All));
        }
#endif
    }
}
