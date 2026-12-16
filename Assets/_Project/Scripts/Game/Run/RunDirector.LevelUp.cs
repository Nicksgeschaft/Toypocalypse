using System;
using Toypocalypse.Core;
using Toypocalypse.Player;
using Toypocalypse.UI;
using Toypocalypse.Weapons;
using Unity.Mathematics;
using UnityEngine;

namespace Toypocalypse.Game
{
    /// <summary>Level-up flow and debug cheats of the run.</summary>
    public sealed partial class RunDirector
    {
        private void BeginLevelUp()
        {
            long openStart = System.Diagnostics.Stopwatch.GetTimestamp();
            OpenLevelUp();
            metrics.LevelUpOpenMs = (float)((System.Diagnostics.Stopwatch.GetTimestamp() - openStart) * 1000.0 / System.Diagnostics.Stopwatch.Frequency);
        }

        private void OpenLevelUp()
        {
            clock.SetPaused(true);
            levelUpRemaining = balance.LevelUpChoiceTime;
            for (int i = 0; i < players.Count; i++)
            {
                players[i].HasChosen = false;
                levelUps.Roll(players[i], players[i].Offers);
            }

            SetPhase(RunPhase.LevelUp);

            if (localPlayer == null)
            {
                return;
            }

            cardBuffer.Clear();
            foreach (LevelUpOffer offer in localPlayer.Offers)
            {
                cardBuffer.Add(ToCard(offer));
            }

            PlayerAvatar avatar = localPlayer.Avatar;
            levelUpView.Show(cardBuffer, index => avatar.ChooseLevelUpCardRpc(index));
        }

        private void UpdateLevelUp()
        {
            levelUpRemaining -= Time.unscaledDeltaTime;

            if (AutoChooseLevelUps && localPlayer != null && !localPlayer.HasChosen)
            {
                levelUpView.Choose(0);
            }

            if (levelUpRemaining > 0f || Phase != RunPhase.LevelUp)
            {
                return;
            }

            // Time is up: everyone who has not chosen gets a random card.
            for (int i = 0; i < players.Count; i++)
            {
                PlayerRunState player = players[i];
                if (!player.HasChosen && player.Offers.Count > 0)
                {
                    ApplyChoice(player, choiceRandom.NextInt(player.Offers.Count));
                }
            }

            CompleteLevelUpIfReady();
        }

        private void OnLevelUpChoice(PlayerAvatar avatar, int index)
        {
            if (Phase != RunPhase.LevelUp)
            {
                return;
            }

            for (int i = 0; i < players.Count; i++)
            {
                PlayerRunState player = players[i];
                if (player.Avatar == avatar && !player.HasChosen && index >= 0 && index < player.Offers.Count)
                {
                    ApplyChoice(player, index);
                    CompleteLevelUpIfReady();
                    return;
                }
            }
        }

        private void ApplyChoice(PlayerRunState player, int index)
        {
            LevelUpOffer offer = player.Offers[index];
            player.HasChosen = true;

            switch (offer.Kind)
            {
                case OfferKind.Weapon:
                    player.Loadout.AddOrUpgrade((WeaponDefinition)offer.Content);
                    break;

                case OfferKind.Passive:
                    ApplyPassive(player, (PassiveDefinition)offer.Content);
                    break;

                case OfferKind.Heal:
                    if (!player.IsDead)
                    {
                        float max = player.Stats.Final.MaxHealth;
                        player.Health = math.min(max, player.Health + max * balance.LevelUpHealFraction);
                    }

                    break;

                case OfferKind.Gold:
                    gold += balance.LevelUpFallbackGold;
                    break;
            }

            hudState.SlotsVersion++;
            SyncAvatar(player);
        }

        private static void ApplyPassive(PlayerRunState player, PassiveDefinition passive)
        {
            PassiveInstance instance = player.Loadout.AddOrUpgrade(passive);
            if (instance == null)
            {
                return;
            }

            float oldMax = player.Stats.Final.MaxHealth;
            uint key = passive.Id.Value;
            player.Stats.RemoveAll(key);
            player.Stats.Add(key, passive.ModifierAtLevel(instance.Level));

            // Extra max health from a passive also fills up current health.
            float newMax = player.Stats.Final.MaxHealth;
            if (newMax > oldMax && !player.IsDead)
            {
                player.Health += newMax - oldMax;
            }
        }

        private void CompleteLevelUpIfReady()
        {
            for (int i = 0; i < players.Count; i++)
            {
                if (!players[i].HasChosen)
                {
                    return;
                }
            }

            pendingLevelUps = Math.Max(0, pendingLevelUps - 1);
            if (pendingLevelUps > 0)
            {
                BeginLevelUp();
                return;
            }

            levelUpView.Hide();
            clock.SetPaused(false);
            BeginResume();
            SetPhase(RunPhase.Running);
        }

        private CardInfo ToCard(in LevelUpOffer offer)
        {
            switch (offer.Kind)
            {
                case OfferKind.Weapon:
                case OfferKind.Passive:
                    return new CardInfo
                    {
                        Title = offer.Content.DisplayName,
                        Subtitle = offer.NewLevel <= 1 ? presentation.NewCardLabel : string.Format(presentation.LevelCardLabel, offer.NewLevel),
                        Description = offer.Content.Description,
                        Icon = offer.Content.Icon,
                        Warning = offer.Kind == OfferKind.Passive && localPlayer != null
                            ? GetEvolutionBlockWarning(localPlayer, offer.Content as PassiveDefinition)
                            : null,
                        Kind = offer.Kind == OfferKind.Weapon ? CardKind.Weapon : CardKind.Passive,
                    };

                case OfferKind.Heal:
                    return new CardInfo { Title = presentation.HealCardTitle, Subtitle = string.Empty, Description = presentation.HealCardDescription, Kind = CardKind.Other };

                default:
                    return new CardInfo { Title = presentation.GoldCardTitle, Subtitle = string.Empty, Description = presentation.GoldCardDescription, Kind = CardKind.Other };
            }
        }

        // ---------------------------------------------------------------- Cheats (used by DevTools only)

        public bool SpawnerEnabled
        {
            get => spawner != null && spawner.Enabled;
            set
            {
                if (spawner != null && (Phase == RunPhase.Running || Phase == RunPhase.LevelUp))
                {
                    spawner.Enabled = value;
                }
            }
        }

        public bool CheatInvulnerable
        {
            get => localPlayer != null && localPlayer.Invulnerable;
            set
            {
                if (localPlayer != null)
                {
                    localPlayer.Invulnerable = value;
                }
            }
        }

        public void CheatAddLevels(int count)
        {
            for (int i = 0; i < count && teamLevel < balance.MaxLevel; i++)
            {
                LevelUpOnce();
            }

            xp = 0f;
            if (Phase == RunPhase.Running && pendingLevelUps > 0)
            {
                BeginLevelUp();
            }
        }

        /// <summary>Gives the local player a weapon or passive (or its next level) without a level-up.</summary>
        public void CheatGrant(ContentDefinition content)
        {
            if (localPlayer == null)
            {
                return;
            }

            if (content is WeaponDefinition weapon)
            {
                localPlayer.Loadout.AddOrUpgrade(weapon);
            }
            else if (content is PassiveDefinition passive)
            {
                ApplyPassive(localPlayer, passive);
            }

            hudState.SlotsVersion++;
            SyncAvatar(localPlayer);
        }

        public int CheatSpawnEnemies(int count)
        {
            int typeCount = horde.TypeDefinitions.Count;
            if (localPlayer == null || typeCount == 0)
            {
                return 0;
            }

            int spawned = 0;
            for (int t = 0; t < typeCount; t++)
            {
                int share = count / typeCount + (t < count % typeCount ? 1 : 0);
                spawned += spawner.SpawnAround(t, share, 0, localPlayer.Avatar.PositionXZ, level.SpawnRingMin * 0.5f, level.SpawnRingMax);
            }

            return spawned;
        }

        public void CheatSkipTime(float seconds)
        {
            clock.SkipTime(seconds);
        }

        public void CheatKillAllEnemies()
        {
            horde.DespawnAll();
        }

        /// <summary>Makes the local player's ability 1 and ultimate ready at once.</summary>
        public void CheatResetCooldowns()
        {
            if (localPlayer != null)
            {
                abilities.ResetCooldowns(localPlayer.Abilities);
                SyncAvatar(localPlayer);
            }
        }

        /// <summary>
        /// Evolves every weapon of the local player that meets the GDD conditions (last level and evolution passive
        /// owned), without the bonus card that offers it in a real run (bonus cards drop from elites, M3).
        /// Returns how many weapons evolved.
        /// </summary>
        public int CheatEvolveWeapons()
        {
            if (localPlayer == null)
            {
                return 0;
            }

            Loadout loadout = localPlayer.Loadout;
            int evolved = 0;
            for (int slot = 0; slot < loadout.Weapons.Count; slot++)
            {
                WeaponInstance weapon = loadout.Weapons[slot];
                if (!loadout.CanEvolve(weapon))
                {
                    continue;
                }

                // Running effects of the old form (orbiting blades) end; the evolved form starts its own.
                weapons.Registry.Get(weapon.Definition.Behavior)?.Remove(weapon, world);
                if (loadout.Evolve(slot) != null)
                {
                    evolved++;
                }
            }

            if (evolved > 0)
            {
                hudState.SlotsVersion++;
            }

            return evolved;
        }

        public void CheatHealFull()
        {
            if (localPlayer != null && !localPlayer.IsDead)
            {
                localPlayer.Health = localPlayer.Stats.Final.MaxHealth;
                SyncAvatar(localPlayer);
            }
        }
    }
}
