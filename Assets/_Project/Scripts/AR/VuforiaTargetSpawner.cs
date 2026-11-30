using MoleculeAR.Core;
using UnityEngine;
#if VUFORIA_ENGINE
using Vuforia;
#endif

namespace MoleculeAR.AR
{
    /// <summary>
    /// Tạo 21 Image Target lúc chạy, trực tiếp từ ảnh thẻ trong Resources/Cards (instant image target),
    /// không cần database xuất từ Target Manager.
    /// Số target theo dõi đồng thời đặt trong Vuforia Configuration: Max Simultaneous Tracked Images = 5.
    /// </summary>
    public sealed class VuforiaTargetSpawner : MonoBehaviour
    {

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
                    var tex = Resources.Load<Texture2D>("Cards/" + id);
                    if (tex == null) { Debug.LogError("Thiếu ảnh Resources/Cards/" + id); continue; }
                    target = VuforiaBehaviour.Instance.ObserverFactory.CreateImageTarget(tex, CardCatalog.MarkerWidthMeters, id);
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
