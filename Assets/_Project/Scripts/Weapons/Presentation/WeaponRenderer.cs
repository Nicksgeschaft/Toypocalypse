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
    /// behind the muzzle stay hidden until the projectile has flown far enough. Visual only, no simulation.
    /// </summary>
    public sealed class WeaponRenderer
    {
        private readonly ProjectileSystem projectiles;
        private readonly OrbitSystem orbits;
        private readonly HordeSimulation horde;
        private readonly WeaponVisuals visuals;
        private readonly List<InstancedBatch> batches = new List<InstancedBatch>();
        private readonly List<BundleLayout> layouts = new List<BundleLayout>();
        private readonly Bounds bounds;

        public WeaponRenderer(ProjectileSystem projectiles, OrbitSystem orbits, HordeSimulation horde, WeaponVisuals visuals, Bounds worldBounds)
        {
            this.projectiles = projectiles;
            this.orbits = orbits;
            this.horde = horde;
            this.visuals = visuals;
            bounds = worldBounds;
        }

        public void Render(float alpha, float renderRunTime)
        {
            EnsureBatches();
            for (int b = 0; b < batches.Count; b++)
            {
                batches[b]?.BeginFrame();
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

                WeaponDefinition definition = visuals.Definitions[visual];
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

                WeaponDefinition definition = visuals.Definitions[group.Visual];
                float2 center = horde.Players[group.Owner].Position;
                float spin = math.degrees(renderRunTime * group.AngularSpeed * 3f);
                for (int b = 0; b < group.Count; b++)
                {
                    float2 p = OrbitSystem.BladePosition(group, center, b, renderRunTime);
                    Quaternion rotation = Quaternion.Euler(0f, spin, 0f);
                    batch.Add(Matrix4x4.TRS(new Vector3(p.x, definition.ProjectileHeight, p.y), rotation, definition.ProjectileScale), white, noWobble);
                }
            }

            for (int b = 0; b < batches.Count; b++)
            {
                batches[b]?.Flush();
            }
        }

        private void EnsureBatches()
        {
            IReadOnlyList<WeaponDefinition> definitions = visuals.Definitions;
            while (batches.Count < definitions.Count)
            {
                WeaponDefinition definition = definitions[batches.Count];
                batches.Add(definition.ProjectileMesh != null && definition.ProjectileMaterial != null
                    ? new InstancedBatch(definition.ProjectileMesh, definition.ProjectileMaterial, bounds)
                    : null);
                layouts.Add(BundleLayout.Create(definition.ProjectileBundle));
            }
        }

        /// <summary>Tracer offsets and colors of one weapon's bundle, built once. Null for a single mesh.</summary>
        private sealed class BundleLayout
        {
            public float[] Back;
            public float[] Side;
            public Vector4[] Colors;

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
                }

                return layout;
            }
        }
    }
}
