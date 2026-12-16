using UnityEngine;
using UnityEngine.UIElements;

namespace Toypocalypse.UI
{
    /// <summary>
    /// A square slot for a weapon, passive, ability or portrait: the icon (or the initials while there is no
    /// icon yet), level pips along the bottom and an optional lock shade. Built once; setters only restyle it.
    /// </summary>
    public sealed class IconTile
    {
        public const int MaxPips = 5;

        private static readonly Color PipEmpty = new Color(1f, 1f, 1f, 0.22f);
        private static readonly Color EmptyBorder = new Color(1f, 1f, 1f, 0.12f);
        private static readonly Color EmptyBackground = new Color(0f, 0f, 0f, 0.35f);
        private static readonly Color LockShade = new Color(0.02f, 0.02f, 0.05f, 0.7f);
        private static readonly Color PipStrip = new Color(0f, 0f, 0f, 0.55f);

        private readonly VisualElement frame;
        private readonly VisualElement image;
        private readonly Label initials;
        private readonly VisualElement pipRow;
        private readonly VisualElement[] pips = new VisualElement[MaxPips];
        private readonly VisualElement lockShade;
        private readonly Label lockLabel;
        private Color accent = UiStyle.Neutral;

        public IconTile(float size, float fontSize)
        {
            frame = new VisualElement();
            frame.style.width = size;
            frame.style.height = size;
            frame.style.marginLeft = 3f;
            frame.style.marginRight = 3f;
            frame.style.overflow = Overflow.Hidden;
            frame.pickingMode = PickingMode.Ignore;
            UiStyle.SetRadius(frame, size * 0.16f);

            image = UiStyle.FullScreen(PickingMode.Ignore);
            image.style.backgroundSize = new StyleBackgroundSize(new BackgroundSize(BackgroundSizeType.Contain));
            frame.Add(image);

            initials = UiStyle.Label(string.Empty, fontSize, UiStyle.Text, FontStyle.Bold);
            initials.style.position = Position.Absolute;
            initials.style.left = 0f;
            initials.style.right = 0f;
            initials.style.top = 0f;
            initials.style.bottom = 0f;
            initials.style.unityTextAlign = TextAnchor.MiddleCenter;
            frame.Add(initials);

            pipRow = new VisualElement();
            pipRow.style.position = Position.Absolute;
            pipRow.style.left = 0f;
            pipRow.style.right = 0f;
            pipRow.style.bottom = 0f;
            pipRow.style.paddingTop = 2f;
            pipRow.style.paddingBottom = 2f;
            pipRow.style.backgroundColor = PipStrip;
            pipRow.style.flexDirection = FlexDirection.Row;
            pipRow.style.justifyContent = Justify.Center;
            pipRow.pickingMode = PickingMode.Ignore;
            frame.Add(pipRow);

            float pipSize = Mathf.Max(4f, size * 0.14f);
            for (int i = 0; i < MaxPips; i++)
            {
                var pip = new VisualElement();
                pip.style.width = pipSize;
                pip.style.height = pipSize;
                pip.style.marginLeft = 1f;
                pip.style.marginRight = 1f;
                pip.pickingMode = PickingMode.Ignore;
                UiStyle.SetRadius(pip, pipSize * 0.5f);
                UiStyle.SetBorder(pip, 1f, UiStyle.TextOutline);
                pips[i] = pip;
                pipRow.Add(pip);
            }

            lockShade = UiStyle.FullScreen(PickingMode.Ignore);
            lockShade.style.backgroundColor = LockShade;
            lockShade.style.alignItems = Align.Center;
            lockShade.style.justifyContent = Justify.Center;
            lockLabel = UiStyle.Label(string.Empty, fontSize * 0.8f, UiStyle.TextDim, FontStyle.Bold);
            lockShade.Add(lockLabel);
            frame.Add(lockShade);

            SetEmpty();
        }

        public VisualElement Element => frame;

        /// <summary>Shows content; the initials stand in until the content has an icon.</summary>
        public void SetContent(Sprite icon, string shortName, Color accentColor, bool emphasized)
        {
            accent = accentColor;
            frame.style.backgroundColor = UiStyle.PanelLight;
            UiStyle.SetBorder(frame, emphasized ? 3f : 2f, emphasized ? UiStyle.Accent : accentColor);

            if (icon != null)
            {
                image.style.backgroundImage = new StyleBackground(icon);
                initials.text = string.Empty;
            }
            else
            {
                image.style.backgroundImage = StyleKeyword.None;
                initials.text = shortName;
            }
        }

        /// <summary>Fills level pips; maxLevel 0 hides them.</summary>
        public void SetLevel(int level, int maxLevel)
        {
            int count = Mathf.Clamp(maxLevel, 0, MaxPips);
            pipRow.style.display = count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            for (int i = 0; i < MaxPips; i++)
            {
                pips[i].style.display = i < count ? DisplayStyle.Flex : DisplayStyle.None;
                pips[i].style.backgroundColor = i < level ? accent : PipEmpty;
            }
        }

        public void SetLocked(bool locked, string text)
        {
            lockShade.style.display = locked ? DisplayStyle.Flex : DisplayStyle.None;
            lockLabel.text = text;
        }

        /// <summary>A free slot: dim frame, nothing inside.</summary>
        public void SetEmpty()
        {
            frame.style.backgroundColor = EmptyBackground;
            UiStyle.SetBorder(frame, 2f, EmptyBorder);
            image.style.backgroundImage = StyleKeyword.None;
            initials.text = string.Empty;
            pipRow.style.display = DisplayStyle.None;
            lockShade.style.display = DisplayStyle.None;
        }

        /// <summary>Makes the tile react to the mouse (for tooltips). Call once; the callbacks live as long as the tile.</summary>
        public void EnablePointer(EventCallback<PointerEnterEvent> enter, EventCallback<PointerLeaveEvent> leave)
        {
            frame.pickingMode = PickingMode.Position;
            frame.RegisterCallback(enter);
            frame.RegisterCallback(leave);
        }

        public void SetVisible(bool visible)
        {
            frame.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        }
    }
}
