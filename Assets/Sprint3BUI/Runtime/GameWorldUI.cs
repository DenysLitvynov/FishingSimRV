using System;
using System.Collections.Generic;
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
        [SerializeField] TMP_Text objectiveText;
        [SerializeField] TMP_Text[] pauseScoreCopies;
        [SerializeField] TMP_Text[] pauseLevelCopies;
        [SerializeField] TMP_Text[] pauseTimeCopies;
        [SerializeField] TMP_Text[] pauseObjectiveCopies;
        [SerializeField] WorldUIConfirmation confirmation;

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
        public event Action<float> NoticePresented;
        public event Action NoticeHidden;
        public event Action<bool> LevelEndVisibilityChanged;
        public bool IsResultVisible => levelEndRoot && levelEndRoot.activeSelf;
        string latestScore = "--", latestLevel = "--", latestTime = "--:--", latestObjective = "Meta --";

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
            latestScore = score.ToString(CultureInfo.InvariantCulture);
            SetCopies(scoreText, pauseScoreCopies, latestScore);
        }

        public void SetLevel(int level)
        {
            latestLevel = level.ToString(CultureInfo.InvariantCulture);
            SetCopies(levelText, pauseLevelCopies, latestLevel);
        }

        /// <param name="formattedTime">Ejemplo: "02:15". La Tarea 5 lleva el reloj.</param>
        public void SetTimeText(string formattedTime)
        {
            latestTime = formattedTime ?? string.Empty;
            SetCopies(timeText, pauseTimeCopies, latestTime);
        }

        /// <summary>Meta ya calculada y elegida por T005. Solo convierte el dato en texto.</summary>
        public void SetObjective(int objective)
        {
            latestObjective = "Meta " + objective.ToString(CultureInfo.InvariantCulture);
            SetCopies(objectiveText, pauseObjectiveCopies, latestObjective);
        }

        /// <summary>Reaplica el último estado recibido después de activar un Canvas oculto.</summary>
        public void RefreshMarkerViews()
        {
            SetCopies(scoreText, pauseScoreCopies, latestScore);
            SetCopies(levelText, pauseLevelCopies, latestLevel);
            SetCopies(timeText, pauseTimeCopies, latestTime);
            SetCopies(objectiveText, pauseObjectiveCopies, latestObjective);
        }

        static void SetCopies(TMP_Text primary, TMP_Text[] copies, string value)
        {
            if (primary) primary.text = value;
            if (copies == null) return;
            foreach (var copy in copies) if (copy) copy.text = value;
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
            NoticeHidden?.Invoke();
        }

        /// <summary>Texto, color y duración visual recibidos de T005; no modifica la partida.</summary>
        public void ShowMessage(string title, string details, Color accent, float visibleSeconds)
        {
            ShowNotice(title, details, accent, visibleSeconds);
        }

        /// <summary>Los dos booleanos son decisiones de la Tarea 5, nunca de la vista.</summary>
        public void ShowLevelEnd(string title, string details, bool canAdvance, bool canRetry)
        {
            HideNotice();
            if (levelEndTitle) levelEndTitle.text = title ?? string.Empty;
            if (levelEndBody) levelEndBody.text = WorldUIStyle.ReadableOnWood(details);
            if (nextLevelButton) nextLevelButton.gameObject.SetActive(canAdvance);
            if (retryButton) retryButton.gameObject.SetActive(canRetry);
            LayoutResultActions();
            if (levelEndRoot) levelEndRoot.SetActive(true);
            LevelEndVisibilityChanged?.Invoke(true);
        }

        public void HideLevelEnd()
        {
            if (levelEndRoot) levelEndRoot.SetActive(false);
            LevelEndVisibilityChanged?.Invoke(false);
        }

        public void ResetView()
        {
            latestScore = latestLevel = "--"; latestTime = "--:--"; latestObjective = "Meta --";
            SetCopies(scoreText, pauseScoreCopies, "--");
            SetCopies(levelText, pauseLevelCopies, "--");
            SetCopies(timeText, pauseTimeCopies, "--:--");
            SetCopies(objectiveText, pauseObjectiveCopies, "Meta --");
            HideNotice();
            HideLevelEnd();
        }

        void ShowNotice(string title, string body, Color accent, float visibleSeconds = 3f)
        {
            if (noticeTitle) noticeTitle.text = title ?? string.Empty;
            if (noticeBody) noticeBody.text = body ?? string.Empty;
            if (noticeAccent) noticeAccent.color = accent;
            if (noticeRoot) noticeRoot.SetActive(true);
            NoticePresented?.Invoke(visibleSeconds);
        }

        void LayoutResultActions()
        {
            // Distribución visual según los botones que T005 permite mostrar.
            var visible = new List<Button>(3);
            foreach (var button in new[] { nextLevelButton, retryButton, menuButton })
                if (button && button.gameObject.activeSelf) visible.Add(button);
            float width = visible.Count > 2 ? 262f : 370f;
            for (int i = 0; i < visible.Count; i++)
            {
                var rect = (RectTransform)visible[i].transform;
                rect.sizeDelta = new Vector2(width, 92f);
                rect.anchoredPosition = new Vector2((i - (visible.Count - 1) * 0.5f) * (width + 24f), -280f);
            }
        }

        void RequestNextLevel()
        {
            buttonFeedbackRequested.Invoke();
            nextLevelRequested.Invoke();
        }

        void RequestRetry()
        {
            buttonFeedbackRequested.Invoke();
            if (confirmation) confirmation.Ask("¿Repetir este nivel?", "El progreso de este nivel se reiniciará.", retryRequested.Invoke);
            else retryRequested.Invoke();
        }

        void RequestMenu()
        {
            buttonFeedbackRequested.Invoke();
            if (confirmation) confirmation.Ask("¿Volver a la caseta?", "Saldrás de la partida actual.", menuRequested.Invoke);
            else menuRequested.Invoke();
        }
    }
}
