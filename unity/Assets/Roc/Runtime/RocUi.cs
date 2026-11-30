using UnityEngine;
using UnityEngine.UI;

namespace Roc
{
    public static class RocUi
    {
        const string Root = "Roc/Art/";
        public static readonly Color Gold = new Color32(227, 202, 158, 255);
        public static readonly Color Ink = new Color32(30, 23, 19, 255);
        public static readonly Color Paper = new Color32(214, 205, 187, 255);
        public static readonly Color Red = new Color32(182, 67, 53, 255);
        static Font typeface;
        public static Font Font => typeface ? typeface :
            typeface = Resources.Load<Font>(Root + "UI/NotoSerifSC") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        public static Sprite Sprite(string art) => string.IsNullOrEmpty(art) ? null : Resources.Load<Sprite>(Root + art);
        public static AudioClip Audio(string art) => string.IsNullOrEmpty(art) ? null : Resources.Load<AudioClip>(Root + art);

        public static RectTransform Rect(Transform parent, string name, Vector2 min, Vector2 max)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return rect;
        }

        public static Image Panel(Transform parent, string name, Color color, Vector2 min, Vector2 max)
        {
            var image = Rect(parent, name, min, max).gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        public static Image Sliced(Transform parent, string name, string uiSprite, Color tint, Vector2 min, Vector2 max)
        {
            var image = Panel(parent, name, tint, min, max);
            var sprite = Sprite("UI/" + uiSprite);
            if (sprite != null)
            {
                image.sprite = sprite;
                image.type = Image.Type.Sliced;
            }
            return image;
        }

        public static Image Picture(Transform parent, string name, string art, Vector2 min, Vector2 max, bool preserveAspect = true)
        {
            var image = Panel(parent, name, Color.white, min, max);
            image.sprite = Sprite(art);
            image.preserveAspect = preserveAspect;
            if (!image.sprite) image.color = Color.clear;
            return image;
        }

        public static Text Text(Transform parent, string name, string value, int size, Color color,
                                Vector2 min, Vector2 max, TextAnchor align = TextAnchor.MiddleCenter)
        {
            var text = Rect(parent, name, min, max).gameObject.AddComponent<Text>();
            text.font = Font;
            text.text = value;
            text.fontSize = size;
            text.color = color;
            text.alignment = align;
            text.raycastTarget = false;
            return text;
        }

        public static Button Button(Transform parent, string name, string caption, int size, Vector2 min, Vector2 max) =>
            StyledButton(parent, name, caption, size, min, max, "btn-dark", Gold);

        public static Button StyledButton(Transform parent, string name, string caption, int size, Vector2 min, Vector2 max, string uiSprite, Color textColor, TextAnchor align = TextAnchor.MiddleCenter)
        {
            var face = string.IsNullOrEmpty(uiSprite)
                ? Panel(parent, name, Color.clear, min, max)
                : Sliced(parent, name, uiSprite, Color.white, min, max);
            face.raycastTarget = true;
            var button = face.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color32(255, 236, 212, 255);
            colors.selectedColor = new Color32(255, 240, 220, 255);
            colors.pressedColor = new Color32(220, 198, 174, 255);
            colors.disabledColor = new Color(1f, 1f, 1f, .38f);
            button.colors = colors;
            Text(face.transform, "文字", caption, size, textColor, new Vector2(.04f, 0), new Vector2(.96f, 1), align);
            return button;
        }

        public static Button PaperChoice(Transform parent, string name, string caption, int size, Vector2 min, Vector2 max)
        {
            var button = StyledButton(parent, name, caption, size, min, max, "btn-paper-choice", new Color32(33, 31, 27, 255), TextAnchor.MiddleLeft);
            var label = button.GetComponentInChildren<Text>();
            if (label != null)
            {
                label.rectTransform.anchorMin = new Vector2(.05f, 0f);
                label.rectTransform.anchorMax = new Vector2(.88f, 1f);
            }
            var ring = Picture(button.transform, "圆标", "UI/choice-ring", new Vector2(.90f, .27f), new Vector2(.965f, .73f), true);
            ring.raycastTarget = false;
            return button;
        }
    }
}
