using System.Collections.Generic;
using Toypocalypse.Core;
using Toypocalypse.Enemies;
using Unity.Mathematics;
using UnityEngine;

namespace Toypocalypse.Weapons
{
    /// <summary>
    /// Draws projectiles and orbiting blades with one instanced batch per weapon visual.
    /// Projectiles are interpolated between ticks, blades are placed at the exact render time.
    /// A projectile with a ProjectileBundle is drawn as several tracers from a precomputed layout; tracers
    /// behind the muzzle stay hidden until the projectile has flown far enough. When a bundled projectile ends,
    /// its remaining tracers fly on to the end point and vanish there (afterflight), so a hit does not erase the
    /// whole bundle at once. Orbiting blades can draw fading afterimages (BladeTrail). Visual only, no simulation.
    /// </summary>
    public sealed class WeaponRenderer
    {
        private readonly ProjectileSystem projectiles;
        private readonly OrbitSystem orbits;
        private readonly HordeSimulation horde;
        private readonly WeaponVisuals visuals;
        private readonly List<InstancedBatch> batches = new List<InstancedBatch>();
        private readonly List<InstancedBatch> trailBatches = new List<InstancedBatch>();
        private readonly List<BundleLayout> layouts = new List<BundleLayout>();
        private readonly Bounds bounds;
        private readonly Afterflight[] afterflights;
        private int nextAfterflight;

        public WeaponRenderer(ProjectileSystem projectiles, OrbitSystem orbits, HordeSimulation horde, WeaponVisuals visuals, Bounds worldBounds)
        {
            this.projectiles = projectiles;
            this.orbits = orbits;
            this.horde = horde;
            this.visuals = visuals;
            bounds = worldBounds;

            // Afterflights last only until the last tracer reaches the end point (a fraction of a second), so
            // there are never more of them than projectiles in flight.
            afterflights = new Afterflight[math.max(1, projectiles.Capacity)];
            for (int a = 0; a < afterflights.Length; a++)
            {
                afterflights[a].Active = false;
            }
        }

        /// <summary>Teammates' blade trails are drawn with this opacity factor (GDD readability rule).</summary>
        public float TeammateAlpha { get; set; } = 1f;

        /// <summary>Player index of this machine's player; -1 = none (everything drawn at full opacity).</summary>
        public int LocalPlayer { get; set; } = -1;

        /// <summary>
        /// Lets the remaining tracers of an ended bundled projectile fly on to its end point. renderLag is how far
        /// (in seconds) the interpolated drawing trails the simulation, so the tracers continue where they were drawn.
        /// </summary>
        public void AddEnded(in ProjectileEndEvent ended, float renderLag)
        {
            EnsureBatches();
            if (ended.Source >= layouts.Count || layouts[ended.Source] == null || ended.Speed <= 0f)
            {
                return;
            }

            afterflights[nextAfterflight] = new Afterflight
            {
                Active = true,
                End = ended.Position,
                Direction = ended.Direction,
                Speed = ended.Speed,
                Traveled = ended.Traveled,
                Visual = ended.Source,
                Mirror = ended.Lane == 0 ? 1f : -1f,
                Age = -math.max(0f, renderLag),
            };
            nextAfterflight = (nextAfterflight + 1) % afterflights.Length;
        }

        /// <summary>Drops all afterflights (run restart).</summary>
        public void ClearAfterflights()
        {
            for (int a = 0; a < afterflights.Length; a++)
            {
                afterflights[a].Active = false;
            }
        }

        public void Render(float alpha, float renderRunTime, float deltaTime)
        {
            EnsureBatches();
            for (int b = 0; b < batches.Count; b++)
            {
                batches[b]?.BeginFrame();
                trailBatches[b]?.BeginFrame();
            }

            Vector4 white = Vector4.one;
            Vector4 noWobble = Vector4.zero;

            for (int i = 0; i < projectiles.Capacity; i++)
            {
                if (projectiles.Alive[i] == 0)
                {
                    continue;
                }

                int visual = projectiles.Visual[i];
                InstancedBatch batch = batches[visual];
                if (batch == null)
                {
                    continue;
                }

                IProjectileLook definition = visuals.Looks[visual];
                float2 end = projectiles.Positions[i];
                float2 p = math.lerp(projectiles.PrevPositions[i], end, alpha);
                float2 v = projectiles.Velocities[i];
                Quaternion rotation = Quaternion.Euler(0f, math.degrees(math.atan2(v.x, v.y)), 0f);
                BundleLayout layout = layouts[visual];
                if (layout == null)
                {
                    batch.Add(Matrix4x4.TRS(new Vector3(p.x, definition.ProjectileHeight, p.y), rotation, definition.ProjectileScale), white, noWobble);
                    continue;
                }

                // Distance flown at render time; tracers further back than that would still be inside the muzzle.
                float flown = projectiles.Traveled[i] - math.distance(end, p);
                float2 forward = math.normalizesafe(v, new float2(0f, 1f));
                float2 right = new float2(forward.y, -forward.x);
                float mirror = (i & 1) == 0 ? 1f : -1f;
                for (int k = 0; k < layout.Back.Length; k++)
                {
                    float back = layout.Back[k];
                    if (back > flown)
                    {
                        continue;
                    }

                    float2 q = p - forward * back + right * (layout.Side[k] * mirror);
                    batch.Add(Matrix4x4.TRS(new Vector3(q.x, definition.ProjectileHeight, q.y), rotation, definition.ProjectileScale), layout.Colors[k], noWobble);
                }
            }

            RenderAfterflights(deltaTime);

            for (int g = 0; g < orbits.Groups.Length; g++)
            {
                OrbitGroup group = orbits.Groups[g];
                if (group.Active == 0 || group.Owner >= horde.PlayerCount)
                {
                    continue;
                }

                InstancedBatch batch = group.Visual < batches.Count ? batches[group.Visual] : null;
                if (batch == null)
                {
                    continue;
                }

                IProjectileLook definition = visuals.Looks[group.Visual];
                float2 center = horde.Players[group.Owner].Position;
                float spin = math.degrees(renderRunTime * group.AngularSpeed * 3f);
                for (int b = 0; b < group.Count; b++)
                {
                    float2 p = OrbitSystem.BladePosition(group, center, b, renderRunTime);
                    Quaternion rotation = Quaternion.Euler(0f, spin, 0f);
                    batch.Add(Matrix4x4.TRS(new Vector3(p.x, definition.ProjectileHeight, p.y), rotation, definition.ProjectileScale), white, noWobble);
                }

                RenderTrail(group, definition, center, renderRunTime);
            }

            for (int b = 0; b < batches.Count; b++)
            {
                batches[b]?.Flush();
                trailBatches[b]?.Flush();
            }
        }

        private void RenderAfterflights(float deltaTime)
        {
            Vector4 noWobble = Vector4.zero;
            for (int a = 0; a < afterflights.Length; a++)
            {
                if (!afterflights[a].Active)
                {
                    continue;
                }

                ref Afterflight flight = ref afterflights[a];
                flight.Age += deltaTime;
                BundleLayout layout = layouts[flight.Visual];
                InstancedBatch batch = batches[flight.Visual];
                float moved = flight.Speed * flight.Age;
                if (batch == null || moved >= layout.MaxBack)
                {
                    flight.Active = false;
                    continue;
                }

                IProjectileLook definition = visuals.Looks[flight.Visual];
                Quaternion rotation = Quaternion.Euler(0f, math.degrees(math.atan2(flight.Direction.x, flight.Direction.y)), 0f);
                float2 right = new float2(flight.Direction.y, -flight.Direction.x);
                for (int k = 0; k < layout.Back.Length; k++)
                {
                    // Distance of this tracer behind the end point; it is drawn while it has not reached the end
                    // and has already left the muzzle.
                    float behind = layout.Back[k] - moved;
                    if (behind <= 0f || behind > flight.Traveled)
                    {
                        continue;
                    }

                    float2 q = flight.End - flight.Direction * behind + right * (layout.Side[k] * flight.Mirror);
                    batch.Add(Matrix4x4.TRS(new Vector3(q.x, definition.ProjectileHeight, q.y), rotation, definition.ProjectileScale), layout.Colors[k], noWobble);
                }
            }
        }

        private void RenderTrail(in OrbitGroup group, IProjectileLook definition, float2 center, float renderRunTime)
        {
            BladeTrail trail = definition.BladeTrail;
            InstancedBatch trailBatch = trailBatches[group.Visual];
            int steps = math.min(trail.Count, WeaponDefinition.MaxTrailCount);
            if (trailBatch == null || steps <= 0)
            {
                return;
            }

            float ownerAlpha = LocalPlayer < 0 || group.Owner == LocalPlayer ? 1f : TeammateAlpha;
            Vector4 noParams = Vector4.zero;
            for (int k = 1; k <= steps; k++)
            {
                float time = renderRunTime - k * trail.TimeStep;
                if (time < group.StartTime)
                {
                    break;
                }

                float fade = trail.Alpha * (1f - (k - 1f) / steps) * ownerAlpha;
                var color = new Vector4(1f, 1f, 1f, fade);
                float spin = math.degrees(time * group.AngularSpeed * 3f);
                Quaternion rotation = Quaternion.Euler(0f, spin, 0f);
                for (int b = 0; b < group.Count; b++)
                {
                    float2 p = OrbitSystem.BladePosition(group, center, b, time);
                    trailBatch.Add(Matrix4x4.TRS(new Vector3(p.x, definition.ProjectileHeight, p.y), rotation, definition.ProjectileScale), color, noParams);
                }
            }
        }

        private void EnsureBatches()
        {
            IReadOnlyList<IProjectileLook> looks = visuals.Looks;
            while (batches.Count < looks.Count)
            {
                IProjectileLook definition = looks[batches.Count];
                batches.Add(definition.ProjectileMesh != null && definition.ProjectileMaterial != null
                    ? new InstancedBatch(definition.ProjectileMesh, definition.ProjectileMaterial, bounds)
                    : null);
                BladeTrail trail = definition.BladeTrail;
                trailBatches.Add(definition.ProjectileMesh != null && trail.Count > 0 && trail.Material != null
                    ? new InstancedBatch(definition.ProjectileMesh, trail.Material, bounds)
                    : null);
                layouts.Add(BundleLayout.Create(definition.ProjectileBundle));
            }
        }

        private struct Afterflight
        {
            public bool Active;
            public float2 End;
            public float2 Direction;
            public float Speed;
            public float Traveled;
            public float Mirror;
            public float Age;
            public byte Visual;
        }

        /// <summary>Tracer offsets and colors of one weapon's bundle, built once. Null for a single mesh.</summary>
        private sealed class BundleLayout
        {
            public float[] Back;
            public float[] Side;
            public Vector4[] Colors;

            /// <summary>Distance of the last tracer behind the lead one.</summary>
            public float MaxBack;

            public static BundleLayout Create(ProjectileBundle bundle)
            {
                int count = math.min(bundle.DrawCount, WeaponDefinition.MaxBundleCount);
                if (count <= 1)
                {
                    return null;
                }

                var layout = new BundleLayout { Back = new float[count], Side = new float[count], Colors = new Vector4[count] };
                var random = new Unity.Mathematics.Random(0x9E3779B9u);
                for (int k = 0; k < count; k++)
                {
                    // The lead tracer sits on the projectile (where it hits); the others alternate lanes behind it.
                    float lane = bundle.LaneOffset * 0.5f * ((k & 1) == 0 ? -1f : 1f);
                    layout.Side[k] = lane + random.NextFloat(-bundle.Jitter, bundle.Jitter);
                    layout.Back[k] = k == 0 ? 0f : math.max(0f, k * bundle.Spacing + random.NextFloat(-bundle.Jitter, bundle.Jitter));
                    Color tint = bundle.Tints != null && bundle.Tints.Length > 0 ? bundle.Tints[k % bundle.Tints.Length] : Color.white;
                    layout.Colors[k] = tint;
                    layout.MaxBack = math.max(layout.MaxBack, layout.Back[k]);
                }

                return layout;
            }
        }
    }
}
