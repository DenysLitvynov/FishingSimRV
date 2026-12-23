using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace FishingRV.UI
{
    [DisallowMultipleComponent, RequireComponent(typeof(Button))]
    public sealed class WorldUIButtonFeedback : MonoBehaviour, IPointerEnterHandler,
        IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        readonly HashSet<int> hovering = new HashSet<int>();
        readonly HashSet<int> pressing = new HashSet<int>();
        Button button;
        Vector3 rest;
        bool initialized;
        void Awake() { button = GetComponent<Button>(); rest = transform.localScale; initialized = true; }
        void Update()
        {
            float scale = !button || !button.IsInteractable() ? 1f : pressing.Count > 0 ? 0.985f : hovering.Count > 0 ? 1.025f : 1f;
            var target = rest * scale;
            if ((transform.localScale - target).sqrMagnitude > 0.0000001f)
                transform.localScale = Vector3.Lerp(transform.localScale, target, 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime));
        }
        public void OnPointerEnter(PointerEventData e) { if (hovering.Add(e.pointerId) && button && button.IsInteractable()) MenuRVAudio.Hover(); }
        public void OnPointerExit(PointerEventData e) { hovering.Remove(e.pointerId); pressing.Remove(e.pointerId); }
        public void OnPointerDown(PointerEventData e) { pressing.Add(e.pointerId); }
        public void OnPointerUp(PointerEventData e) { pressing.Remove(e.pointerId); }
        void OnDisable() { hovering.Clear(); pressing.Clear(); if (initialized) transform.localScale = rest; }
        public static void Ensure(Button target)
        {
            if (target && !target.GetComponent<WorldUIButtonFeedback>() && !target.GetComponent<MenuRVButtonHover>())
                target.gameObject.AddComponent<WorldUIButtonFeedback>();
        }
    }
}
