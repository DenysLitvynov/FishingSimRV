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
            IsPaused = paused;
            if (panelRoot) panelRoot.SetActive(paused);
            if (openPauseButton) openPauseButton.interactable = !paused;
            if (gameplayGroup)
            {
                gameplayGroup.alpha = paused ? 0f : 1f;
                gameplayGroup.interactable = !paused;
                gameplayGroup.blocksRaycasts = !paused;
            }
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
            restartRequested.Invoke();
        }

        public void RequestExit()
        {
            buttonFeedbackRequested.Invoke();
            exitRequested.Invoke();
        }

        void OnTogglePerformed(InputAction.CallbackContext context)
        {
            RequestToggle();
        }
    }
}
