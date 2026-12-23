using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace FishingRV.UI
{
    /// <summary>
    /// Presentación y solicitudes de pausa. No toca Time.timeScale, la locomoción,
    /// la pesca ni las escenas. La lógica confirma el estado mediante SetPaused.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PauseMenuWorldUI : MonoBehaviour
    {
        [Header("Panel hijo en World Space; este componente queda siempre activo")]
        [SerializeField] GameObject panelRoot;
        [SerializeField] CanvasGroup gameplayGroup;
        [SerializeField] Button openPauseButton;
        [SerializeField] Button resumeButton;
        [SerializeField] Button restartButton;
        [SerializeField] Button exitButton;
        [SerializeField] WorldUIConfirmation confirmation;

        [Header("Colocación al abrir: fija en el mundo después de ese instante")]
        [SerializeField] Camera viewerCamera;
        [SerializeField, Range(1f, 2f)] float openingDistance = 1.5f;
        [SerializeField] float verticalOffset = -0.15f;
        [SerializeField] bool positionOnOpen = true;

        [Header("Opcional: acción Button del mando, habilitada por el sistema de input")]
        [SerializeField] InputActionReference togglePauseAction;

        [Header("Solicitudes hacia Juanba / coordinador de la caseta")]
        [SerializeField] UnityEvent pauseRequested = new UnityEvent();
        [SerializeField] UnityEvent resumeRequested = new UnityEvent();
        [SerializeField] UnityEvent restartRequested = new UnityEvent();
        [SerializeField] UnityEvent exitRequested = new UnityEvent();
        [SerializeField] UnityEvent buttonFeedbackRequested = new UnityEvent();

        InputAction subscribedAction;
        public bool IsPaused { get; private set; }
        public UnityEvent PauseRequested => pauseRequested;
        public UnityEvent ResumeRequested => resumeRequested;
        public UnityEvent RestartRequested => restartRequested;
        public UnityEvent ExitRequested => exitRequested;
        public UnityEvent ButtonFeedbackRequested => buttonFeedbackRequested;
        public event Action<bool> PausedChanged;

        void OnEnable()
        {
            IsPaused = panelRoot && panelRoot.activeSelf;
            if (openPauseButton) openPauseButton.onClick.AddListener(RequestPause);
            if (resumeButton) resumeButton.onClick.AddListener(RequestResume);
            if (restartButton) restartButton.onClick.AddListener(RequestRestart);
            if (exitButton) exitButton.onClick.AddListener(RequestExit);
            subscribedAction = togglePauseAction ? togglePauseAction.action : null;
            if (subscribedAction != null) subscribedAction.performed += OnTogglePerformed;
            // La vista no habilita/deshabilita mapas de input compartidos.
        }

        void OnDisable()
        {
            if (openPauseButton) openPauseButton.onClick.RemoveListener(RequestPause);
            if (resumeButton) resumeButton.onClick.RemoveListener(RequestResume);
            if (restartButton) restartButton.onClick.RemoveListener(RequestRestart);
            if (exitButton) exitButton.onClick.RemoveListener(RequestExit);
            if (subscribedAction != null) subscribedAction.performed -= OnTogglePerformed;
            subscribedAction = null;
        }

        public void SetPaused(bool paused)
        {
            // Una confirmación repetida no mueve el panel: solo se coloca en
            // la transición cerrado -> abierto, nunca en Update/LateUpdate.
            if (paused && !IsPaused && positionOnOpen) PositionInFrontOfViewer();
            IsPaused = paused;
            if (!paused && confirmation) confirmation.Dismiss();
            if (panelRoot) panelRoot.SetActive(paused);
            if (openPauseButton) openPauseButton.interactable = !paused;
            if (gameplayGroup)
            {
                gameplayGroup.alpha = paused ? 0f : 1f;
                gameplayGroup.interactable = !paused;
                gameplayGroup.blocksRaycasts = !paused;
            }
            PausedChanged?.Invoke(paused);
        }

        /// <summary>
        /// Posicionamiento visual puntual, sin hacer al panel hijo de la cámara.
        /// Usa solo el rumbo horizontal: no hereda la inclinación ni el roll del visor.
        /// </summary>
        public void PositionInFrontOfViewer()
        {
            if (!panelRoot) return;
            var camera = viewerCamera;
            if (!camera)
            {
                var canvas = panelRoot.GetComponent<Canvas>();
                camera = canvas && canvas.worldCamera ? canvas.worldCamera : Camera.main;
            }
            if (!camera) return;
            var head = camera.transform;
            var forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            // Si el jugador mira verticalmente, su eje derecho conserva el rumbo.
            if (forward.sqrMagnitude < 0.0001f)
                forward = Vector3.Cross(Vector3.ProjectOnPlane(head.right, Vector3.up), Vector3.up);
            if (forward.sqrMagnitude < 0.0001f) forward = Vector3.forward;
            forward.Normalize();
            float distance = Mathf.Clamp(openingDistance, 1f, 2f);
            panelRoot.transform.SetPositionAndRotation(
                head.position + forward * distance + Vector3.up * verticalOffset,
                Quaternion.LookRotation(forward, Vector3.up));
        }

        public void RequestToggle()
        {
            if (IsPaused) RequestResume();
            else RequestPause();
        }

        public void RequestPause()
        {
            if (IsPaused) return;
            buttonFeedbackRequested.Invoke();
            pauseRequested.Invoke();
        }

        public void RequestResume()
        {
            if (!IsPaused) return;
            buttonFeedbackRequested.Invoke();
            resumeRequested.Invoke();
        }

        public void RequestRestart()
        {
            buttonFeedbackRequested.Invoke();
            if (confirmation) confirmation.Ask("¿Reiniciar el nivel?", "Se perderá el progreso de este nivel.", restartRequested.Invoke);
            else restartRequested.Invoke();
        }

        public void RequestExit()
        {
            buttonFeedbackRequested.Invoke();
            if (confirmation) confirmation.Ask("¿Volver a la caseta?", "Saldrás de la partida actual.", exitRequested.Invoke);
            else exitRequested.Invoke();
        }

        void OnTogglePerformed(InputAction.CallbackContext context)
        {
            RequestToggle();
        }
    }
}
