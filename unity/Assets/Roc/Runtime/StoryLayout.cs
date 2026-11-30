using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace Roc
{
    [Serializable]
    public sealed class StoryCatalog
    {
        [Serializable] public sealed class Line { public string speaker, text, scene, voice; public float duration, gain; }
        [Serializable] public sealed class Person { public string id, name, role, greeting, portrait; }
        [Serializable] public sealed class Group { public string id; public Line[] lines; }
        [Serializable] public sealed class Branch { public string id, label, note; }
        [Serializable] public sealed class Effect { public string id, path; public float duration; }
        [Serializable] public sealed class Topic { public string id, character, title, variant; public Line[] lines; }

        public string intro;
        public string[] letter, authors;
        public Person[] speakers, people;
        public Group[] reception;
        public Branch[] branches;
        public Effect[] effects;
        public Topic[] topics;

        public static StoryCatalog Load(TextAsset asset)
        {
            if (asset == null) throw new InvalidOperationException("Resources/Roc/Data/story 未导入。");
            return JsonUtility.FromJson<StoryCatalog>(asset.text);
        }

        public Group Reception(string id) => Array.Find(reception, value => value.id == id);
        public Effect Sound(string id) => Array.Find(effects, value => value.id == id);
    }

    internal static class StoryLayout
    {
        internal static readonly Vector2 Zero = Vector2.zero;
        internal static readonly Vector2 One = Vector2.one;
        internal static readonly Color White = new Color32(234, 224, 202, 255);
        internal static readonly Color ThinGold = new Color32(130, 112, 80, 255);
        internal static readonly Color PaperInk = new Color32(50, 43, 32, 255);

        internal static Vector2 Left(float x, float y, float height) => new Vector2(x / 1600f, 1f - (y + height) / 900f);
        internal static Vector2 Right(float x, float y, float width) => new Vector2((x + width) / 1600f, 1f - y / 900f);
        internal static RectTransform Rect(Transform parent, string name, float x, float y, float width, float height) =>
            RocUi.Rect(parent, name, Left(x, y, height), Right(x, y, width));

        internal static Image Panel(Transform parent, string name, Color color, float x, float y, float width, float height)
        {
            var image = RocUi.Panel(parent, name, color, Left(x, y, height), Right(x, y, width));
            image.raycastTarget = false;
            return image;
        }

        internal static Image Picture(Transform parent, string name, string asset, float x, float y, float width, float height, bool keep = true)
        {
            var image = RocUi.Picture(parent, name, asset, Left(x, y, height), Right(x, y, width), keep);
            image.raycastTarget = false;
            return image;
        }

        internal static Text Text(Transform parent, string name, string value, int size, Color color, float x, float y, float width, float height,
            TextAnchor align = TextAnchor.MiddleCenter)
        {
            var text = RocUi.Text(parent, name, value, size, color, Left(x, y, height), Right(x, y, width), align);
            text.raycastTarget = false;
            text.supportRichText = false;
            return text;
        }

        internal static Button Button(Transform parent, string name, string caption, int size, float x, float y, float width, float height) =>
            RocUi.Button(parent, name, caption, size, Left(x, y, height), Right(x, y, width));

        internal static bool Compact => Application.isMobilePlatform || (Screen.width <= 1100 && Screen.height <= 540);

        internal static void Readable(Text label, int atLeast)
        {
            if (label != null && Compact && label.fontSize < atLeast) label.fontSize = atLeast;
        }

        internal static Text Label(Button button) => button.GetComponentInChildren<Text>(true);
        internal static Texture2D Texture(string path)
        {
            var texture = Resources.Load<Texture2D>("Roc/Art/" + path);
            if (texture != null) return texture;
            var sprite = RocUi.Sprite(path);
            return sprite == null ? null : sprite.texture;
        }

        internal static RawImage Raw(Transform parent, string name, Texture texture, float x, float y, float width, float height)
        {
            var raw = Rect(parent, name, x, y, width, height).gameObject.AddComponent<RawImage>();
            raw.texture = texture;
            raw.raycastTarget = false;
            return raw;
        }

        internal static ScrollRect Scroll(Transform parent, string name, float x, float y, float width, float height)
        {
            var holder = Rect(parent, name, x, y, width, height);
            var hit = holder.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            holder.gameObject.AddComponent<RectMask2D>();
            var scroll = holder.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = holder;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 45;
            var area = RocUi.Rect(holder, "滚动内容", Vector2.up, Vector2.one);
            area.pivot = new Vector2(.5f, 1);
            area.anchoredPosition = Vector2.zero;
            area.sizeDelta = Vector2.zero;
            scroll.content = area;
            return scroll;
        }

        internal static Text ScrollText(ScrollRect scroll, string textName, int size, Color color)
        {
            var label = RocUi.Text(scroll.content, textName, "", size, color, Zero, One, TextAnchor.UpperLeft);
            label.supportRichText = false;
            label.raycastTarget = false;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            return label;
        }

        internal static void UpdateScroll(ScrollRect scroll, Text text, string value, bool toBottom = false)
        {
            text.text = value;
            Canvas.ForceUpdateCanvases();
            float height = Mathf.Max(scroll.viewport.rect.height, text.preferredHeight + 12);
            scroll.content.sizeDelta = new Vector2(0, height);
            Canvas.ForceUpdateCanvases();
            scroll.verticalNormalizedPosition = toBottom ? 0 : 1;
        }

        internal static void Alpha(Graphic graphic, float amount)
        {
            var color = graphic.color;
            color.a = amount;
            graphic.color = color;
        }

        internal static IEnumerator Wait(float seconds)
        {
            for (float elapsed = 0; elapsed < seconds; elapsed += Time.unscaledDeltaTime) yield return null;
        }

        internal static bool IsPunctuation(char c) => "，。？！；：……".IndexOf(c) >= 0;

        internal static string TranscriptLabel(string speaker, StoryCatalog story)
        {
            if (speaker == "player") return "我";
            var person = Array.Find(story.people, entry => entry.id == speaker);
            return person?.name ?? "";
        }
    }
}

