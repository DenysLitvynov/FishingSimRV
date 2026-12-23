using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using System.Collections.Generic;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;

namespace FishingRV.UI
{
    /// <summary>
    /// Solo presentación: acceso en mando, posición de paneles y caducidad visual.
    /// T005 mantiene puntos, reloj, pesca, resultados y pausa reales.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GameWorldUIPresentation : MonoBehaviour
    {
        [SerializeField] GameWorldUI gameUI;
        [SerializeField] PauseMenuWorldUI pauseUI;
        [SerializeField] WorldUIConfirmation confirmation;
        [SerializeField] Canvas markerCanvas;
        [SerializeField] Canvas noticeCanvas;
        [SerializeField] Canvas resultCanvas;
        [SerializeField] Canvas wristCanvas;
        [SerializeField] CanvasGroup wristGroup;
        [SerializeField] Button informationButton;
        [SerializeField] Button pauseButton;
        [SerializeField] Transform leftController;
        [SerializeField, Range(1f, 2f)] float readingDistance = 1.5f;
        Camera viewer;
        InputAction informationAction;
        InputAction alternatePauseAction;
        float markerUntil = -1f;
        float noticeUntil = -1f;
        bool movedWrist;
        readonly List<LocomotionProvider> suspendedLocomotion = new List<LocomotionProvider>();

        void Awake()
        {
            var origin = FindFirstObjectByType<XROrigin>();
            viewer = origin && origin.Camera ? origin.Camera : Camera.main;
            if (!leftController && origin)
                foreach (var child in origin.GetComponentsInChildren<Transform>(true))
                    if (child.name == "Left Controller" || child.name == "LeftHand Controller" || child.name == "Left Hand") { leftController = child; break; }
            if (wristCanvas && leftController)
            {
                wristCanvas.transform.SetParent(leftController, false);
                wristCanvas.transform.localPosition = new Vector3(0f, 0.075f, -0.055f);
                wristCanvas.transform.localRotation = Quaternion.Euler(65f, 0f, 0f);
                movedWrist = true;
            }
            if (markerCanvas) markerCanvas.gameObject.SetActive(false);
            if (wristGroup) { wristGroup.alpha = 0f; wristGroup.interactable = false; wristGroup.blocksRaycasts = false; }
        }

        void OnEnable()
        {
            if (gameUI)
            {
                gameUI.NoticePresented += OnNotice;
                gameUI.NoticeHidden += OnNoticeHidden;
                gameUI.LevelEndVisibilityChanged += OnResult;
            }
            if (pauseUI) pauseUI.PausedChanged += OnPause;
            if (informationButton) informationButton.onClick.AddListener(ToggleMarker);
            if (pauseButton && pauseUI) pauseButton.onClick.AddListener(pauseUI.RequestToggle);
            if (wristCanvas) wristCanvas.gameObject.SetActive(true);
            // Acciones PRIVADAS: nunca se deshabilitan mapas compartidos de XRI.
            // P y el botón Menu siguen perteneciendo a PartidaPesca.
            informationAction = new InputAction("Consultar estado", InputActionType.Button, "<Keyboard>/f8");
            informationAction.performed += OnInformationInput;
            informationAction.Enable();
            alternatePauseAction = new InputAction("Pausa alternativa", InputActionType.Button);
            alternatePauseAction.AddBinding("<XRController>{RightHand}/secondaryButton");
            alternatePauseAction.AddBinding("<Keyboard>/escape");
            alternatePauseAction.performed += OnPauseInput;
            alternatePauseAction.Enable();
        }

        void OnDisable()
        {
            if (gameUI)
            {
                gameUI.NoticePresented -= OnNotice;
                gameUI.NoticeHidden -= OnNoticeHidden;
                gameUI.LevelEndVisibilityChanged -= OnResult;
            }
            if (pauseUI) pauseUI.PausedChanged -= OnPause;
            if (informationButton) informationButton.onClick.RemoveListener(ToggleMarker);
            if (pauseButton && pauseUI) pauseButton.onClick.RemoveListener(pauseUI.RequestToggle);
            if (informationAction != null) { informationAction.performed -= OnInformationInput; informationAction.Dispose(); informationAction = null; }
            if (alternatePauseAction != null) { alternatePauseAction.performed -= OnPauseInput; alternatePauseAction.Dispose(); alternatePauseAction = null; }
            if (wristCanvas) wristCanvas.gameObject.SetActive(false);
            RestoreLocomotion();
        }

        void OnDestroy() { if (movedWrist && wristCanvas) Destroy(wristCanvas.gameObject); }

        void LateUpdate()
        {
            // Estos son plazos de presentación, nunca el tiempo de la partida.
            if (markerUntil > 0f && Time.unscaledTime >= markerUntil) HideMarker();
            if (noticeUntil > 0f && Time.unscaledTime >= noticeUntil && gameUI) gameUI.HideNotice();
            if (!wristGroup || !wristCanvas) return;
            bool visible = false;
            if (leftController && viewer && leftController.gameObject.activeInHierarchy
                && !(pauseUI && pauseUI.IsPaused) && !(gameUI && gameUI.IsResultVisible)
                && !(confirmation && confirmation.IsOpen))
            {
                var toWrist = wristCanvas.transform.position - viewer.transform.position;
                float distance = toWrist.magnitude;
                if (distance > 0.2f && distance < 0.95f)
                {
                    var direction = toWrist / distance;
                    visible = Vector3.Angle(viewer.transform.forward, direction) < 30f
                        && Vector3.Dot(wristCanvas.transform.forward, direction) > 0.25f;
                }
            }
            wristGroup.alpha = Mathf.MoveTowards(wristGroup.alpha, visible ? 1f : 0f, Time.unscaledDeltaTime * 8f);
            wristGroup.interactable = visible && wristGroup.alpha > 0.9f;
            wristGroup.blocksRaycasts = wristGroup.interactable;
        }

        public void ToggleMarker()
        {
            if (!markerCanvas || (pauseUI && pauseUI.IsPaused) || (gameUI && gameUI.IsResultVisible)) return;
            MenuRVAudio.Click();
            if (markerCanvas.gameObject.activeSelf) { HideMarker(); return; }
            WorldUIPlacement.InFront(markerCanvas.transform, viewer, readingDistance, -0.18f);
            markerCanvas.gameObject.SetActive(true);
            markerUntil = Time.unscaledTime + 4.5f;
        }

        void HideMarker() { markerUntil = -1f; if (markerCanvas) markerCanvas.gameObject.SetActive(false); }
        void OnNoticeHidden() { noticeUntil = -1f; }
        void OnNotice(float seconds)
        {
            if ((pauseUI && pauseUI.IsPaused) || (gameUI && gameUI.IsResultVisible)) { if (gameUI) gameUI.HideNotice(); return; }
            if (noticeCanvas) WorldUIPlacement.InFront(noticeCanvas.transform, viewer, readingDistance, 0.28f);
            noticeUntil = Time.unscaledTime + Mathf.Max(0.5f, seconds);
        }
        void OnResult(bool visible)
        {
            HideMarker();
            if (confirmation) confirmation.Dismiss();
            if (visible && resultCanvas) WorldUIPlacement.InFront(resultCanvas.transform, viewer, readingDistance, -0.1f);
            RefreshModalFocus();
        }
        void OnPause(bool paused) { HideMarker(); if (paused && gameUI) gameUI.HideNotice(); RefreshModalFocus(); }
        void RefreshModalFocus()
        {
            if ((pauseUI && pauseUI.IsPaused) || (gameUI && gameUI.IsResultVisible))
            {
                if (suspendedLocomotion.Count > 0) return;
                var origin = FindFirstObjectByType<XROrigin>();
                if (!origin) return;
                foreach (var provider in origin.GetComponentsInChildren<LocomotionProvider>(true))
                    if (provider.enabled) { suspendedLocomotion.Add(provider); provider.enabled = false; }
            }
            else RestoreLocomotion();
        }
        void RestoreLocomotion()
        {
            foreach (var provider in suspendedLocomotion) if (provider) provider.enabled = true;
            suspendedLocomotion.Clear();
        }
        void OnInformationInput(InputAction.CallbackContext context) { ToggleMarker(); }
        void OnPauseInput(InputAction.CallbackContext context)
        {
            if (confirmation && confirmation.IsOpen) { confirmation.Cancel(); return; }
            if (!(gameUI && gameUI.IsResultVisible) && pauseUI) pauseUI.RequestToggle();
        }
    }
}
