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
        [Tooltip("Hijo con madera y Canvas. Nunca el objeto de este controlador.")]
        [SerializeField] GameObject boardVisualRoot;
        [SerializeField] GameObject closedVisualRoot;
        [SerializeField] GameObject supportRoot;
        [SerializeField] Button openButton;
        [SerializeField] UnityEvent openRequested = new UnityEvent();

        [Header("Navegación de la caseta; no se cargan escenas desde esta vista")]
        [SerializeField] UnityEvent closeRequested = new UnityEvent();
        [SerializeField] UnityEvent playRequested = new UnityEvent();

        [Header("Contenido editable: valores del documento de diseño")]
        [SerializeField] TutorialPage[] pages =
        {
            new TutorialPage("Controles con mandos",
                "<b>Coger / soltar</b> · Pulsa el grip junto a la caña.\n<b>Apuntar</b> · El aro azul señala el destino.\n<b>Lanzar</b> · Gatillo y golpe hacia el aro amarillo.\n\n<b>Recoger</b> · Gatillo y caña hacia atrás.\n<b>Moverte</b> · Teletransporte con el mando.\n<b>Pausa</b> · Botón Menú o acceso Pausa del mando."),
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
        public int PageCount => pages == null ? 0 : pages.Length;
        public UnityEvent PageChanged => pageChanged;
        public UnityEvent CloseRequested => closeRequested;
        public UnityEvent PlayRequested => playRequested;
        public UnityEvent OpenRequested => openRequested;

        void OnEnable()
        {
            WorldUIStyle.ApplyView(boardVisualRoot ? boardVisualRoot : gameObject);
            ApplyChalkStyle();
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
            if (contentGroup)
            {
                contentGroup.alpha = visible ? 1f : 0f;
                contentGroup.interactable = visible;
                contentGroup.blocksRaycasts = visible;
            }
            if (boardVisualRoot && boardVisualRoot != gameObject)
                boardVisualRoot.SetActive(visible);
            if (closedVisualRoot) closedVisualRoot.SetActive(!visible);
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

        void ApplyChalkStyle()
        {
            if (contentGroup)
            {
                var background = contentGroup.GetComponent<Image>();
                if (background) { background.sprite = null; background.color = new Color32(17, 43, 34, 255); }
                foreach (var label in contentGroup.GetComponentsInChildren<TMP_Text>(true))
                    if (!label.GetComponentInParent<Button>(true)) label.color = new Color32(245, 245, 225, 255);
            }
            if (openButton)
            {
                WorldUIStyle.ApplyButton(openButton);
                WorldUIButtonFeedback.Ensure(openButton);
            }
        }
    }
}
