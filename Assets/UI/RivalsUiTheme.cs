using UnityEngine;
using UnityEngine.UI;

namespace Rivals.UI
{
    public sealed class RivalsUiTheme : ScriptableObject
    {
        [SerializeField] private Font display;
        [SerializeField] private Sprite navyPlate, goldPlate;
        [SerializeField] private Texture2D symbols;

        private static RivalsUiTheme current;
        private static RivalsUiTheme Current => current ? current : current = Resources.Load<RivalsUiTheme>("Rivals UI Theme");
        internal static readonly Color Ink = new Color32(39, 23, 17, 255);
        internal static readonly Color Cream = new Color32(255, 232, 190, 255);
        internal static readonly Color Gold = new Color32(255, 201, 113, 255);
        internal static readonly Color Pale = new Color32(199, 225, 228, 255);

        internal static RectTransform Box(string name, Transform parent, float left, float bottom, float right, float top)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            Place(rect, left, bottom, right, top);
            return rect;
        }

        internal static void Place(RectTransform rect, float left, float bottom, float right, float top)
        {
            rect.anchorMin = new Vector2(left, bottom);
            rect.anchorMax = new Vector2(right, top);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        internal static Image Plate(RectTransform rect, bool gold = false)
        {
            var image = rect.GetComponent<Image>();
            if (!image) image = rect.gameObject.AddComponent<Image>();
            var theme = Current;
            image.sprite = theme ? gold ? theme.goldPlate : theme.navyPlate : null;
            image.type = image.sprite ? Image.Type.Sliced : Image.Type.Simple;
            image.color = image.sprite ? Color.white : gold ? Gold : new Color32(13, 34, 47, 255);
            image.raycastTarget = false;
            return image;
        }

        internal static void StyleButton(Button button, bool gold = false)
        {
            button.targetGraphic = Plate((RectTransform)button.transform, gold);
            button.targetGraphic.raycastTarget = true;
            button.transition = Selectable.Transition.ColorTint;
            var colors = ColorBlock.defaultColorBlock;
            colors.pressedColor = new Color32(187, 175, 153, 255);
            colors.selectedColor = new Color32(223, 239, 239, 255);
            colors.disabledColor = new Color32(125, 140, 148, 255);
            button.colors = colors;
        }

        internal static Button Action(RectTransform rect, string caption, Font body, bool gold, int max = 34)
        {
            var button = rect.gameObject.AddComponent<Button>();
            StyleButton(button, gold);
            Label(Box("Label", rect, .045f, .08f, .955f, .94f), body, caption, max, gold ? Ink : Cream, display: true);
            return button;
        }

        internal static Text Label(RectTransform rect, Font font, string caption, int max, Color color,
            TextAnchor align = TextAnchor.MiddleCenter, bool display = false)
        {
            var text = rect.gameObject.AddComponent<Text>();
            text.font = font;
            text.text = caption;
            text.color = color;
            text.alignment = align;
            text.raycastTarget = false;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 9;
            text.resizeTextMaxSize = max;
            if (display) UseDisplay(text);
            return text;
        }

        internal static void UseDisplay(Text text)
        {
            var theme = Current;
            if (theme && theme.display) text.font = theme.display;
            text.fontStyle = FontStyle.Normal;
        }

        internal static void Symbol(Transform parent, int index, float left, float bottom, float right, float top)
        {
            var theme = Current;
            if (!theme || !theme.symbols) return;
            var bounds = Box("Icon Bounds", parent, left, bottom, right, top);
            var rect = Box("Icon", bounds, 0, 0, 1, 1);
            var icon = rect.gameObject.AddComponent<RawImage>();
            icon.texture = theme.symbols;
            icon.uvRect = new Rect(index / 6f, 0, 1 / 6f, 1);
            icon.raycastTarget = false;
            var fit = rect.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = 1;
        }
    }
}
