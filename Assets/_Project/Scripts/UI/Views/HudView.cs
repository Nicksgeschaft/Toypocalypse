using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Toypocalypse.UI
{
    /// <summary>
    /// In-run HUD. Top: run time (or the level-up countdown) in the middle, kills and gold on the right.
    /// Bottom middle: the player panel with portrait and level, passives, abilities, weapons and health.
    /// Bottom edge: a thin experience line. Hovering a slot shows a tooltip; holding the scoreboard button
    /// shows the stats overlay. Text and styles change only when the shown value changes.
    /// </summary>
    public sealed class HudView
    {
        private const float WeaponTileSize = 50f;
        private const float PassiveTileSize = 32f;
        private const float PortraitSize = 78f;
        private const float XpLineHeight = 7f;

        // Height steps of the cooldown shade; matches the resolution of the replicated status.
        private const int CooldownSteps = 63;

        private readonly VisualElement root;
        private readonly HudTexts texts;
        private readonly TooltipView tooltip;
        private readonly StatsOverlayView overlay;
        private HudState current;
        private readonly Label timer;
        private readonly Label kills;
        private readonly Label gold;
        private readonly Label toggles;
        private readonly VisualElement xpFill;
        private readonly VisualElement healthFill;
        private readonly Label healthText;
        private readonly IconTile portrait;
        private readonly Label levelBadge;
        private readonly VisualElement passiveRow;
        private readonly VisualElement weaponRow;
        private readonly IconTile[] abilityTiles = new IconTile[HudState.AbilityCount];
        private readonly string[] abilityLockTexts = new string[HudState.AbilityCount];
        private readonly int[] shownCooldownSteps = new int[HudState.AbilityCount];
        private readonly int[] shownCounters = new int[HudState.AbilityCount];
        private readonly Dictionary<int, string> counterTexts = new Dictionary<int, string>(128);
        private readonly List<IconTile> weaponTiles = new List<IconTile>(8);
        private readonly List<IconTile> passiveTiles = new List<IconTile>(8);

        private int shownSeconds = -1;
        private bool showingCountdown;
        private int shownLevel = -1;
        private int shownKills = -1;
        private int shownGold = -1;
        private int shownHealth = -1;
        private int shownMaxHealth = -1;
        private int shownSlotsVersion = -1;
        private int shownToggles = -1;

        public HudView(VisualElement parent, HudTexts texts)
        {
            this.texts = texts;
            root = UiStyle.FullScreen(PickingMode.Ignore);
            parent.Add(root);

            // Top middle: run time, replaced by the countdown while a level-up is open.
            VisualElement topCenter = Anchor(root);
            topCenter.style.top = 8f;
            topCenter.style.alignItems = Align.Center;
            VisualElement timerTab = UiStyle.Box(UiStyle.Panel, 6f, 8f);
            timerTab.style.paddingLeft = 18f;
            timerTab.style.paddingRight = 18f;
            timerTab.pickingMode = PickingMode.Ignore;
            topCenter.Add(timerTab);
            timer = UiStyle.Label("00:00", 28f, UiStyle.Text, FontStyle.Bold);
            timerTab.Add(timer);

            // Top right: kills and gold.
            var counters = new VisualElement();
            counters.style.position = Position.Absolute;
            counters.style.top = 12f;
            counters.style.right = 16f;
            counters.style.alignItems = Align.FlexEnd;
            counters.pickingMode = PickingMode.Ignore;
            root.Add(counters);
            kills = UiStyle.Label("0 kills", 18f, UiStyle.Text, FontStyle.Bold);
            gold = UiStyle.Label("0 gold", 18f, UiStyle.Accent, FontStyle.Bold);
            gold.style.marginTop = 2f;
            counters.Add(kills);
            counters.Add(gold);
            toggles = UiStyle.Label(string.Empty, 13f, UiStyle.TextDim);
            toggles.style.marginTop = 4f;
            counters.Add(toggles);
            Label overlayHint = UiStyle.Label(texts.OverlayHint, 13f, UiStyle.TextDim);
            overlayHint.style.marginTop = 2f;
            counters.Add(overlayHint);

            // Bottom edge: experience line over the full width.
            var xpLine = new VisualElement();
            xpLine.style.position = Position.Absolute;
            xpLine.style.left = 0f;
            xpLine.style.right = 0f;
            xpLine.style.bottom = 0f;
            xpLine.pickingMode = PickingMode.Ignore;
            root.Add(xpLine);
            VisualElement xpBar = UiStyle.Bar(xpLine, UiStyle.Xp, XpLineHeight, out xpFill);
            UiStyle.SetRadius(xpBar, 0f);

            // Bottom middle: the player panel.
            VisualElement bottomCenter = Anchor(root);
            bottomCenter.style.bottom = XpLineHeight + 8f;
            bottomCenter.style.alignItems = Align.Center;

            VisualElement panel = UiStyle.Box(UiStyle.Panel, 8f, 12f);
            panel.style.flexDirection = FlexDirection.Row;
            panel.style.alignItems = Align.FlexEnd;
            panel.pickingMode = PickingMode.Ignore;
            bottomCenter.Add(panel);

            var portraitBox = new VisualElement();
            portraitBox.style.marginRight = 8f;
            portraitBox.pickingMode = PickingMode.Ignore;
            panel.Add(portraitBox);
            portrait = new IconTile(PortraitSize, 30f);
            portraitBox.Add(portrait.Element);

            VisualElement badge = UiStyle.Box(UiStyle.Xp, 0f, 15f);
            badge.style.position = Position.Absolute;
            badge.style.left = -4f;
            badge.style.bottom = -4f;
            badge.style.minWidth = 30f;
            badge.style.height = 30f;
            badge.style.paddingLeft = 4f;
            badge.style.paddingRight = 4f;
            badge.style.alignItems = Align.Center;
            badge.style.justifyContent = Justify.Center;
            badge.pickingMode = PickingMode.Ignore;
            UiStyle.SetBorder(badge, 2f, UiStyle.TextOutline);
            portraitBox.Add(badge);
            levelBadge = UiStyle.Label("1", 16f, UiStyle.Text, FontStyle.Bold);
            badge.Add(levelBadge);

            var column = new VisualElement();
            column.pickingMode = PickingMode.Ignore;
            panel.Add(column);

            passiveRow = Row(column);
            passiveRow.style.marginBottom = 6f;

            VisualElement mainRow = Row(column);
            for (int i = 0; i < abilityTiles.Length; i++)
            {
                int index = i;
                abilityTiles[i] = new IconTile(WeaponTileSize, 18f);
                abilityTiles[i].EnablePointer(_ => ShowAbilityTooltip(index), _ => tooltip.Hide());
                mainRow.Add(abilityTiles[i].Element);
            }

            var divider = new VisualElement();
            divider.style.width = 2f;
            divider.style.height = WeaponTileSize - 10f;
            divider.style.marginLeft = 6f;
            divider.style.marginRight = 6f;
            divider.style.alignSelf = Align.Center;
            divider.style.backgroundColor = UiStyle.TextDim;
            divider.style.opacity = 0.35f;
            mainRow.Add(divider);

            weaponRow = Row(mainRow);

            var healthBox = new VisualElement();
            healthBox.style.marginTop = 8f;
            healthBox.style.marginLeft = 3f;
            healthBox.style.marginRight = 3f;
            healthBox.pickingMode = PickingMode.Ignore;
            column.Add(healthBox);
            VisualElement healthBar = UiStyle.Bar(healthBox, UiStyle.Health, 20f, out healthFill);
            healthText = UiStyle.Label(string.Empty, 14f, UiStyle.Text, FontStyle.Bold);
            healthText.style.position = Position.Absolute;
            healthText.style.left = 0f;
            healthText.style.right = 0f;
            healthText.style.top = 0f;
            healthText.style.bottom = 0f;
            healthText.style.unityTextAlign = TextAnchor.MiddleCenter;
            healthBar.Add(healthText);

            overlay = new StatsOverlayView(root, texts.StatsTitle, texts.EvolutionsTitle);
            tooltip = new TooltipView(root);
        }

        public void SetVisible(bool visible)
        {
            root.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        }

        public void Refresh(HudState state)
        {
            current = state;
            overlay.SetVisible(state.OverlayOpen);
            overlay.Refresh(state);

            xpFill.style.width = Length.Percent(Mathf.Clamp01(state.XpFraction) * 100f);
            float healthFraction = state.MaxHealth > 0f ? state.Health / state.MaxHealth : 0f;
            healthFill.style.width = Length.Percent(Mathf.Clamp01(healthFraction) * 100f);

            RefreshTimer(state);

            if (state.SlotsVersion != shownSlotsVersion)
            {
                shownSlotsVersion = state.SlotsVersion;
                RebuildSlots(state);
                shownLevel = -1;
            }

            if (state.Level != shownLevel)
            {
                shownLevel = state.Level;
                levelBadge.text = state.Level.ToString();
                RefreshAbilityLocks(state);
            }

            RefreshAbilityStatus(state);

            if (state.Kills != shownKills)
            {
                shownKills = state.Kills;
                kills.text = $"{state.Kills} kills";
            }

            if (state.Gold != shownGold)
            {
                shownGold = state.Gold;
                gold.text = $"{state.Gold} gold";
            }

            int health = Mathf.CeilToInt(Mathf.Max(0f, state.Health));
            int maxHealth = Mathf.CeilToInt(state.MaxHealth);
            if (health != shownHealth || maxHealth != shownMaxHealth)
            {
                shownHealth = health;
                shownMaxHealth = maxHealth;
                healthText.text = $"{health} / {maxHealth}";
            }

            int toggleState = (state.AutoAim ? 1 : 0) | (state.AutoWalk ? 2 : 0);
            if (toggleState != shownToggles)
            {
                shownToggles = toggleState;
                toggles.text = $"Auto-aim {(state.AutoAim ? "ON" : "OFF")} [C]  ·  Auto-walk {(state.AutoWalk ? "ON" : "OFF")} [F]";
            }
        }

        private void RefreshTimer(HudState state)
        {
            bool countdown = state.LevelUpRemaining >= 0f;
            int seconds = countdown ? Mathf.CeilToInt(state.LevelUpRemaining) : Mathf.FloorToInt(state.RunTime);
            if (seconds == shownSeconds && countdown == showingCountdown)
            {
                return;
            }

            if (countdown != showingCountdown)
            {
                showingCountdown = countdown;
                timer.style.color = countdown ? UiStyle.Accent : UiStyle.Text;
            }

            shownSeconds = seconds;
            timer.text = $"{seconds / 60:00}:{seconds % 60:00}";
        }

        private void RebuildSlots(HudState state)
        {
            portrait.SetContent(state.Portrait, UiStyle.Initials(state.CharacterName), UiStyle.Xp, false);
            portrait.SetLevel(0, 0);

            for (int i = 0; i < abilityTiles.Length; i++)
            {
                HudAbility ability = state.Abilities[i];
                if (ability.Exists)
                {
                    abilityTiles[i].SetContent(ability.Icon, UiStyle.Initials(ability.Name), UiStyle.Neutral, false);
                    abilityTiles[i].SetLevel(0, 0);
                }
                else
                {
                    abilityTiles[i].SetEmpty();
                }

                abilityLockTexts[i] = ability.UnlockLevel > 1 ? $"Lv {ability.UnlockLevel}" : string.Empty;
                shownCooldownSteps[i] = -1;
                shownCounters[i] = int.MinValue;
            }

            FillRow(weaponRow, weaponTiles, state.Weapons, state.WeaponSlots, WeaponTileSize, 18f, UiStyle.Weapon, true);
            FillRow(passiveRow, passiveTiles, state.Passives, state.PassiveSlots, PassiveTileSize, 13f, UiStyle.Passive, false);
            tooltip.Hide();
        }

        /// <summary>Cooldown shade, counter and highlight; restyles a tile only when its shown value changes.</summary>
        private void RefreshAbilityStatus(HudState state)
        {
            for (int i = 0; i < abilityTiles.Length; i++)
            {
                HudAbility ability = state.Abilities[i];
                if (!ability.Exists)
                {
                    continue;
                }

                int step = Mathf.CeilToInt(Mathf.Clamp01(ability.Cooldown) * CooldownSteps);
                if (step != shownCooldownSteps[i])
                {
                    shownCooldownSteps[i] = step;
                    abilityTiles[i].SetCooldown((float)step / CooldownSteps);
                }

                if (ability.Counter != shownCounters[i])
                {
                    shownCounters[i] = ability.Counter;
                    abilityTiles[i].SetCounter(ability.Counter >= 0 ? CounterText(ability.Counter) : null);
                }

                // The tile only restyles when the highlight actually changes.
                abilityTiles[i].SetHighlight(ability.Charging || ability.Active > 0f);
            }
        }

        /// <summary>Number texts are built once per value, so counting kills does not allocate every frame.</summary>
        private string CounterText(int value)
        {
            if (!counterTexts.TryGetValue(value, out string text))
            {
                text = value.ToString();
                counterTexts.Add(value, text);
            }

            return text;
        }

        private void RefreshAbilityLocks(HudState state)
        {
            for (int i = 0; i < abilityTiles.Length; i++)
            {
                bool locked = state.Abilities[i].UnlockLevel > 1 && state.Level < state.Abilities[i].UnlockLevel;
                abilityTiles[i].SetLocked(locked, abilityLockTexts[i]);
            }
        }

        private void FillRow(VisualElement row, List<IconTile> tiles, List<HudSlot> slots, int slotCount, float size, float fontSize, Color accent, bool weapons)
        {
            int count = Mathf.Max(slotCount, slots.Count);
            while (tiles.Count < count)
            {
                int index = tiles.Count;
                var tile = new IconTile(size, fontSize);
                tile.EnablePointer(_ => ShowSlotTooltip(weapons, index), _ => tooltip.Hide());
                tiles.Add(tile);
                row.Add(tile.Element);
            }

            for (int i = 0; i < tiles.Count; i++)
            {
                IconTile tile = tiles[i];
                tile.SetVisible(i < count);
                if (i < slots.Count)
                {
                    HudSlot slot = slots[i];
                    tile.SetContent(slot.Icon, UiStyle.Initials(slot.Name), accent, slot.IsSignature);
                    tile.SetLevel(slot.Level, slot.MaxLevel);
                }
                else
                {
                    tile.SetEmpty();
                }
            }
        }

        private void ShowSlotTooltip(bool weapons, int index)
        {
            List<HudSlot> slots = current == null ? null : weapons ? current.Weapons : current.Passives;
            List<IconTile> tiles = weapons ? weaponTiles : passiveTiles;
            if (slots == null || index >= slots.Count || index >= tiles.Count)
            {
                tooltip.Hide();
                return;
            }

            HudSlot slot = slots[index];
            tooltip.Show(slot.Name, string.Format(texts.LevelFormat, slot.Level), slot.Description, slot.Detail,
                slot.DetailMet ? UiStyle.Passive : UiStyle.Accent, tiles[index].Element.worldBound);
        }

        private void ShowAbilityTooltip(int index)
        {
            if (current == null)
            {
                return;
            }

            HudAbility ability = current.Abilities[index];
            bool locked = ability.UnlockLevel > 1 && current.Level < ability.UnlockLevel;
            string lockText = locked ? string.Format(texts.UnlocksAtLevelFormat, ability.UnlockLevel) : string.Empty;
            if (ability.Exists)
            {
                tooltip.Show(ability.Name, lockText, ability.Description, string.Empty, UiStyle.Text, abilityTiles[index].Element.worldBound);
            }
            else
            {
                tooltip.Show(texts.NotAvailableText, lockText, string.Empty, string.Empty, UiStyle.Text, abilityTiles[index].Element.worldBound);
            }
        }

        private static VisualElement Anchor(VisualElement parent)
        {
            var anchor = new VisualElement();
            anchor.style.position = Position.Absolute;
            anchor.style.left = 0f;
            anchor.style.right = 0f;
            anchor.pickingMode = PickingMode.Ignore;
            parent.Add(anchor);
            return anchor;
        }

        private static VisualElement Row(VisualElement parent)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.FlexEnd;
            row.pickingMode = PickingMode.Ignore;
            parent.Add(row);
            return row;
        }
    }
}
