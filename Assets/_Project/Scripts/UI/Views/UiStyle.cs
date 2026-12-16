using UnityEngine;
using UnityEngine.UIElements;

namespace Toypocalypse.UI
{
    /// <summary>Shared look of the placeholder UI. All views are built in code with these helpers.</summary>
    public static class UiStyle
    {
        public static readonly Color Panel = new Color(0.08f, 0.07f, 0.12f, 0.85f);
        public static readonly Color PanelLight = new Color(0.18f, 0.16f, 0.26f, 0.95f);
        public static readonly Color Text = new Color(0.97f, 0.95f, 0.9f);
        public static readonly Color TextDim = new Color(0.75f, 0.72f, 0.8f);
        public static readonly Color Accent = new Color(1f, 0.74f, 0.25f);
        public static readonly Color Health = new Color(0.9f, 0.25f, 0.3f);
        public static readonly Color Xp = new Color(0.35f, 0.8f, 1f);
        public static readonly Color Weapon = new Color(1f, 0.55f, 0.3f);
        public static readonly Color Passive = new Color(0.5f, 0.85f, 0.45f);
        public static readonly Color Neutral = new Color(0.7f, 0.7f, 0.8f);
        public static readonly Color TextOutline = new Color(0.05f, 0.04f, 0.08f, 0.9f);
        public const float TextOutlineWidth = 0.15f;

        public static VisualElement Box(Color background, float padding = 8f, float radius = 6f)
        {
            var box = new VisualElement();
            box.style.backgroundColor = background;
            SetPadding(box, padding);
            SetRadius(box, radius);
            return box;
        }

        public static Label Label(string text, float size, Color color, FontStyle style = FontStyle.Normal)
        {
            var label = new Label(text);
            label.style.fontSize = size;
            label.style.color = color;
            label.style.unityFontStyleAndWeight = style;
            label.style.marginLeft = 0f;
            label.style.marginRight = 0f;
            label.style.marginTop = 0f;
            label.style.marginBottom = 0f;
            label.style.paddingLeft = 0f;
            label.style.paddingRight = 0f;
            label.style.paddingTop = 0f;
            label.style.paddingBottom = 0f;
            label.pickingMode = PickingMode.Ignore;

            // Outline and shadow keep text readable over any floor and over the horde.
            label.style.unityTextOutlineWidth = TextOutlineWidth;
            label.style.unityTextOutlineColor = TextOutline;
            label.style.textShadow = new TextShadow { offset = new Vector2(1.5f, 1.5f), blurRadius = 2f, color = TextOutline };
            return label;
        }

        /// <summary>A horizontal bar; returns the fill element whose width percentage shows the value.</summary>
        public static VisualElement Bar(VisualElement parent, Color fill, float height, out VisualElement fillElement)
        {
            var background = new VisualElement();
            background.style.height = height;
            background.style.backgroundColor = new Color(0f, 0f, 0f, 0.55f);
            SetRadius(background, height * 0.5f);
            background.style.overflow = Overflow.Hidden;

            fillElement = new VisualElement();
            fillElement.style.height = Length.Percent(100f);
            fillElement.style.width = Length.Percent(0f);
            fillElement.style.backgroundColor = fill;
            background.Add(fillElement);
            parent.Add(background);
            return background;
        }

        public static void SetPadding(VisualElement element, float value)
        {
            element.style.paddingLeft = value;
            element.style.paddingRight = value;
            element.style.paddingTop = value;
            element.style.paddingBottom = value;
        }

        public static void SetRadius(VisualElement element, float value)
        {
            element.style.borderTopLeftRadius = value;
            element.style.borderTopRightRadius = value;
            element.style.borderBottomLeftRadius = value;
            element.style.borderBottomRightRadius = value;
        }

        public static void SetBorder(VisualElement element, float width, Color color)
        {
            element.style.borderLeftWidth = width;
            element.style.borderRightWidth = width;
            element.style.borderTopWidth = width;
            element.style.borderBottomWidth = width;
            element.style.borderLeftColor = color;
            element.style.borderRightColor = color;
            element.style.borderTopColor = color;
            element.style.borderBottomColor = color;
        }

        /// <summary>
        /// Placeholder text for a missing icon: the first letter of each word ("Nail Volley" → "NV"), or the
        /// first two letters of a single word ("Stuffing" → "St"). Allocates; call it when content changes.
        /// </summary>
        public static string Initials(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return "?";
            }

            string[] words = name.Split(new[] { ' ', '-', '_' }, System.StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 1)
            {
                string word = words[0];
                return word.Length == 1 ? word.ToUpperInvariant() : char.ToUpperInvariant(word[0]) + word.Substring(1, 1).ToLowerInvariant();
            }

            return new string(new[] { char.ToUpperInvariant(words[0][0]), char.ToUpperInvariant(words[1][0]) });
        }

        public static VisualElement FullScreen(PickingMode picking)
        {
            var element = new VisualElement();
            element.style.position = Position.Absolute;
            element.style.left = 0f;
            element.style.right = 0f;
            element.style.top = 0f;
            element.style.bottom = 0f;
            element.pickingMode = picking;
            return element;
        }
    }
}
