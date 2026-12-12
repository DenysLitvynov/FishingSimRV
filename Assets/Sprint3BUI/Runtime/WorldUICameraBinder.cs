using Unity.XR.CoreUtils;
using UnityEngine;

namespace FishingRV.UI
{
    /// <summary>Asigna Event Camera; no coloca ni orienta los paneles.</summary>
    [DisallowMultipleComponent]
    public sealed class WorldUICameraBinder : MonoBehaviour
    {
        [SerializeField] Canvas[] worldCanvases;
        [SerializeField] Camera eventCamera;

        void Awake() { BindCamera(); }
        void Start() { BindCamera(); }

        public void BindCamera()
        {
            if (!eventCamera)
            {
                var origin = FindFirstObjectByType<XROrigin>();
                eventCamera = origin && origin.Camera ? origin.Camera : Camera.main;
            }
            if (!eventCamera || worldCanvases == null) return;
            foreach (var canvas in worldCanvases)
                if (canvas) canvas.worldCamera = eventCamera;
        }
    }
}
