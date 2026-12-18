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

        [Header("Navegación de la caseta; no se cargan escenas desde esta vista")]
        [SerializeField] UnityEvent closeRequested = new UnityEvent();
        [SerializeField] UnityEvent playRequested = new UnityEvent();

        [Header("Contenido editable: valores del documento de diseño")]
        [SerializeField] TutorialPage[] pages =
        {
            new TutorialPage("Controles con mandos",
                "<b>Coger</b> · Pulsa el agarre (grip) junto a la caña.\n"
                + "<b>Lanzar</b> · Mantén el gatillo, haz el gesto de lanzamiento y suéltalo.\n"
                + "<b>Recoger</b> · Mantén el gatillo y tira de la caña hacia atrás.\n"
                + "<b>Moverte</b> · Usa el teletransporte del mando.\n"
                + "<b>Elegir opciones</b> · Apunta con el rayo y pulsa el gatillo.\n"
                + "<b>Pausa</b> · Usa el botón asignado al menú."),
            new TutorialPage("Objetivo del juego",
                "Consigue los puntos objetivo antes de que termine el tiempo.\n\n"
                + "<b>1.</b> Lanza hacia una marca de color en el agua.\n"
                + "<b>2.</b> Espera la picada: boya hundida, sonido y vibración.\n"
                + "<b>3.</b> Recoge dentro de la ventana para capturar el pez.\n\n"
                + "Si recoges antes o demasiado tarde, el pez escapa. "
                + "Al acabar el nivel verás si puedes avanzar o repetir."),
            new TutorialPage("Rarezas de los peces",
                "<color=#4D5960><b>GRIS</b></color> · Común · Perca\n\n"
                + "<color=#23753D><b>VERDE</b></color> · Poco común · Trucha\n\n"
                + "<color=#1F5F9E><b>AZUL</b></color> · Raro · Black bass\n\n"
                + "<color=#7139A4><b>VIOLETA</b></color> · Épico · Lucio\n\n"
                + "<color=#8B5710><b>DORADO</b></color> · Legendario · Siluro gigante"),
            new TutorialPage("Puntos y progresión",
                "Común: <b>10</b> · Poco común: <b>20</b> puntos.\n"
                + "Raro: <b>40</b> · Épico: <b>60</b> puntos.\n"
                + "Legendario: <b>100</b> puntos.\n\n"
                + "Cada captura añade los puntos de su rareza al total de la partida.\n\n"
                + "Cuanto más raro es el pez, menos tiempo tienes para recoger. "
                + "Los peces escapados no suman puntos.")
        };

        [Header("Hugo puede conectar aquí el sonido común de los botones")]
        [SerializeField] UnityEvent pageChanged = new UnityEvent();

        int currentPage;
        public int CurrentPageIndex => currentPage;
        public int PageCount => pages == null ? 0 : pages.Length;
        public UnityEvent PageChanged => pageChanged;
        public UnityEvent CloseRequested => closeRequested;
        public UnityEvent PlayRequested => playRequested;

        void OnEnable()
        {
            WorldUIStyle.ApplyView(gameObject);
            if (previousButton) previousButton.onClick.AddListener(PreviousPage);
            if (nextButton) nextButton.onClick.AddListener(NextPage);
            if (closeButton) closeButton.onClick.AddListener(RequestClose);
            if (playButton) playButton.onClick.AddListener(RequestPlay);
            currentPage = Mathf.Clamp(currentPage, 0, Mathf.Max(0, PageCount - 1));
            RenderPage();
        }

        void OnDisable()
        {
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
        }

        void RequestClose() { closeRequested.Invoke(); }
        void RequestPlay() { playRequested.Invoke(); }

        void RenderPage()
        {
            TutorialPage page = PageCount > 0 ? pages[currentPage] : null;
            if (titleText) titleText.text = page == null ? "Instrucciones" : page.title;
            if (bodyText) bodyText.text = page == null ? string.Empty : page.content;
            if (pageText) pageText.text = PageCount == 0 ? "0 / 0" : (currentPage + 1) + " / " + PageCount;
            if (previousButton) previousButton.interactable = PageCount > 0 && currentPage > 0;
            if (nextButton) nextButton.interactable = PageCount > 0 && currentPage < PageCount - 1;
        }
    }
}
