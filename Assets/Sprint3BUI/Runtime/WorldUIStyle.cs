using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FishingRV.UI
{
    /// <summary>
    /// Pergamino y madera para las vistas secundarias. El menú ilustrado original
    /// se protege explícitamente: conserva sus sprites, distribución y colores.
    /// Solo modifica gráficos: conserva los eventos, acciones y estado de los botones.
    /// Se aplica al montar/abrir una vista, nunca mediante un Update global.
    /// </summary>
    public static class WorldUIStyle
    {
        public static readonly Color Ink = new Color32(24, 53, 62, 255);
        public static readonly Color Panel = new Color32(255, 240, 208, 255);
        public static readonly Color ButtonNormal = Color.white;
        public static readonly Color ButtonHover = new Color(1.2f, 1.13f, 0.95f, 1f);
        public static readonly Color ButtonPressed = new Color(0.82f, 0.74f, 0.59f, 1f);
        public static readonly Color ButtonDisabled = new Color(0.45f, 0.45f, 0.45f, 0.6f);
        static Sprite panelSprite;
        static Sprite buttonSprite;

        public static void ApplyPanel(Image image, float opacity = 0.96f)
        {
            if (!image) return;
            if (image.canvas && image.canvas.name == "Menu_RV") return;
            if (!panelSprite) panelSprite = Resources.Load<Sprite>("SereneLakeUI/panel_pergamino");
            image.sprite = panelSprite;
            image.overrideSprite = null;
            image.type = panelSprite ? Image.Type.Sliced : Image.Type.Simple;
            image.pixelsPerUnitMultiplier = image.rectTransform.rect.height < 400f ? 3f : 1.5f;
            var color = panelSprite ? Color.white : Panel;
            color.a = Mathf.Clamp01(opacity);
            image.color = color;
        }

        public static void ApplyText(TMP_Text label)
        {
            if (!label) return;
            label.color = Ink;
            label.raycastTarget = false;
            if (label.name == "Cabecera") ApplyWoodLabel(label);
        }

        public static void ApplyButton(Button button, string title = null, TMP_FontAsset font = null)
        {
            if (!button) return;
            var owner = button.GetComponentInParent<Canvas>();
            if (owner && owner.name == "Menu_RV") return;
            var image = button.targetGraphic as Image;
            if (!image) image = button.GetComponent<Image>();
            if (image)
            {
                if (!buttonSprite) buttonSprite = Resources.Load<Sprite>("SereneLakeUI/boton_madera");
                image.sprite = buttonSprite;
                image.overrideSprite = null;
                image.type = Image.Type.Simple;
                image.preserveAspect = false;
                image.color = Color.white;
                image.raycastTarget = true;
                button.targetGraphic = image;
            }
            button.transition = Selectable.Transition.ColorTint;
            var colors = button.colors;
            colors.normalColor = ButtonNormal;
            colors.highlightedColor = ButtonHover;
            colors.pressedColor = ButtonPressed;
            colors.selectedColor = ButtonNormal;
            colors.disabledColor = ButtonDisabled;
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.12f;
            button.colors = colors;
            button.navigation = new Navigation { mode = Navigation.Mode.None };

            var label = button.GetComponentInChildren<TMP_Text>(true);
            if (!label)
            {
                var child = new GameObject("Texto", typeof(RectTransform), typeof(TextMeshProUGUI));
                child.layer = button.gameObject.layer;
                child.transform.SetParent(button.transform, false);
                label = child.GetComponent<TextMeshProUGUI>();
                label.font = font ? font : TMP_Settings.defaultFontAsset;
                label.text = title ?? button.name;
            }
            if (font) label.font = font;
            if (title != null) label.text = title;
            // 32 unidades a escala 0.0015. El menú usa 0.0011: conserva el mismo
            // tamaño físico de letra calculando solo su escala de presentación.
            var canvas = button.GetComponentInParent<Canvas>();
            float scale = canvas ? Mathf.Abs(canvas.transform.lossyScale.y) : 0.0015f;
            label.fontSize = scale > 0.00001f ? 0.048f / scale : 32f;
            label.enableAutoSizing = false;
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Center;
            label.margin = new Vector4(14f, 3f, 14f, 3f);
            ApplyText(label);
            ApplyWoodLabel(label);
            var rect = label.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = Vector2.zero;
        }

        public static void ApplyView(GameObject root)
        {
            if (!root) return;
            if (root.name == "Menu_RV") return;
            foreach (var canvas in root.GetComponentsInChildren<Canvas>(true))
            {
                var image = canvas.GetComponent<Image>();
                if (image) ApplyPanel(image, image.color.a);
            }
            foreach (var label in root.GetComponentsInChildren<TMP_Text>(true)) ApplyText(label);
            foreach (var button in root.GetComponentsInChildren<Button>(true)) ApplyButton(button);
        }

        static void ApplyWoodLabel(TMP_Text label)
        {
            label.color = new Color32(255, 245, 222, 255);
            label.outlineColor = new Color32(43, 27, 12, 255);
            label.outlineWidth = 0.18f;
        }
    }
}
