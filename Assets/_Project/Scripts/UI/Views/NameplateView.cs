using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Toypocalypse.UI
{
    /// <summary>
    /// Name, level and a small health bar above every player. One plate per player, created when a player
    /// first appears and reused after that; per frame only positions and the health width change.
    /// </summary>
    public sealed class NameplateView
    {
        private const float Width = 120f;
        private const float BarWidth = 80f;
        private const float BarHeight = 8f;

        private readonly VisualElement layer;
        private readonly List<Plate> plates = new List<Plate>(4);

        public NameplateView(VisualElement parent)
        {
            layer = UiStyle.FullScreen(PickingMode.Ignore);
            parent.Add(layer);
        }

        public void Tick(List<HudNameplate> states, Camera camera)
        {
            IPanel panel = layer.panel;
            if (panel == null || camera == null)
            {
                return;
            }

            while (plates.Count < states.Count)
            {
                plates.Add(new Plate(layer));
            }

            for (int i = 0; i < plates.Count; i++)
            {
                Plate plate = plates[i];
                if (i >= states.Count || !states[i].Visible)
                {
                    plate.SetVisible(false);
                    continue;
                }

                HudNameplate state = states[i];
                Vector2 point = RuntimePanelUtils.CameraTransformWorldToPanel(panel, state.WorldPosition, camera);
                plate.SetVisible(true);
                plate.Update(state, point);
            }
        }

        private sealed class Plate
        {
            private readonly VisualElement root;
            private readonly Label name;
            private readonly Label level;
            private readonly VisualElement healthFill;
            private string shownName;
            private int shownLevel = -1;
            private bool visible = true;

            public Plate(VisualElement parent)
            {
                root = new VisualElement();
                root.style.position = Position.Absolute;
                root.style.width = Width;
                root.style.alignItems = Align.Center;
                root.pickingMode = PickingMode.Ignore;
                parent.Add(root);

                name = UiStyle.Label(string.Empty, 13f, UiStyle.Text, FontStyle.Bold);
                root.Add(name);

                var row = new VisualElement();
                row.style.flexDirection = FlexDirection.Row;
                row.style.alignItems = Align.Center;
                row.style.marginTop = 2f;
                row.pickingMode = PickingMode.Ignore;
                root.Add(row);

                VisualElement badge = UiStyle.Box(UiStyle.Xp, 0f, 8f);
                badge.style.minWidth = 16f;
                badge.style.height = 16f;
                badge.style.marginRight = 4f;
                badge.style.alignItems = Align.Center;
                badge.style.justifyContent = Justify.Center;
                badge.pickingMode = PickingMode.Ignore;
                row.Add(badge);
                level = UiStyle.Label(string.Empty, 11f, UiStyle.Text, FontStyle.Bold);
                badge.Add(level);

                VisualElement bar = UiStyle.Bar(row, UiStyle.Health, BarHeight, out healthFill);
                bar.style.width = BarWidth;
                UiStyle.SetBorder(bar, 1f, UiStyle.TextOutline);
            }

            public void SetVisible(bool value)
            {
                if (visible == value)
                {
                    return;
                }

                visible = value;
                root.style.display = value ? DisplayStyle.Flex : DisplayStyle.None;
            }

            public void Update(in HudNameplate state, Vector2 point)
            {
                if (!ReferenceEquals(shownName, state.Name))
                {
                    shownName = state.Name;
                    name.text = state.Name;
                }

                if (state.Level != shownLevel)
                {
                    shownLevel = state.Level;
                    level.text = state.Level.ToString();
                }

                healthFill.style.width = Length.Percent(Mathf.Clamp01(state.HealthFraction) * 100f);

                // Anchored at the bottom center: the plate sits just above the given world point.
                root.style.left = point.x - Width * 0.5f;
                float height = root.layout.height;
                root.style.top = point.y - (float.IsNaN(height) ? 0f : height);
            }
        }
    }
}
