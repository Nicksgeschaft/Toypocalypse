using System;
using System.Collections.Generic;
using Toypocalypse.Core;
using Toypocalypse.Enemies;
using Toypocalypse.Player;
using Toypocalypse.UI;
using Toypocalypse.Weapons;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace Toypocalypse.Game
{
    /// <summary>
    /// Turns combat events into what players see: impact sparks and damage numbers, death pops and puffs, muzzle
    /// flashes, ability charge-ups, explosions, smoke trails behind rockets, the afterflight of tracer bundles, the
    /// red flash on hurt players, the camera shake and the red screen edge for the local player. Reads only the event
    /// stream, the drawn projectiles and replicated avatar state, so the same code runs on host and clients. Owns the
    /// effect system. No allocations per frame.
    /// </summary>
    public sealed class CombatFeedback : IDisposable
    {
        private readonly RunPresentationConfig presentation;
        private readonly EffectSystem effects;
        private readonly HordeRenderer hordeRenderer;
        private readonly WeaponRenderer weaponRenderer;
        private readonly ProjectileSystem projectiles;
        private readonly WeaponVisuals visuals;
        private readonly DamageNumberView damageNumbers;
        private readonly DangerEdgeView dangerEdge;
        private readonly int[] deathEffects;
        private readonly Color[] deathTints;
        private readonly List<int> impactEffects = new List<int>(16);
        private readonly List<int> muzzleEffects = new List<int>(16);
        private readonly List<int> castEffects = new List<int>(16);
        private readonly List<int> trailEffects = new List<int>(16);
        private readonly List<int> blastEffects = new List<int>(16);
        private readonly List<float> trailTimers = new List<float>(16);
        private readonly List<bool> trailDue = new List<bool>(16);
        private readonly List<PlayerHurtFeedback> hurtFeedback = new List<PlayerHurtFeedback>(4);

        // Toy models by player index (null = placeholder body without animations).
        private readonly List<ToyAnimationDriver> bodies = new List<ToyAnimationDriver>(4);

        private int localPlayer = -1;
        private PlayerHurtFeedback localHurt;
        private CameraRig cameraRig;
        private float hurtPending;
        private float hurtCooldown;

        public CombatFeedback(
            RunPresentationConfig presentation, EffectSystem effects, HordeRenderer hordeRenderer, WeaponRenderer weaponRenderer,
            ProjectileSystem projectiles, IReadOnlyList<EnemyDefinition> enemyTypes, WeaponVisuals visuals,
            DamageNumberView damageNumbers, DangerEdgeView dangerEdge)
        {
            this.presentation = presentation;
            this.effects = effects;
            this.hordeRenderer = hordeRenderer;
            this.weaponRenderer = weaponRenderer;
            this.projectiles = projectiles;
            this.visuals = visuals;
            this.damageNumbers = damageNumbers;
            this.dangerEdge = dangerEdge;

            weaponRenderer.TeammateAlpha = presentation.TeammateEffectAlpha;

            deathEffects = new int[enemyTypes.Count];
            deathTints = new Color[enemyTypes.Count];
            for (int t = 0; t < enemyTypes.Count; t++)
            {
                deathEffects[t] = effects.Register(enemyTypes[t].DeathEffect);
                deathTints[t] = enemyTypes[t].EffectColor;
            }
        }

        public EffectSystem Effects => effects;

        /// <summary>The local player's hit flash (for tests), or null.</summary>
        public PlayerHurtFeedback LocalHurt => localHurt;

        public DangerEdgeView DangerEdge => dangerEdge;

        /// <summary>
        /// Every avatar gets a hit flash and, with a toy model, body gestures for its shots; only the local one also
        /// gets numbers, shake and the red edge. Mount the toy model before this call, so the flash covers it.
        /// </summary>
        public void AddPlayer(int playerIndex, PlayerAvatar avatar, bool isLocal, CameraRig rig, ToyAnimationDriver body)
        {
            while (bodies.Count <= playerIndex)
            {
                bodies.Add(null);
            }

            bodies[playerIndex] = body;

            var feedback = new PlayerHurtFeedback(avatar, new HurtFlashSettings
            {
                Color = presentation.HurtFlashColor,
                Strength = presentation.HurtFlashStrength,
                Duration = presentation.HurtFlashDuration,
            });
            hurtFeedback.Add(feedback);

            if (isLocal)
            {
                localPlayer = playerIndex;
                localHurt = feedback;
                cameraRig = rig;
                weaponRenderer.LocalPlayer = playerIndex;
                if (rig != null)
                {
                    rig.ConfigureShake(presentation.ShakeMaxOffset, presentation.ShakeDecay, presentation.ShakeFrequency);
                }
            }
        }

        /// <summary>
        /// Shows everything in the stream and advances the effects. worldDelta is the game-time step of this frame
        /// (0 while paused), uiDelta the real time step, renderLag how far interpolated drawing trails the simulation,
        /// alpha the interpolation factor between the last two ticks.
        /// </summary>
        public void Present(CombatEventStream events, float worldDelta, float uiDelta, float renderLag, float alpha, float time)
        {
            EnsureLookEffects();
            ShowImpacts(events.Impacts);
            ShowKills(events.Kills);
            ShowShots(events.Shots);
            ShowCasts(events.Casts);
            ShowBlasts(events.Blasts);
            SpawnTrails(worldDelta, alpha);

            NativeList<ProjectileEndEvent> ends = events.ProjectileEnds;
            for (int e = 0; e < ends.Length; e++)
            {
                weaponRenderer.AddEnded(ends[e], renderLag);
            }

            UpdatePlayers(uiDelta, time);
            effects.Simulate(worldDelta);
            effects.Render();
        }

        public void Dispose()
        {
            for (int i = 0; i < hurtFeedback.Count; i++)
            {
                hurtFeedback[i].Clear();
            }

            hurtFeedback.Clear();
            bodies.Clear();
            effects.Dispose();
            dangerEdge.Dispose();
        }

        private void ShowImpacts(NativeList<ImpactEvent> impacts)
        {
            int numbers = 0;
            int sparks = 0;
            for (int h = 0; h < impacts.Length; h++)
            {
                ImpactEvent impact = impacts[h];
                bool crit = (impact.Flags & CombatFlags.Crit) != 0;
                if (crit || numbers < presentation.DamageNumbersPerTick)
                {
                    numbers++;
                    damageNumbers.Spawn(
                        new Vector3(impact.Position.x, presentation.DamageNumberHeight, impact.Position.y),
                        impact.Amount,
                        crit ? DamageNumberKind.Crit : DamageNumberKind.Normal);
                }

                if (sparks >= presentation.ImpactEffectsPerFrame)
                {
                    continue;
                }

                int effect = ImpactEffectOf(impact.Source);
                if (effect >= 0)
                {
                    sparks++;
                    // Sparks spray back towards the shooter, away from the enemy.
                    effects.Spawn(effect, new float3(impact.Position.x, 0f, impact.Position.y), -impact.Direction, Color.white, OwnerAlpha(impact.Owner));
                }
            }
        }

        private void ShowKills(NativeList<KillEvent> kills)
        {
            for (int k = 0; k < kills.Length; k++)
            {
                KillEvent kill = kills[k];
                hordeRenderer.AddDeath(kill.Position, kill.Direction, kill.EnemyType, kill.Tier);
                if (kill.EnemyType >= deathEffects.Length)
                {
                    continue;
                }

                float countScale = 1f + kill.Tier * presentation.DeathEffectTierBonus;
                effects.Spawn(deathEffects[kill.EnemyType], new float3(kill.Position.x, 0f, kill.Position.y), kill.Direction,
                    deathTints[kill.EnemyType], 1f, countScale);
            }
        }

        private void ShowShots(NativeList<ShotEvent> shots)
        {
            for (int s = 0; s < shots.Length; s++)
            {
                ShotEvent shot = shots[s];
                if (shot.Source < visuals.Looks.Count && shot.Owner < bodies.Count && bodies[shot.Owner] != null)
                {
                    bodies[shot.Owner].Play(visuals.Looks[shot.Source].Gesture);
                }

                int effect = MuzzleEffectOf(shot.Source);
                if (effect < 0)
                {
                    continue;
                }

                float offset = visuals.Looks[shot.Source].MuzzleOffset;
                float2 position = shot.Position + shot.Direction * offset;
                effects.Spawn(effect, new float3(position.x, 0f, position.y), shot.Direction, Color.white, OwnerAlpha(shot.Owner));
            }
        }

        private void ShowCasts(NativeList<ShotEvent> casts)
        {
            for (int c = 0; c < casts.Length; c++)
            {
                ShotEvent cast = casts[c];
                int effect = EffectOf(castEffects, cast.Source);
                if (effect >= 0)
                {
                    effects.Spawn(effect, new float3(cast.Position.x, 0f, cast.Position.y), cast.Direction, Color.white, OwnerAlpha(cast.Owner));
                }
            }
        }

        private void ShowBlasts(NativeList<BlastEvent> blasts)
        {
            for (int b = 0; b < blasts.Length; b++)
            {
                BlastEvent blast = blasts[b];
                int effect = EffectOf(blastEffects, blast.Source);
                if (effect >= 0)
                {
                    // Blast effects are authored for a 1 m radius and scaled to the real one.
                    effects.Spawn(effect, new float3(blast.Position.x, 0f, blast.Position.y), float2.zero, Color.white,
                        OwnerAlpha(blast.Owner), 1f, blast.Radius);
                }

                if (cameraRig != null && blast.Owner == localPlayer && blast.Source < visuals.Looks.Count)
                {
                    float shake = visuals.Looks[blast.Source].BlastShake;
                    if (shake > 0f)
                    {
                        cameraRig.AddTrauma(shake);
                    }
                }
            }
        }

        /// <summary>Smoke or sparks behind flying projectiles whose look has a trail effect, at the drawn position.</summary>
        private void SpawnTrails(float worldDelta, float alpha)
        {
            bool any = false;
            for (int v = 0; v < trailEffects.Count; v++)
            {
                trailDue[v] = false;
                if (trailEffects[v] < 0)
                {
                    continue;
                }

                float interval = Mathf.Max(0.01f, visuals.Looks[v].TrailInterval);
                float timer = trailTimers[v] + worldDelta;
                if (timer >= interval)
                {
                    // At most one puff per projectile and frame; a long frame does not burst.
                    timer = Mathf.Min(timer - interval, interval);
                    trailDue[v] = true;
                    any = true;
                }

                trailTimers[v] = timer;
            }

            if (!any)
            {
                return;
            }

            for (int i = 0; i < projectiles.Capacity; i++)
            {
                if (projectiles.Alive[i] == 0)
                {
                    continue;
                }

                int visual = projectiles.Visual[i];
                if (visual >= trailDue.Count || !trailDue[visual])
                {
                    continue;
                }

                float2 p = math.lerp(projectiles.PrevPositions[i], projectiles.Positions[i], alpha);
                float2 back = -math.normalizesafe(projectiles.Velocities[i]);
                float height = visuals.Looks[visual].ProjectileHeight;
                effects.Spawn(trailEffects[visual], new float3(p.x, height, p.y), back, Color.white, OwnerAlpha(projectiles.Owner[i]));
            }
        }

        private void UpdatePlayers(float uiDelta, float time)
        {
            for (int i = 0; i < hurtFeedback.Count; i++)
            {
                PlayerHurtFeedback feedback = hurtFeedback[i];
                float lost = feedback.Tick(uiDelta);
                if (feedback != localHurt || lost <= 0f)
                {
                    continue;
                }

                float maxHealth = Mathf.Max(1f, feedback.Avatar.MaxHealth.Value);
                hurtPending += lost;
                if (cameraRig != null)
                {
                    cameraRig.AddTrauma(Mathf.Max(presentation.ShakeMinimum, lost / maxHealth * presentation.ShakePerHealthLost));
                }
            }

            if (localHurt == null || localHurt.Avatar == null)
            {
                dangerEdge.Tick(0f, time, presentation.DangerPulseRate);
                return;
            }

            // Damage taken in quick succession shows as one number, so a crowd does not spam the screen.
            hurtCooldown -= uiDelta;
            if (hurtPending > 0f && hurtCooldown <= 0f)
            {
                Vector3 position = localHurt.Avatar.transform.position;
                damageNumbers.Spawn(new Vector3(position.x, presentation.DamageNumberHeight, position.z), hurtPending, DamageNumberKind.Hurt);
                hurtPending = 0f;
                hurtCooldown = presentation.HurtNumberInterval;
            }

            PlayerAvatar avatar = localHurt.Avatar;
            float share = avatar.Health.Value / Mathf.Max(1f, avatar.MaxHealth.Value);
            float threshold = presentation.DangerThreshold;
            float intensity = avatar.IsDead.Value || threshold <= 0f || share >= threshold ? 0f : 1f - share / threshold * 0.6f;
            dangerEdge.Tick(intensity, time, presentation.DangerPulseRate);
        }

        private float OwnerAlpha(byte owner)
        {
            return localPlayer < 0 || owner == localPlayer || owner == CombatSource.None ? 1f : presentation.TeammateEffectAlpha;
        }

        private int ImpactEffectOf(byte visual)
        {
            return EffectOf(impactEffects, visual);
        }

        private int MuzzleEffectOf(byte visual)
        {
            return EffectOf(muzzleEffects, visual);
        }

        private static int EffectOf(List<int> table, byte visual)
        {
            return visual < table.Count ? table[visual] : -1;
        }

        private void EnsureLookEffects()
        {
            // Weapons and abilities get a visual index the first time someone owns them; register their effects then.
            IReadOnlyList<IProjectileLook> looks = visuals.Looks;
            while (impactEffects.Count < looks.Count)
            {
                IProjectileLook look = looks[impactEffects.Count];
                impactEffects.Add(effects.Register(look.ImpactEffect));
                muzzleEffects.Add(effects.Register(look.MuzzleEffect));
                castEffects.Add(effects.Register(look.CastEffect));
                trailEffects.Add(effects.Register(look.TrailEffect));
                blastEffects.Add(effects.Register(look.BlastEffect));
                trailTimers.Add(0f);
                trailDue.Add(false);
            }
        }
    }
}
