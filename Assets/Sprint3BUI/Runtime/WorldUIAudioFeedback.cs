using UnityEngine;

namespace FishingRV.UI
{
    /// <summary>Audio opcional, independiente del controlador de la partida.</summary>
    public sealed class WorldUIAudioFeedback : MonoBehaviour
    {
        [SerializeField] GameWorldUI gameUI;
        [SerializeField] PauseMenuWorldUI pauseUI;
        [SerializeField] AudioSource audioSource;
        [SerializeField] AudioClip clickClip;
        [SerializeField, Range(0f, 1f)] float volume = 0.32f;

        void Awake()
        {
            if (!audioSource) audioSource = GetComponent<AudioSource>();
            if (!audioSource) audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 0f;
            AudioJuego.Enrutar(audioSource, AudioJuego.Canal.Interfaz);
        }

        void OnEnable()
        {
            if (gameUI) gameUI.ButtonFeedbackRequested.AddListener(PlayClick);
            if (pauseUI) pauseUI.ButtonFeedbackRequested.AddListener(PlayClick);
        }

        void OnDisable()
        {
            if (gameUI) gameUI.ButtonFeedbackRequested.RemoveListener(PlayClick);
            if (pauseUI) pauseUI.ButtonFeedbackRequested.RemoveListener(PlayClick);
        }

        void PlayClick()
        {
            if (audioSource && clickClip) audioSource.PlayOneShot(clickClip, volume);
        }
    }
}
