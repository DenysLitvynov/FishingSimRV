using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FishingRV.UI
{
    /// <summary>Madera y botones comunes. Conserva el arte del menú principal original.</summary>
    public static class WorldUIStyle
    {
        public static readonly Color Ink = new Color32(45, 28, 14, 255);
        public static readonly Color Panel = new Color32(80, 48, 25, 255);
        public static readonly Color ButtonNormal = Color.white;
        public static readonly Color ButtonHover = new Color(1.16f, 1.10f, 0.96f, 1f);
        public static readonly Color ButtonPressed = new Color(0.79f, 0.68f, 0.51f, 1f);
        public static readonly Color ButtonDisabled = new Color(0.45f, 0.42f, 0.36f, 0.68f);
        static Sprite woodPanel;
        static Sprite buttonSprite;

        static void LoadWoodPanel()
        {
            if (woodPanel) return;
            var sprites = Resources.LoadAll<Sprite>("SereneLakeUI/panel_madera");
            if (sprites.Length > 0) woodPanel = sprites[0];
        }

        /// <summary>Superficie de madera visible, también en Menu_RV, sin depender de las luces de la caseta.</summary>
        public static void ApplyBoardSurface(Image image)
        {
            if (!image) return;
            LoadWoodPanel();
            image.enabled = true;
            image.material = null; // Material UI por defecto: mantiene el color de la textura en World Space.
            image.overrideSprite = null;
            image.sprite = woodPanel;
            image.type = woodPanel ? Image.Type.Sliced : Image.Type.Simple;
            image.preserveAspect = false;
            image.pixelsPerUnitMultiplier = woodPanel
                ? woodPanel.rect.height / Mathf.Max(1f, image.rectTransform.rect.height) : 1f;
            image.color = woodPanel ? new Color32(250, 229, 198, 255) : new Color32(111, 66, 31, 255);
            image.raycastTarget = false;
            var outline = image.GetComponent<Outline>();
            if (outline) outline.enabled = false;
            image.SetAllDirty();
        }

        /// <summary>Texto marfil con contorno marrón para leer encima de la veta.</summary>
        public static void ApplyBoardText(TMP_Text label)
        {
            if (!label) return;
            label.color = new Color32(255, 249, 235, 255);
            label.outlineColor = new Color32(39, 20, 8, 255);
            label.outlineWidth = 0.18f;
            label.raycastTarget = false;
        }

        public static void ApplyPanel(Image image, float opacity = 1f)
        {
            if (!image) return;
            var canvas = image.GetComponentInParent<Canvas>(true);
            if (canvas && canvas.name == "Menu_RV") return;
            LoadWoodPanel();
            image.sprite = woodPanel;
            image.overrideSprite = null;
            image.type = woodPanel ? Image.Type.Sliced : Image.Type.Simple;
            image.pixelsPerUnitMultiplier = woodPanel
                ? woodPanel.rect.height / Mathf.Max(1f, image.rectTransform.rect.height) : 1f;
            image.color = woodPanel ? new Color(0.88f, 0.79f, 0.67f, 1f) : Panel;
            var edge = image.GetComponent<Outline>();
            if (!edge) edge = image.gameObject.AddComponent<Outline>();
            edge.effectColor = new Color32(52, 29, 13, 230);
            edge.effectDistance = new Vector2(2f, -2f);
            edge.useGraphicAlpha = true;
        }

        public static void ApplyText(TMP_Text label)
        {
            if (!label) return;
            var owner = label.GetComponentInParent<Canvas>(true);
            if (owner && owner.name == "Menu_RV") return;
            label.color = new Color32(255, 246, 222, 255);
            label.outlineColor = new Color32(38, 21, 10, 255);
            label.outlineWidth = 0.15f;
            label.raycastTarget = false;
        }

        public static void ApplyButton(Button button, string title = null, TMP_FontAsset font = null)
        {
            if (!button) return;
            var owner = button.GetComponentInParent<Canvas>(true);
            if (owner && owner.name == "Menu_RV") return;
            if (!buttonSprite) buttonSprite = Resources.Load<Sprite>("SereneLakeUI/boton_madera");
            var image = button.targetGraphic as Image;
            if (!image) image = button.GetComponent<Image>();
            if (image)
            {
                image.sprite = buttonSprite;
                image.overrideSprite = null;
                image.type = buttonSprite && buttonSprite.border.sqrMagnitude > 0f ? Image.Type.Sliced : Image.Type.Simple;
                image.pixelsPerUnitMultiplier = buttonSprite
                    ? buttonSprite.rect.height / Mathf.Max(1f, ((RectTransform)button.transform).rect.height) : 1f;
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
            float scale = owner ? Mathf.Abs(owner.transform.lossyScale.y) : 0.0015f;
            label.fontSize = scale < 0.001f ? 30f : scale > 0.00001f ? 0.048f / scale : 32f;
            label.fontSizeMax = label.fontSize;
            label.fontSizeMin = label.fontSize - 2f;
            label.enableAutoSizing = true;
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Center;
            float left = 14f, right = 14f;
            if (buttonSprite && image && image.type == Image.Type.Sliced)
            {
                left = buttonSprite.border.x / image.pixelsPerUnitMultiplier + 8f;
                right = buttonSprite.border.z / image.pixelsPerUnitMultiplier + 8f;
            }
            label.margin = new Vector4(left, 3f, right, 3f);
            ApplyText(label);
            WorldUIButtonFeedback.Ensure(button);
            var rect = label.rectTransform;
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero; rect.sizeDelta = Vector2.zero;
        }

        public static void ApplyView(GameObject root)
        {
            if (!root || root.name == "Menu_RV") return;
            foreach (var canvas in root.GetComponentsInChildren<Canvas>(true))
            {
                var image = canvas.GetComponent<Image>();
                if (image) ApplyPanel(image);
            }
            foreach (var label in root.GetComponentsInChildren<TMP_Text>(true)) ApplyText(label);
            foreach (var button in root.GetComponentsInChildren<Button>(true)) ApplyButton(button);
        }

        /// <summary>Adapta solo el contraste del texto enriquecido recibido; conserva sus datos.</summary>
        public static string ReadableOnWood(string text)
        {
            return Regex.Replace(text ?? string.Empty, @"<color=(#[0-9a-fA-F]{6,8})>", match =>
            {
                Color original;
                if (!ColorUtility.TryParseHtmlString(match.Groups[1].Value, out original)) return match.Value;
                return "<color=#" + ColorUtility.ToHtmlStringRGB(Color.Lerp(original, Color.white, 0.58f)) + ">";
            });
        }
    }
}
