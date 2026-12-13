#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.InputSystem;

namespace FishingRV.UI
{
    /// <summary>
    /// T007: prueba temporal SOLO EDITOR. Valores literales para comprobar
    /// las vistas sin Juanba. Desactivar este objeto al integrar la partida real.
    /// </summary>
    [DisallowMultipleComponent]
    public class GameUIMockTester : MonoBehaviour
    {
        [SerializeField] GameWorldUI gameUI;
        [SerializeField] PauseMenuWorldUI pauseUI;
        [SerializeField] BlackboardTutorialUI tutorialUI;

        protected virtual void Reset() { gameObject.tag = "EditorOnly"; }

        protected virtual void OnEnable()
        {
            if (pauseUI)
            {
                pauseUI.PauseRequested.AddListener(ConfirmPause);
                pauseUI.ResumeRequested.AddListener(ConfirmResume);
                pauseUI.RestartRequested.AddListener(ConfirmRestart);
                pauseUI.ExitRequested.AddListener(ConfirmExit);
            }
            if (gameUI)
            {
                gameUI.NextLevelRequested.AddListener(ConfirmNext);
                gameUI.RetryRequested.AddListener(ConfirmRestart);
                gameUI.MenuRequested.AddListener(ConfirmExit);
            }
        }

        protected virtual void OnDisable()
        {
            if (pauseUI)
            {
                pauseUI.PauseRequested.RemoveListener(ConfirmPause);
                pauseUI.ResumeRequested.RemoveListener(ConfirmResume);
                pauseUI.RestartRequested.RemoveListener(ConfirmRestart);
                pauseUI.ExitRequested.RemoveListener(ConfirmExit);
            }
            if (gameUI)
            {
                gameUI.NextLevelRequested.RemoveListener(ConfirmNext);
                gameUI.RetryRequested.RemoveListener(ConfirmRestart);
                gameUI.MenuRequested.RemoveListener(ConfirmExit);
            }
        }

        protected virtual void Start()
        {
            if (gameUI) gameUI.SetMatchState(0, 1, "03:00");
            if (pauseUI) pauseUI.SetPaused(false);
        }

        protected virtual void Update()
        {
            var keys = Keyboard.current;
            if (keys == null) return;
            if (gameUI)
            {
                if (keys.digit1Key.wasPressedThisFrame) gameUI.SetMatchState(120, 2, "02:15");
                if (keys.digit2Key.wasPressedThisFrame) gameUI.ShowBite();
                if (keys.digit3Key.wasPressedThisFrame) gameUI.ShowCapture("Trucha", "Poco común", 20);
                if (keys.digit4Key.wasPressedThisFrame) gameUI.ShowEscaped("Has recogido demasiado pronto.");
                if (keys.digit5Key.wasPressedThisFrame)
                    gameUI.ShowLevelEnd("Nivel superado", "Puntos: 180\nObjetivo: 180", true, true);
                if (keys.digit6Key.wasPressedThisFrame)
                    gameUI.ShowLevelEnd("Inténtalo otra vez", "Puntos: 80\nObjetivo: 100", false, true);
                if (keys.digit7Key.wasPressedThisFrame) { gameUI.HideNotice(); gameUI.HideLevelEnd(); }
                if (keys.digit0Key.wasPressedThisFrame) gameUI.ResetView();
            }
            if (keys.pKey.wasPressedThisFrame && pauseUI) pauseUI.RequestToggle();
            if (keys.leftBracketKey.wasPressedThisFrame && tutorialUI) tutorialUI.PreviousPage();
            if (keys.rightBracketKey.wasPressedThisFrame && tutorialUI) tutorialUI.NextPage();
        }

        void ConfirmPause() { pauseUI.SetPaused(true); }
        void ConfirmResume() { pauseUI.SetPaused(false); }
        void ConfirmRestart()
        {
            if (pauseUI) pauseUI.SetPaused(false);
            if (gameUI) { gameUI.ResetView(); gameUI.SetMatchState(0, 1, "03:00"); }
            Debug.Log("MOCK: solicitud de reinicio recibida. No se ha reiniciado una partida real.", this);
        }
        void ConfirmExit()
        {
            if (pauseUI) pauseUI.SetPaused(false);
            if (gameUI) gameUI.HideLevelEnd();
            Debug.Log("MOCK: solicitud de volver a la caseta recibida. No se ha cargado ninguna escena.", this);
        }
        void ConfirmNext()
        {
            if (pauseUI) pauseUI.SetPaused(false);
            if (gameUI) { gameUI.HideLevelEnd(); gameUI.SetMatchState(0, 2, "03:00"); }
            Debug.Log("MOCK: se muestran datos de ejemplo del nivel 2. La partida real sigue siendo responsabilidad de Tarea 5.", this);
        }
    }
}
#endif
