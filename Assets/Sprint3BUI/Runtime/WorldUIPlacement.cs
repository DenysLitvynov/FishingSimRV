using UnityEngine;

namespace FishingRV.UI
{
    /// <summary>Colocación puntual; no convierte el panel en hijo del visor ni lo sigue.</summary>
    public static class WorldUIPlacement
    {
        public static void InFront(Transform panel, Camera camera, float distance, float height)
        {
            if (!panel || !camera) return;
            var head = camera.transform;
            var forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (forward.sqrMagnitude < 0.0001f)
                forward = Vector3.Cross(Vector3.ProjectOnPlane(head.right, Vector3.up), Vector3.up);
            if (forward.sqrMagnitude < 0.0001f) forward = Vector3.forward;
            forward.Normalize();
            panel.SetPositionAndRotation(head.position + forward * Mathf.Clamp(distance, 1f, 2f)
                + Vector3.up * height, Quaternion.LookRotation(forward, Vector3.up));
        }
    }
}
