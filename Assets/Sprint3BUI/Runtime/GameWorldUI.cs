using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace FishingRV.UI
{
    /// <summary>
    /// Vista pasiva. Juanba entrega valores y resultados ya calculados.
    /// No suma puntos, no cuenta tiempo y no decide el resultado del nivel.
    /// El propietario de la partida decide también cuándo ocultar los avisos.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GameWorldUI : MonoBehaviour
    {
        [Header("Marcador")]
        [SerializeField] TMP_Text scoreText;
        [SerializeField] TMP_Text levelText;
        [SerializeField] TMP_Text timeText;

        [Header("Avisos: un hijo visual, separado de este componente")]
        [SerializeField] GameObject noticeRoot;
        [SerializeField] TMP_Text noticeTitle;
        [SerializeField] TMP_Text noticeBody;
        [SerializeField] Image noticeAccent;

        [Header("Fin de nivel: resultado decidido por la Tarea 5")]
        [SerializeField] GameObject levelEndRoot;
        [SerializeField] TMP_Text levelEndTitle;
        [SerializeField] TMP_Text levelEndBody;
        [SerializeField] Button nextLevelButton;
        [SerializeField] Button retryButton;
        [SerializeField] Button menuButton;

        [Header("Solicitudes hacia la lógica de la partida")]
        [SerializeField] UnityEvent nextLevelRequested = new UnityEvent();
        [SerializeField] UnityEvent retryRequested = new UnityEvent();
        [SerializeField] UnityEvent menuRequested = new UnityEvent();
        [SerializeField] UnityEvent buttonFeedbackRequested = new UnityEvent();

        public UnityEvent NextLevelRequested => nextLevelRequested;
        public UnityEvent RetryRequested => retryRequested;
        public UnityEvent MenuRequested => menuRequested;
        public UnityEvent ButtonFeedbackRequested => buttonFeedbackRequested;

        void OnEnable()
        {
            WorldUIStyle.ApplyView(gameObject);
            if (nextLevelButton) nextLevelButton.onClick.AddListener(RequestNextLevel);
            if (retryButton) retryButton.onClick.AddListener(RequestRetry);
            if (menuButton) menuButton.onClick.AddListener(RequestMenu);
        }

        void OnDisable()
        {
            if (nextLevelButton) nextLevelButton.onClick.RemoveListener(RequestNextLevel);
            if (retryButton) retryButton.onClick.RemoveListener(RequestRetry);
            if (menuButton) menuButton.onClick.RemoveListener(RequestMenu);
        }

        public void SetScore(int score)
        {
            if (scoreText) scoreText.text = score.ToString(CultureInfo.InvariantCulture);
        }

        public void SetLevel(int level)
        {
            if (levelText) levelText.text = level.ToString(CultureInfo.InvariantCulture);
        }

        /// <param name="formattedTime">Ejemplo: "02:15". La Tarea 5 lleva el reloj.</param>
        public void SetTimeText(string formattedTime)
        {
            if (timeText) timeText.text = formattedTime ?? string.Empty;
        }

        public void SetMatchState(int score, int level, string formattedTime)
        {
            SetScore(score);
            SetLevel(level);
            SetTimeText(formattedTime);
        }

        public void ShowBite()
        {
            ShowBite("La boya se ha hundido. ¡Recoge ahora!");
        }

        public void ShowBite(string message)
        {
            ShowNotice("¡PICADA!", message, new Color32(255, 215, 110, 255));
        }

        public void ShowCapture(string fishName, string rarity, int awardedPoints)
        {
            // awardedPoints es solo el texto de esta captura: NO cambia el total.
            string detail = fishName + " · " + rarity + "\n"
                + awardedPoints.ToString(CultureInfo.InvariantCulture) + " puntos";
            ShowNotice("¡CAPTURA!", detail, new Color32(109, 224, 179, 255));
        }

        public void ShowEscaped(string message)
        {
            ShowNotice("PEZ ESCAPADO", message, new Color32(255, 167, 146, 255));
        }

        public void HideNotice()
        {
            if (noticeRoot) noticeRoot.SetActive(false);
        }

        /// <summary>Los dos booleanos son decisiones de la Tarea 5, nunca de la vista.</summary>
        public void ShowLevelEnd(string title, string details, bool canAdvance, bool canRetry)
        {
            HideNotice();
            if (levelEndTitle) levelEndTitle.text = title ?? string.Empty;
            if (levelEndBody) levelEndBody.text = details ?? string.Empty;
            if (nextLevelButton) nextLevelButton.gameObject.SetActive(canAdvance);
            if (retryButton) retryButton.gameObject.SetActive(canRetry);
            if (levelEndRoot) levelEndRoot.SetActive(true);
        }

        public void HideLevelEnd()
        {
            if (levelEndRoot) levelEndRoot.SetActive(false);
        }

        public void ResetView()
        {
            if (scoreText) scoreText.text = "--";
            if (levelText) levelText.text = "--";
            if (timeText) timeText.text = "--:--";
            HideNotice();
            HideLevelEnd();
        }

        void ShowNotice(string title, string body, Color accent)
        {
            if (noticeTitle) noticeTitle.text = title ?? string.Empty;
            if (noticeBody) noticeBody.text = body ?? string.Empty;
            if (noticeAccent) noticeAccent.color = accent;
            if (noticeRoot) noticeRoot.SetActive(true);
        }

        void RequestNextLevel()
        {
            buttonFeedbackRequested.Invoke();
            nextLevelRequested.Invoke();
        }

        void RequestRetry()
        {
            buttonFeedbackRequested.Invoke();
            retryRequested.Invoke();
        }

        void RequestMenu()
        {
            buttonFeedbackRequested.Invoke();
            menuRequested.Invoke();
        }
    }
}
