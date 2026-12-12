using UnityEngine;

namespace FishingRV.UI
{
    /// <summary>Adaptador al sonido de botones ya existente; no altera las vistas.</summary>
    public sealed class WorldUIAudioFeedback : MonoBehaviour
    {
        [SerializeField] GameWorldUI gameUI;
        [SerializeField] PauseMenuWorldUI pauseUI;

        void OnEnable()
        {
            if (gameUI) gameUI.ButtonFeedbackRequested.AddListener(MenuRVAudio.Click);
            if (pauseUI) pauseUI.ButtonFeedbackRequested.AddListener(MenuRVAudio.Click);
        }

        void OnDisable()
        {
            if (gameUI) gameUI.ButtonFeedbackRequested.RemoveListener(MenuRVAudio.Click);
            if (pauseUI) pauseUI.ButtonFeedbackRequested.RemoveListener(MenuRVAudio.Click);
        }
    }
}
