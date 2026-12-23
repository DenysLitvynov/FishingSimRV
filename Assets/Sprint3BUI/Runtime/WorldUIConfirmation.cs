using System;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace FishingRV.UI
{
    /// <summary>Confirmación visual reutilizable. La acción pertenece al coordinador de la partida.</summary>
    [DisallowMultipleComponent]
    public sealed class WorldUIConfirmation : MonoBehaviour
    {
        [SerializeField] GameObject panelRoot;
        [SerializeField] TMP_Text titleText;
        [SerializeField] TMP_Text bodyText;
        [SerializeField] Button acceptButton;
        [SerializeField] Button cancelButton;
        [SerializeField] CanvasGroup[] groupsToDim;
        UnityAction pending;
        float[] alphas;
        bool[] interactions;
        bool[] raycasts;
        public bool IsOpen => panelRoot && panelRoot.activeSelf;

        void Awake() { if (panelRoot) panelRoot.SetActive(false); }
        void OnEnable()
        {
            if (acceptButton) acceptButton.onClick.AddListener(Accept);
            if (cancelButton) cancelButton.onClick.AddListener(Cancel);
        }
        void OnDisable()
        {
            if (acceptButton) acceptButton.onClick.RemoveListener(Accept);
            if (cancelButton) cancelButton.onClick.RemoveListener(Cancel);
            Dismiss();
        }

        public void Ask(string title, string body, UnityAction action)
        {
            Dismiss();
            pending = action;
            if (titleText) titleText.text = title;
            if (bodyText) bodyText.text = body;
            int count = groupsToDim == null ? 0 : groupsToDim.Length;
            alphas = new float[count]; interactions = new bool[count]; raycasts = new bool[count];
            for (int i = 0; i < count; i++)
            {
                var group = groupsToDim[i];
                if (!group) continue;
                alphas[i] = group.alpha; interactions[i] = group.interactable; raycasts[i] = group.blocksRaycasts;
                group.alpha *= 0.35f; group.interactable = false; group.blocksRaycasts = false;
            }
            if (panelRoot)
            {
                var canvas = panelRoot.GetComponent<Canvas>();
                WorldUIPlacement.InFront(panelRoot.transform, canvas && canvas.worldCamera ? canvas.worldCamera : Camera.main, 1.35f, -0.1f);
                panelRoot.SetActive(true);
            }
        }

        public void Dismiss()
        {
            pending = null;
            if (panelRoot) panelRoot.SetActive(false);
            if (alphas == null) return;
            for (int i = 0; i < alphas.Length; i++)
            {
                var group = groupsToDim[i];
                if (!group) continue;
                group.alpha = alphas[i]; group.interactable = interactions[i]; group.blocksRaycasts = raycasts[i];
            }
            alphas = null;
        }

        public void Cancel() { MenuRVAudio.Click(); Dismiss(); }
        void Accept()
        {
            var action = pending;
            MenuRVAudio.Click();
            Dismiss();
            action?.Invoke();
        }
    }
}
