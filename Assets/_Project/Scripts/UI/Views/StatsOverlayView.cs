using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Toypocalypse.UI
{
    /// <summary>
    /// Overlay while the scoreboard button is held: the player's final stats and the evolution legend
    /// (weapon + passive = evolution, owned parts highlighted). Rows are reused; text changes only when the
    /// stats or the loadout change while the overlay is open.
    /// </summary>
    public sealed class StatsOverlayView
    {
        private const float StatsWidth = 250f;
        private const float EvolutionsWidth = 440f;
        private const float RowTileSize = 30f;

        private static readonly Color Missing = new Color(0.75f, 0.72f, 0.8f, 0.55f);

        private readonly VisualElement root;
        private readonly VisualElement statRows;
        private readonly VisualElement evolutionRows;
        private readonly Label emptyEvolutions;
        private readonly List<StatRowView> statViews = new List<StatRowView>(16);
        private readonly List<EvolutionRowView> evolutionViews = new List<EvolutionRowView>(16);
        private int shownStatsVersion = -1;
        private int shownSlotsVersion = -1;

        public StatsOverlayView(VisualElement parent, string statsTitle, string evolutionsTitle)
        {
            root = new VisualElement();
            root.style.position = Position.Absolute;
            root.style.left = 16f;
            root.style.top = 70f;
            root.style.flexDirection = FlexDirection.Row;
            root.style.alignItems = Align.FlexStart;
            root.pickingMode = PickingMode.Ignore;
            parent.Add(root);

            VisualElement statsBox = Section(statsTitle, StatsWidth, out statRows);
            root.Add(statsBox);

            VisualElement evolutionsBox = Section(evolutionsTitle, EvolutionsWidth, out evolutionRows);
            evolutionsBox.style.marginLeft = 10f;
            root.Add(evolutionsBox);
            emptyEvolutions = UiStyle.Label("-", 14f, UiStyle.TextDim);
            evolutionRows.Add(emptyEvolutions);

            root.style.display = DisplayStyle.None;
        }

        public bool IsVisible { get; private set; }

        public void SetVisible(bool visible)
        {
            if (visible == IsVisible)
            {
                return;
            }

            IsVisible = visible;
            root.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        }

        public void Refresh(HudState state)
        {
            if (!IsVisible)
            {
                return;
            }

            if (state.StatsVersion != shownStatsVersion)
            {
                shownStatsVersion = state.StatsVersion;
                FillStats(state.Stats);
            }

            if (state.SlotsVersion != shownSlotsVersion)
            {
                shownSlotsVersion = state.SlotsVersion;
                FillEvolutions(state.Evolutions);
            }
        }

        private void FillStats(List<HudStatRow> rows)
        {
            while (statViews.Count < rows.Count)
            {
                statViews.Add(new StatRowView(statRows));
            }

            for (int i = 0; i < statViews.Count; i++)
            {
                statViews[i].Set(i < rows.Count ? rows[i] : default, i < rows.Count);
            }
        }

        private void FillEvolutions(List<HudEvolutionRow> rows)
        {
            while (evolutionViews.Count < rows.Count)
            {
                evolutionViews.Add(new EvolutionRowView(evolutionRows));
            }

            emptyEvolutions.style.display = rows.Count == 0 ? DisplayStyle.Flex : DisplayStyle.None;
            for (int i = 0; i < evolutionViews.Count; i++)
            {
                evolutionViews[i].Set(i < rows.Count ? rows[i] : default, i < rows.Count);
            }
        }

        private static VisualElement Section(string title, float width, out VisualElement rows)
        {
            VisualElement box = UiStyle.Box(UiStyle.Panel, 12f, 10f);
            box.style.width = width;
            box.pickingMode = PickingMode.Ignore;

            Label heading = UiStyle.Label(title, 18f, UiStyle.Accent, FontStyle.Bold);
            heading.style.marginBottom = 8f;
            box.Add(heading);

            rows = new VisualElement();
            rows.pickingMode = PickingMode.Ignore;
            box.Add(rows);
            return box;
        }

        private sealed class StatRowView
        {
            private readonly VisualElement row;
            private readonly Label label;
            private readonly Label value;

            public StatRowView(VisualElement parent)
            {
                row = new VisualElement();
                row.style.flexDirection = FlexDirection.Row;
                row.style.justifyContent = Justify.SpaceBetween;
                row.style.marginBottom = 3f;
                row.pickingMode = PickingMode.Ignore;
                label = UiStyle.Label(string.Empty, 14f, UiStyle.TextDim);
                value = UiStyle.Label(string.Empty, 14f, UiStyle.Text, FontStyle.Bold);
                row.Add(label);
                row.Add(value);
                parent.Add(row);
            }

            public void Set(HudStatRow data, bool visible)
            {
                row.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
                label.text = data.Label;
                value.text = data.Value;
            }
        }

        private sealed class EvolutionRowView
        {
            private readonly VisualElement row;
            private readonly IconTile weaponTile;
            private readonly Label weapon;
            private readonly IconTile passiveTile;
            private readonly Label passive;
            private readonly Label evolution;

            public EvolutionRowView(VisualElement parent)
            {
                row = new VisualElement();
                row.style.flexDirection = FlexDirection.Row;
                row.style.alignItems = Align.Center;
                row.style.marginBottom = 5f;
                row.pickingMode = PickingMode.Ignore;
                parent.Add(row);

                weaponTile = new IconTile(RowTileSize, 12f);
                row.Add(weaponTile.Element);
                weapon = UiStyle.Label(string.Empty, 14f, UiStyle.Text, FontStyle.Bold);
                weapon.style.width = 110f;
                row.Add(weapon);
                row.Add(UiStyle.Label("+", 16f, UiStyle.TextDim, FontStyle.Bold));
                passiveTile = new IconTile(RowTileSize, 12f);
                passiveTile.Element.style.marginLeft = 8f;
                row.Add(passiveTile.Element);
                passive = UiStyle.Label(string.Empty, 14f, UiStyle.Text, FontStyle.Bold);
                passive.style.width = 100f;
                row.Add(passive);
                evolution = UiStyle.Label(string.Empty, 14f, UiStyle.Accent, FontStyle.Bold);
                evolution.style.flexShrink = 1f;
                row.Add(evolution);
            }

            public void Set(HudEvolutionRow data, bool visible)
            {
                row.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
                if (!visible)
                {
                    return;
                }

                weaponTile.SetContent(data.WeaponIcon, UiStyle.Initials(data.Weapon), UiStyle.Weapon, false);
                weaponTile.SetLocked(!data.OwnsWeapon, string.Empty);
                weapon.text = data.Weapon;
                weapon.style.color = data.OwnsWeapon ? UiStyle.Text : Missing;

                passiveTile.SetContent(data.PassiveIcon, UiStyle.Initials(data.Passive), UiStyle.Passive, false);
                passiveTile.SetLocked(!data.OwnsPassive, string.Empty);
                passive.text = data.Passive;
                passive.style.color = data.OwnsPassive ? UiStyle.Passive : Missing;

                evolution.text = string.IsNullOrEmpty(data.Evolution) ? string.Empty : "= " + data.Evolution;
                evolution.style.color = data.Ready ? UiStyle.Accent : Missing;
            }
        }
    }
}
