using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections.Generic;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;

namespace FishingRV.UI
{
    /// <summary>
    /// Solo presentación: posición de paneles y caducidad de los avisos.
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
        [SerializeField, Range(1f, 2f)] float readingDistance = 1.5f;
        Camera viewer;
        InputAction informationAction;
        InputAction alternatePauseAction;
        float markerUntil = -1f;
        float noticeUntil = -1f;
        PartidaPesca session;
        readonly List<LocomotionProvider> suspendedLocomotion = new List<LocomotionProvider>();

        void Awake()
        {
            var origin = FindFirstObjectByType<XROrigin>();
            viewer = origin && origin.Camera ? origin.Camera : Camera.main;
            if (markerCanvas) markerCanvas.gameObject.SetActive(false);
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
            // Acciones PRIVADAS: nunca se deshabilitan mapas compartidos de XRI.
            // P y el botón Menu siguen perteneciendo a PartidaPesca.
            // Consulta opcional de teclado. No hay un panel adherido a los mandos.
            informationAction = new InputAction("Consultar estado", InputActionType.Button, "<Keyboard>/f8");
            informationAction.performed += OnInformationInput;
            informationAction.Enable();
            alternatePauseAction = new InputAction("Pausa alternativa", InputActionType.Button);
            alternatePauseAction.AddBinding("<XRController>{RightHand}/secondaryButton");
            alternatePauseAction.AddBinding("<Keyboard>/escape");
            alternatePauseAction.performed += OnPauseInput;
            alternatePauseAction.Enable();
            BindSession();
        }

        void Start() { BindSession(); }

        void BindSession()
        {
            var current = PartidaPesca.Instancia;
            if (current == session) return;
            if (session) session.Cambio -= RenderSessionSnapshot;
            session = current;
            if (session) { session.Cambio += RenderSessionSnapshot; RenderSessionSnapshot(); }
        }

        void RenderSessionSnapshot()
        {
            // Solo lectura: T005 sigue siendo el propietario de todos estos valores.
            if (!session || !gameUI) return;
            gameUI.SetMatchState(session.Puntos, session.NivelActual, session.TiempoTexto);
            gameUI.SetObjective(session.Objetivo);
            gameUI.RefreshMarkerViews();
        }

        void OnDisable()
        {
            if (session) session.Cambio -= RenderSessionSnapshot;
            session = null;
            if (gameUI)
            {
                gameUI.NoticePresented -= OnNotice;
                gameUI.NoticeHidden -= OnNoticeHidden;
                gameUI.LevelEndVisibilityChanged -= OnResult;
            }
            if (pauseUI) pauseUI.PausedChanged -= OnPause;
            if (informationAction != null) { informationAction.performed -= OnInformationInput; informationAction.Dispose(); informationAction = null; }
            if (alternatePauseAction != null) { alternatePauseAction.performed -= OnPauseInput; alternatePauseAction.Dispose(); alternatePauseAction = null; }
            RestoreLocomotion();
        }

        void LateUpdate()
        {
            // Estos son plazos de presentación, nunca el tiempo de la partida.
            if (markerUntil > 0f && Time.unscaledTime >= markerUntil) HideMarker();
            if (noticeUntil > 0f && Time.unscaledTime >= noticeUntil && gameUI) gameUI.HideNotice();
        }

        public void ToggleMarker()
        {
            if (!markerCanvas || (pauseUI && pauseUI.IsPaused) || (gameUI && gameUI.IsResultVisible)) return;
            MenuRVAudio.Click();
            if (markerCanvas.gameObject.activeSelf) { HideMarker(); return; }
            WorldUIPlacement.InFront(markerCanvas.transform, viewer, readingDistance, -0.18f);
            markerCanvas.gameObject.SetActive(true);
            BindSession();
            RenderSessionSnapshot();
            if (gameUI) gameUI.RefreshMarkerViews();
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
        void OnPause(bool paused)
        {
            HideMarker();
            if (paused && gameUI)
            {
                gameUI.HideNotice();
                BindSession();
                RenderSessionSnapshot();
                gameUI.RefreshMarkerViews();
            }
            RefreshModalFocus();
        }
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
