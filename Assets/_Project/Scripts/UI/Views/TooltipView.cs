using UnityEngine;
using UnityEngine.UIElements;

namespace Toypocalypse.UI
{
    /// <summary>
    /// A floating info box above a HUD element: title, subtitle, description and an optional detail line
    /// (for weapons: what they evolve with). Built once, shown on hover.
    /// </summary>
    public sealed class TooltipView
    {
        private const float Width = 300f;
        private const float Gap = 10f;
        private const float ScreenMargin = 8f;

        private readonly VisualElement container;
        private readonly VisualElement box;
        private readonly Label title;
        private readonly Label subtitle;
        private readonly Label body;
        private readonly Label detail;

        public TooltipView(VisualElement parent)
        {
            container = parent;
            box = UiStyle.Box(UiStyle.Panel, 12f, 8f);
            box.style.position = Position.Absolute;
            box.style.width = Width;
            box.pickingMode = PickingMode.Ignore;
            UiStyle.SetBorder(box, 2f, UiStyle.PanelLight);
            parent.Add(box);

            title = UiStyle.Label(string.Empty, 19f, UiStyle.Text, FontStyle.Bold);
            subtitle = UiStyle.Label(string.Empty, 14f, UiStyle.Accent, FontStyle.Bold);
            subtitle.style.marginTop = 2f;
            body = Wrapped(14f, UiStyle.TextDim, FontStyle.Normal);
            body.style.marginTop = 8f;
            detail = Wrapped(14f, UiStyle.Text, FontStyle.Bold);
            detail.style.marginTop = 8f;
            box.Add(title);
            box.Add(subtitle);
            box.Add(body);
            box.Add(detail);
            Hide();
        }

        public bool IsVisible { get; private set; }

        /// <summary>Shows the box centered above <paramref name="anchor"/> (panel coordinates).</summary>
        public void Show(string titleText, string subtitleText, string bodyText, string detailText, Color detailColor, Rect anchor)
        {
            title.text = titleText;
            SetText(subtitle, subtitleText);
            SetText(body, bodyText);
            SetText(detail, detailText);
            detail.style.color = detailColor;

            Rect area = container.layout;
            float left = Mathf.Clamp(anchor.center.x - Width * 0.5f, ScreenMargin, Mathf.Max(ScreenMargin, area.width - Width - ScreenMargin));
            box.style.left = left;
            box.style.bottom = Mathf.Max(ScreenMargin, area.height - anchor.yMin + Gap);
            box.style.display = DisplayStyle.Flex;
            IsVisible = true;
        }

        public void Hide()
        {
            box.style.display = DisplayStyle.None;
            IsVisible = false;
        }

        private static void SetText(Label label, string text)
        {
            bool visible = !string.IsNullOrEmpty(text);
            label.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            label.text = visible ? text : string.Empty;
        }

        private static Label Wrapped(float size, Color color, FontStyle style)
        {
            Label label = UiStyle.Label(string.Empty, size, color, style);
            label.style.whiteSpace = WhiteSpace.Normal;
            return label;
        }
    }
}
