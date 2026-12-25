using System;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace FishingRV.UI
{
    /// <summary>Páginas de una pizarra fija en la caseta. No sigue al jugador.</summary>
    [DisallowMultipleComponent]
    public sealed class BlackboardTutorialUI : MonoBehaviour
    {
        [Serializable]
        public sealed class TutorialPage
        {
            public string title;
            [TextArea(6, 16)] public string content;

            public TutorialPage(string title, string content)
            {
                this.title = title;
                this.content = content;
            }
        }

        [Header("Canvas hijo del UIAnchor de la pizarra")]
        [SerializeField] CanvasGroup contentGroup;
        [SerializeField] TMP_Text titleText;
        [SerializeField] TMP_Text bodyText;
        [SerializeField] TMP_Text pageText;
        [SerializeField] Button previousButton;
        [SerializeField] Button nextButton;
        [SerializeField] Button closeButton;
        [SerializeField] Button playButton;
        [Tooltip("Canvas de las páginas. Nunca la raíz del controlador ni Menu_RV.")]
        [SerializeField] GameObject boardVisualRoot;
        [SerializeField] GameObject closedVisualRoot;
        [Tooltip("En la pizarra central, la vista cerrada es el menú ilustrado gestionado por MenuRVController.")]
        [SerializeField] bool showClosedVisual = true;
        [SerializeField] GameObject supportRoot;
        [SerializeField] Button openButton;
        [SerializeField] UnityEvent openRequested = new UnityEvent();

        [Header("Fondo ilustrado de instrucciones; no cambia el modelo de la pizarra")]
        [SerializeField] Sprite backgroundArtwork;
        [SerializeField] Image readabilityOverlay;
        [SerializeField] Color readabilityTint = new Color(0.012f, 0.035f, 0.055f, 0.8f);
        [Tooltip("Aplica la superficie de madera de la caseta al fondo de las páginas.")]
        [SerializeField] bool usePhysicalBoardSurface;
        [SerializeField] GameObject worldControlsRoot;

        [Header("Navegación de la caseta; no se cargan escenas desde esta vista")]
        [SerializeField] UnityEvent closeRequested = new UnityEvent();
        [SerializeField] UnityEvent playRequested = new UnityEvent();

        [Header("Contenido editable: valores del documento de diseño")]
        [SerializeField] TutorialPage[] pages =
        {
            new TutorialPage("Controles con mandos",
                "<b>Coger / soltar</b> · Pulsa el grip junto al mango.\n<b>Apuntar</b> · Sitúa el aro azul sobre una marca.\n<b>Lanzar</b> · Mantén gatillo, lanza y suéltalo.\n\n<b>Recoger</b> · En la picada, gatillo y tirón atrás.\n<b>Moverte</b> · Teletransporte con el mando.\n<b>Pausa</b> · Pulsa el botón de menú del mando."),
            new TutorialPage("Tu objetivo",
                "<b>Alcanza la meta de puntos antes de que acabe el tiempo.</b>\n\n<b>1.</b> Lanza hacia una marca de pesca.\n<b>2.</b> Espera la boya hundida, sonido y vibración.\n<b>3.</b> Recoge a tiempo para capturar el pez.\n\nAl terminar verás si puedes avanzar o repetir."),
            new TutorialPage("Reconoce las rarezas",
                "<color=#D0D5D8><b>GRIS · COMÚN</b></color> · Perca\n\n<color=#9BE0AB><b>VERDE · POCO COMÚN</b></color> · Trucha\n\n<color=#91CBFF><b>AZUL · RARO</b></color> · Black bass\n\n<color=#D8B5FF><b>VIOLETA · ÉPICO</b></color> · Lucio\n\n<color=#FFE09A><b>DORADO · LEGENDARIO</b></color> · Siluro gigante"),
            new TutorialPage("Cada captura cuenta",
                "<b>Puntos por rareza</b>\n\nComún · <b>10 puntos</b>\nPoco común · <b>20 puntos</b>\nRaro · <b>40 puntos</b>\nÉpico · <b>60 puntos</b>\nLegendario · <b>100 puntos</b>\n\nLos peces escapados no suman puntos.")
        };

        [Header("Hugo puede conectar aquí el sonido común de los botones")]
        [SerializeField] UnityEvent pageChanged = new UnityEvent();

        int currentPage;
        public int CurrentPageIndex => currentPage;
        public TMP_Text BodyText => bodyText;
        public int PageCount => pages == null ? 0 : pages.Length;
        public UnityEvent PageChanged => pageChanged;
        public UnityEvent CloseRequested => closeRequested;
        public UnityEvent PlayRequested => playRequested;
        public UnityEvent OpenRequested => openRequested;

        void OnEnable()
        {
            WorldUIStyle.ApplyView(boardVisualRoot ? boardVisualRoot : gameObject);
            ApplyBoardStyle();
            if (openButton) openButton.onClick.AddListener(RequestOpen);
            if (previousButton) previousButton.onClick.AddListener(PreviousPage);
            if (nextButton) nextButton.onClick.AddListener(NextPage);
            if (closeButton) closeButton.onClick.AddListener(RequestClose);
            if (playButton) playButton.onClick.AddListener(RequestPlay);
            currentPage = Mathf.Clamp(currentPage, 0, Mathf.Max(0, PageCount - 1));
            RenderPage();
        }

        void OnDisable()
        {
            if (openButton) openButton.onClick.RemoveListener(RequestOpen);
            if (previousButton) previousButton.onClick.RemoveListener(PreviousPage);
            if (nextButton) nextButton.onClick.RemoveListener(NextPage);
            if (closeButton) closeButton.onClick.RemoveListener(RequestClose);
            if (playButton) playButton.onClick.RemoveListener(RequestPlay);
        }

        public void NextPage() { SetPage(currentPage + 1); }
        public void PreviousPage() { SetPage(currentPage - 1); }
        public void ShowFirstPage() { currentPage = 0; RenderPage(); }

        public void SetPage(int index)
        {
            if (PageCount == 0) { RenderPage(); return; }
            int next = Mathf.Clamp(index, 0, PageCount - 1);
            if (next == currentPage) { RenderPage(); return; }
            currentPage = next;
            RenderPage();
            pageChanged.Invoke();
        }

        public void Show() { SetVisible(true); }
        public void Hide() { SetVisible(false); }
        public void SetAvailable(bool available) { if (supportRoot) supportRoot.SetActive(available); }
        public void RequestOpen() { ShowFirstPage(); Show(); openRequested.Invoke(); }

        public void SetVisible(bool visible)
        {
            if (worldControlsRoot) worldControlsRoot.SetActive(visible);
            if (contentGroup)
            {
                contentGroup.alpha = visible ? 1f : 0f;
                contentGroup.interactable = visible;
                contentGroup.blocksRaycasts = visible;
            }
            if (boardVisualRoot && boardVisualRoot != gameObject)
                boardVisualRoot.SetActive(visible);
            if (closedVisualRoot) closedVisualRoot.SetActive(showClosedVisual && !visible);
        }

        void RequestClose() { Hide(); closeRequested.Invoke(); }
        void RequestPlay() { playRequested.Invoke(); }

        void RenderPage()
        {
            currentPage = Mathf.Clamp(currentPage, 0, Mathf.Max(0, PageCount - 1));
            TutorialPage page = PageCount > 0 ? pages[currentPage] : null;
            if (titleText) titleText.text = page == null ? "Instrucciones" : page.title;
            if (bodyText) bodyText.text = page == null ? string.Empty : page.content;
            if (pageText) pageText.text = PageCount == 0 ? "0 / 0" : (currentPage + 1) + " / " + PageCount;
            if (previousButton) previousButton.interactable = PageCount > 0 && currentPage > 0;
            if (nextButton) nextButton.interactable = PageCount > 0 && currentPage < PageCount - 1;
        }

        void ApplyBoardStyle()
        {
            if (contentGroup)
            {
                var background = contentGroup.GetComponent<Image>();
                if (background && usePhysicalBoardSurface)
                {
                    WorldUIStyle.ApplyBoardSurface(background);
                }
                else if (background && backgroundArtwork)
                {
                    background.sprite = backgroundArtwork;
                    background.overrideSprite = null;
                    background.type = Image.Type.Simple;
                    background.preserveAspect = false;
                    background.pixelsPerUnitMultiplier = 1f;
                    background.color = Color.white;
                }
                else if (background) WorldUIStyle.ApplyPanel(background);
                if (readabilityOverlay)
                {
                    readabilityOverlay.gameObject.SetActive(!usePhysicalBoardSurface && backgroundArtwork != null);
                    readabilityOverlay.color = readabilityTint;
                    readabilityOverlay.raycastTarget = false;
                }
                foreach (var label in contentGroup.GetComponentsInChildren<TMP_Text>(true))
                    WorldUIStyle.ApplyBoardText(label);
                if (bodyText)
                {
                    // El cuerpo conserva su fuente Sans SDF de lectura; los títulos
                    // y etiquetas mantienen la fuente manuscrita del tablón.
                    bodyText.fontSize = 34f;
                    bodyText.enableAutoSizing = false;
                    bodyText.lineSpacing = 1.5f;
                    bodyText.alignment = TextAlignmentOptions.TopLeft;
                }
            }
            if (closedVisualRoot) WorldUIStyle.ApplyView(closedVisualRoot);
            if (openButton)
            {
                WorldUIStyle.ApplyButton(openButton);
                WorldUIButtonFeedback.Ensure(openButton);
            }
        }
    }
}
