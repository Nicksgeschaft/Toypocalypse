using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Toypocalypse.UI
{
    public enum CardKind : byte
    {
        Weapon = 0,
        Passive = 1,
        Other = 2,
    }

    /// <summary>One level-up card as the player sees it.</summary>
    public struct CardInfo
    {
        public string Title;
        public string Subtitle;
        public string Description;
        public Sprite Icon;
        public CardKind Kind;

        /// <summary>Shown highlighted at the bottom, e.g. that this pick blocks an evolution. Empty for none.</summary>
        public string Warning;
    }

    /// <summary>
    /// Level-up screen: up to three cards with number keys as hints. Clicking a card or pressing its number
    /// reports the index; the run sends it to the host. The countdown is shown by the HUD in the timer slot.
    /// </summary>
    public sealed class LevelUpView
    {
        private readonly VisualElement root;
        private readonly VisualElement cardRow;
        private readonly Label header;
        private readonly List<Button> cards = new List<Button>(4);
        private Action<int> onChosen;
        private bool waiting;

        public LevelUpView(VisualElement parent)
        {
            root = UiStyle.FullScreen(PickingMode.Position);
            root.style.backgroundColor = new Color(0.03f, 0.02f, 0.06f, 0.6f);
            root.style.alignItems = Align.Center;
            root.style.justifyContent = Justify.Center;
            parent.Add(root);

            header = UiStyle.Label("LEVEL UP!", 46f, UiStyle.Accent, FontStyle.Bold);
            header.style.marginBottom = 8f;
            root.Add(header);

            Label hint = UiStyle.Label("Pick one  [1] [2] [3]", 18f, UiStyle.TextDim);
            hint.style.marginBottom = 18f;
            root.Add(hint);

            cardRow = new VisualElement();
            cardRow.style.flexDirection = FlexDirection.Row;
            cardRow.style.justifyContent = Justify.Center;
            root.Add(cardRow);

            Hide();
        }

        public bool IsVisible { get; private set; }

        public void Show(IReadOnlyList<CardInfo> offers, Action<int> chosen)
        {
            onChosen = chosen;
            waiting = false;
            header.text = "LEVEL UP!";
            cardRow.Clear();
            cards.Clear();

            for (int i = 0; i < offers.Count; i++)
            {
                cardRow.Add(CreateCard(offers[i], i));
            }

            root.style.display = DisplayStyle.Flex;
            IsVisible = true;
            if (cards.Count > 0)
            {
                cards[0].Focus();
            }
        }

        /// <summary>After the local choice, while teammates are still choosing.</summary>
        public void ShowWaiting()
        {
            waiting = true;
            header.text = "Waiting for teammates...";
            cardRow.Clear();
            cards.Clear();
        }

        /// <summary>Picks a card by index (keyboard or gamepad shortcut). Ignored when hidden or already chosen.</summary>
        public void Choose(int index)
        {
            if (!IsVisible || waiting || index < 0 || index >= cards.Count)
            {
                return;
            }

            Action<int> callback = onChosen;
            ShowWaiting();
            callback?.Invoke(index);
        }

        public void Hide()
        {
            root.style.display = DisplayStyle.None;
            IsVisible = false;
            onChosen = null;
        }

        private Button CreateCard(CardInfo info, int index)
        {
            Color accent = info.Kind == CardKind.Weapon ? UiStyle.Weapon : info.Kind == CardKind.Passive ? UiStyle.Passive : UiStyle.Neutral;

            var card = new Button(() => Choose(index));
            card.style.width = 250f;
            card.style.minHeight = 300f;
            card.style.marginLeft = 12f;
            card.style.marginRight = 12f;
            card.style.backgroundColor = UiStyle.PanelLight;
            card.style.flexDirection = FlexDirection.Column;
            card.style.alignItems = Align.Stretch;
            card.style.justifyContent = Justify.FlexStart;
            UiStyle.SetPadding(card, 16f);
            UiStyle.SetRadius(card, 10f);
            UiStyle.SetBorder(card, 3f, accent);

            var top = new VisualElement();
            top.style.flexDirection = FlexDirection.Row;
            top.style.justifyContent = Justify.SpaceBetween;
            top.style.alignItems = Align.FlexStart;
            top.pickingMode = PickingMode.Ignore;
            var icon = new IconTile(64f, 24f);
            icon.SetContent(info.Icon, UiStyle.Initials(info.Title), accent, false);
            icon.Element.style.marginLeft = 0f;
            top.Add(icon.Element);
            Label key = UiStyle.Label($"[{index + 1}]", 16f, UiStyle.TextDim);
            top.Add(key);
            Label title = UiStyle.Label(info.Title, 26f, UiStyle.Text, FontStyle.Bold);
            title.style.whiteSpace = WhiteSpace.Normal;
            title.style.marginTop = 8f;
            Label subtitle = UiStyle.Label(info.Subtitle, 18f, accent, FontStyle.Bold);
            subtitle.style.marginTop = 4f;
            Label description = UiStyle.Label(info.Description, 16f, UiStyle.TextDim);
            description.style.whiteSpace = WhiteSpace.Normal;
            description.style.marginTop = 14f;

            card.Add(top);
            card.Add(title);
            card.Add(subtitle);
            card.Add(description);

            if (!string.IsNullOrEmpty(info.Warning))
            {
                var spacer = new VisualElement();
                spacer.style.flexGrow = 1f;
                spacer.pickingMode = PickingMode.Ignore;
                card.Add(spacer);

                VisualElement warningBox = UiStyle.Box(new Color(UiStyle.Health.r, UiStyle.Health.g, UiStyle.Health.b, 0.18f), 8f, 6f);
                warningBox.style.marginTop = 12f;
                UiStyle.SetBorder(warningBox, 1f, UiStyle.Health);
                warningBox.pickingMode = PickingMode.Ignore;
                Label warning = UiStyle.Label(info.Warning, 14f, UiStyle.Text, FontStyle.Bold);
                warning.style.whiteSpace = WhiteSpace.Normal;
                warningBox.Add(warning);
                card.Add(warningBox);
            }
            cards.Add(card);
            return card;
        }
    }
}
