#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace FishingRV.UI
{
    /// <summary>
    /// Prueba de Buttons World Space con ratón, incluso si OpenXR está activo.
    /// Solo editor. Desactiva únicamente el ratón del módulo XR para evitar
    /// clics duplicados. Con mandos reales o simulados NO inyecta otro clic bajo
    /// el cursor sobre el mundo: solo permite usar el ratón en el HUD del
    /// simulador. Los paneles del juego corresponden al rayo y al gatillo.
    /// </summary>
    [DefaultExecutionOrder(-1100)]
    public sealed class WorldUIEditorMouse : MonoBehaviour
    {
        const int PointerId = -32007;
        XRUIInputModule module;
        bool savedMouseInput;
        bool savedFallback;
        InputActionReference savedPointAction;
        InputActionReference savedLeftClickAction;
        EventSystem eventSystem;
        PointerEventData pointer;
        GameObject hovering;
        GameObject pressed;
        static readonly List<RaycastResult> overlayHits = new List<RaycastResult>();

        void Reset() { gameObject.tag = "EditorOnly"; }

        void Update()
        {
            var currentSystem = EventSystem.current;
            if (!currentSystem || Mouse.current == null) { ClearPointer(); return; }
            if (eventSystem != currentSystem)
            {
                ClearPointer();
                RestoreMouseInput();
                eventSystem = currentSystem;
                pointer = new PointerEventData(eventSystem)
                {
                    pointerId = PointerId,
                    button = PointerEventData.InputButton.Left
                };
                module = eventSystem.GetComponent<XRUIInputModule>();
                if (module)
                {
                    savedMouseInput = module.enableMouseInput;
                    savedFallback = module.enableBuiltinActionsAsFallback;
                    savedPointAction = module.pointAction;
                    savedLeftClickAction = module.leftClickAction;
                    module.pointAction = null;
                    module.leftClickAction = null;
                    module.enableBuiltinActionsAsFallback = false;
                    module.enableMouseInput = false;
                }
            }
            if (!module || !module.enabled) { ClearPointer(); return; }
            var focused = EditorWindow.focusedWindow;
            if (!focused || focused.GetType().Name != "GameView") { ClearPointer(); return; }

            pointer.position = Mouse.current.position.ReadValue();
            var result = FindGraphic(pointer, !HasControllerDevice());
            pointer.pointerCurrentRaycast = result;
            var target = result.gameObject
                ? ExecuteEvents.GetEventHandler<IPointerClickHandler>(result.gameObject) : null;
            if (target != hovering)
            {
                if (hovering) ExecuteEvents.Execute(hovering, pointer, ExecuteEvents.pointerExitHandler);
                hovering = target;
                pointer.pointerEnter = hovering;
                if (hovering) ExecuteEvents.Execute(hovering, pointer, ExecuteEvents.pointerEnterHandler);
            }
            if (Mouse.current.leftButton.wasPressedThisFrame && target)
            {
                pressed = target;
                pointer.pressPosition = pointer.position;
                pointer.pointerPressRaycast = result;
                pointer.pointerPress = pressed;
                pointer.eligibleForClick = true;
                ExecuteEvents.Execute(pressed, pointer, ExecuteEvents.pointerDownHandler);
            }
            if (Mouse.current.leftButton.wasReleasedThisFrame && pressed)
            {
                var click = pressed;
                ExecuteEvents.Execute(click, pointer, ExecuteEvents.pointerUpHandler);
                pressed = null;
                pointer.pointerPress = null;
                if (click == target && pointer.eligibleForClick)
                    ExecuteEvents.Execute(click, pointer, ExecuteEvents.pointerClickHandler);
                pointer.eligibleForClick = false;
            }
        }

        static RaycastResult FindGraphic(PointerEventData data, bool allowWorldSpace)
        {
            Vector2 screenPosition = data.position;
            RaycastResult best = default;
            int bestOrder = int.MinValue;
            foreach (var canvas in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (canvas.renderMode != RenderMode.WorldSpace)
                {
                    // El selector de dispositivos del simulador es Screen Space.
                    // Puede recibir ratón aunque la UI del mundo use mandos.
                    var overlayRaycaster = canvas.GetComponent<GraphicRaycaster>();
                    if (!overlayRaycaster || !overlayRaycaster.isActiveAndEnabled) continue;
                    overlayHits.Clear();
                    overlayRaycaster.Raycast(data, overlayHits);
                    foreach (var hit in overlayHits)
                    {
                        if (!hit.gameObject) continue;
                        if (bestOrder != int.MaxValue || hit.sortingOrder > best.sortingOrder
                            || (hit.sortingOrder == best.sortingOrder && hit.depth > best.depth)) best = hit;
                        bestOrder = int.MaxValue;
                    }
                    continue;
                }
                if (!allowWorldSpace || bestOrder == int.MaxValue) continue;
                var raycaster = canvas.GetComponent<TrackedDeviceGraphicRaycaster>();
                if (!raycaster || !raycaster.isActiveAndEnabled) continue;
                var camera = canvas.worldCamera ? canvas.worldCamera : Camera.main;
                if (!camera || !camera.pixelRect.Contains(screenPosition)) continue;
                Ray ray = camera.ScreenPointToRay(screenPosition);
                // uGUI puede devolver un IndexedSet cuyo GetEnumerator lanza
                // NotImplementedException. Count y el indexador sí están implementados.
                var graphics = GraphicRegistry.GetGraphicsForCanvas(canvas);
                for (int graphicIndex = 0; graphicIndex < graphics.Count; graphicIndex++)
                {
                    var graphic = graphics[graphicIndex];
                    if (!graphic || !graphic.isActiveAndEnabled || !graphic.raycastTarget
                        || graphic.depth < 0 || graphic.canvasRenderer.cull) continue;
                    if (raycaster.ignoreReversedGraphics && Vector3.Dot(ray.direction, graphic.transform.forward) <= 0f)
                        continue;
                    if (!RectTransformUtility.RectangleContainsScreenPoint(graphic.rectTransform, screenPosition, camera)
                        || !graphic.Raycast(screenPosition, camera)) continue;
                    var plane = new Plane(graphic.transform.forward, graphic.transform.position);
                    if (!plane.Raycast(ray, out float distance) || distance < 0f) continue;
                    if (raycaster.checkFor3DOcclusion && distance > 0.005f
                        && Physics.Raycast(ray, distance - 0.005f, raycaster.blockingMask, QueryTriggerInteraction.Ignore))
                        continue;
                    bool better = !best.gameObject || canvas.sortingOrder > bestOrder
                        || (canvas.sortingOrder == bestOrder && (distance < best.distance - 0.001f
                            || (Mathf.Abs(distance - best.distance) <= 0.001f && graphic.depth > best.depth)));
                    if (!better) continue;
                    bestOrder = canvas.sortingOrder;
                    best = new RaycastResult
                    {
                        gameObject = graphic.gameObject, module = raycaster, distance = distance,
                        worldPosition = ray.GetPoint(distance), worldNormal = -graphic.transform.forward,
                        screenPosition = screenPosition, depth = graphic.depth,
                        sortingOrder = canvas.sortingOrder, sortingLayer = canvas.sortingLayerID
                    };
                }
            }
            return best;
        }

        static bool HasControllerDevice()
        {
            foreach (var device in InputSystem.devices)
                if (device is XRController && device.enabled) return true;
            return false;
        }

        void ClearPointer()
        {
            if (pointer != null)
            {
                if (pressed) ExecuteEvents.Execute(pressed, pointer, ExecuteEvents.pointerUpHandler);
                if (hovering) ExecuteEvents.Execute(hovering, pointer, ExecuteEvents.pointerExitHandler);
                pointer.pointerPress = null;
                pointer.pointerEnter = null;
                pointer.eligibleForClick = false;
            }
            pressed = null;
            hovering = null;
        }

        void RestoreMouseInput()
        {
            if (module)
            {
                module.pointAction = savedPointAction;
                module.leftClickAction = savedLeftClickAction;
                module.enableBuiltinActionsAsFallback = savedFallback;
                module.enableMouseInput = savedMouseInput;
            }
            module = null;
        }

        void OnDisable()
        {
            ClearPointer();
            RestoreMouseInput();
            eventSystem = null;
            pointer = null;
        }
    }
}
#endif
