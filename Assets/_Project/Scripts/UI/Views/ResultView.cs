using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Toypocalypse.UI
{
    /// <summary>End of run: victory or defeat, a short summary, and a button to play again.</summary>
    public sealed class ResultView
    {
        private readonly VisualElement root;
        private readonly Label title;
        private readonly Label summary;
        private readonly Button again;
        private Action onAgain;

        public ResultView(VisualElement parent)
        {
            root = UiStyle.FullScreen(PickingMode.Position);
            root.style.backgroundColor = new Color(0.03f, 0.02f, 0.06f, 0.75f);
            root.style.alignItems = Align.Center;
            root.style.justifyContent = Justify.Center;
            parent.Add(root);

            title = UiStyle.Label(string.Empty, 64f, UiStyle.Accent, FontStyle.Bold);
            summary = UiStyle.Label(string.Empty, 22f, UiStyle.Text);
            summary.style.marginTop = 12f;
            summary.style.unityTextAlign = TextAnchor.MiddleCenter;
            root.Add(title);
            root.Add(summary);

            again = new Button(() => onAgain?.Invoke()) { text = "Play again  [Enter]" };
            again.style.marginTop = 30f;
            again.style.fontSize = 22f;
            again.style.color = UiStyle.Text;
            again.style.backgroundColor = UiStyle.PanelLight;
            UiStyle.SetPadding(again, 14f);
            UiStyle.SetRadius(again, 8f);
            UiStyle.SetBorder(again, 2f, UiStyle.Accent);
            root.Add(again);

            Hide();
        }

        public bool IsVisible { get; private set; }

        public void Show(bool victory, string text, Action playAgain)
        {
            onAgain = playAgain;
            title.text = victory ? "YOU SURVIVED!" : "DEFEATED";
            title.style.color = victory ? UiStyle.Accent : UiStyle.Health;
            summary.text = text;
            root.style.display = DisplayStyle.Flex;
            IsVisible = true;
            again.Focus();
        }

        public void PlayAgain()
        {
            if (IsVisible)
            {
                onAgain?.Invoke();
            }
        }

        public void Hide()
        {
            root.style.display = DisplayStyle.None;
            IsVisible = false;
        }
    }
}
