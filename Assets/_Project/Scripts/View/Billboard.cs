using UnityEngine;

namespace MoleculeAR.View
{
    /// <summary>Luôn quay về phía camera (nhãn TextMeshPro).</summary>
    public sealed class Billboard : MonoBehaviour
    {
        static Camera _cam;

        void LateUpdate()
        {
            if (_cam == null || !_cam.isActiveAndEnabled) _cam = Camera.main;
            if (_cam == null) return;
            transform.rotation = Quaternion.LookRotation(transform.position - _cam.transform.position, _cam.transform.up);
        }
    }
}
