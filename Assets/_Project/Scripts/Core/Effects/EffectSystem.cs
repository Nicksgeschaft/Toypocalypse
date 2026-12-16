using System;
using System.Collections.Generic;
using System.Diagnostics;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using Random = Unity.Mathematics.Random;

namespace Toypocalypse.Core
{
    /// <summary>
    /// All short particle effects of a run in NativeArrays (no ParticleSystem, no GameObjects). Spawning happens
    /// on the main thread; a Burst job moves and ages the particles and keeps the arrays dense; a second job groups
    /// them by effect for one instanced batch per effect. Presentation only: never feeds back into the simulation.
    /// Budgets: a global capacity and a per-effect limit; spawns over budget are dropped, never queued.
    /// </summary>
    public sealed class EffectSystem : IDisposable
    {
        /// <summary>Most different effects one run can register.</summary>
        public const int MaxEffects = 256;

        // Children of children of children: deep enough for any sensible look, and a guard against cycles.
        private const int MaxChildDepth = 3;

        private readonly List<EffectDefinition> definitions = new List<EffectDefinition>(32);
        private readonly Dictionary<EffectDefinition, int> lookup = new Dictionary<EffectDefinition, int>(32);
        private readonly List<InstancedBatch> batches = new List<InstancedBatch>(32);
        private readonly List<float4[]> linearColors = new List<float4[]>(32);
        private readonly List<int[]> childIndices = new List<int[]>(32);
        private readonly Stopwatch watch = new Stopwatch();
        private readonly Bounds bounds;

        private NativeArray<EffectData> data;
        private NativeArray<int> alivePerEffect;
        private NativeArray<int> effectOffsets;
        private NativeArray<int> countRef;

        private NativeArray<float3> positions;
        private NativeArray<float3> velocities;
        private NativeArray<float> ages;
        private NativeArray<float> lifetimes;
        private NativeArray<float4> colors;
        private NativeArray<float3> axes;
        private NativeArray<float> angles;
        private NativeArray<float> sizes;
        private NativeArray<ushort> effects;

        private NativeArray<float4x4> outMatrices;
        private NativeArray<float4> outColors;
        private NativeArray<float4> outParams;

        private Random random;
        private int count;

        public EffectSystem(int capacity, Bounds worldBounds, uint seed)
        {
            Capacity = math.max(1, capacity);
            bounds = worldBounds;
            random = new Random(seed | 1u);

            data = new NativeArray<EffectData>(MaxEffects, Allocator.Persistent);
            alivePerEffect = new NativeArray<int>(MaxEffects, Allocator.Persistent);
            effectOffsets = new NativeArray<int>(MaxEffects, Allocator.Persistent);
            countRef = new NativeArray<int>(1, Allocator.Persistent);

            positions = new NativeArray<float3>(Capacity, Allocator.Persistent);
            velocities = new NativeArray<float3>(Capacity, Allocator.Persistent);
            ages = new NativeArray<float>(Capacity, Allocator.Persistent);
            lifetimes = new NativeArray<float>(Capacity, Allocator.Persistent);
            colors = new NativeArray<float4>(Capacity, Allocator.Persistent);
            axes = new NativeArray<float3>(Capacity, Allocator.Persistent);
            angles = new NativeArray<float>(Capacity, Allocator.Persistent);
            sizes = new NativeArray<float>(Capacity, Allocator.Persistent);
            effects = new NativeArray<ushort>(Capacity, Allocator.Persistent);

            outMatrices = new NativeArray<float4x4>(Capacity, Allocator.Persistent);
            outColors = new NativeArray<float4>(Capacity, Allocator.Persistent);
            outParams = new NativeArray<float4>(Capacity, Allocator.Persistent);
        }

        public int Capacity { get; }

        /// <summary>Living particles.</summary>
        public int ActiveCount => count;

        /// <summary>Spawns dropped because a budget was full (since the run started).</summary>
        public int Dropped { get; private set; }

        /// <summary>Main-thread milliseconds of the last Simulate plus Render.</summary>
        public float LastCostMs { get; private set; }

        public IReadOnlyList<EffectDefinition> Definitions => definitions;

        /// <summary>Index for Spawn, or -1 for null, an unusable effect or a full registry. Call once per effect, not per frame.</summary>
        public int Register(EffectDefinition definition)
        {
            return Register(definition, 0);
        }

        /// <summary>
        /// Spawns one effect and its children. position is on the ground (y = extra height), direction is the
        /// main direction on the ground plane (zero = all around), tint is mixed in by the effect's tint strength,
        /// alpha scales the opacity (teammate effects), countScale scales the particle count (bigger enemies),
        /// sizeScale scales size, spawn spread and speed together (an explosion sized to its radius).
        /// </summary>
        public void Spawn(int effect, float3 position, float2 direction, Color tint, float alpha = 1f, float countScale = 1f, float sizeScale = 1f)
        {
            if (effect < 0 || effect >= definitions.Count)
            {
                return;
            }

            Color linearTint = tint.linear;
            var spawn = new SpawnArgs
            {
                Position = position,
                Direction = direction,
                Tint = new float4(linearTint.r, linearTint.g, linearTint.b, 1f),
                Alpha = alpha,
                CountScale = countScale,
                SizeScale = math.max(0f, sizeScale),
            };
            SpawnRecursive(effect, spawn, 0);
        }

        public void Simulate(float deltaTime)
        {
            watch.Restart();
            countRef[0] = count;
            new SimulateEffectsJob
            {
                DeltaTime = deltaTime,
                Data = data,
                Count = countRef,
                AlivePerEffect = alivePerEffect,
                EffectCount = definitions.Count,
                Positions = positions,
                Velocities = velocities,
                Ages = ages,
                Lifetimes = lifetimes,
                Colors = colors,
                Axes = axes,
                Angles = angles,
                Sizes = sizes,
                Effects = effects,
            }.Run();
            count = countRef[0];
            watch.Stop();
            LastCostMs = (float)watch.Elapsed.TotalMilliseconds;
        }

        public void Render()
        {
            if (count == 0 || definitions.Count == 0)
            {
                return;
            }

            watch.Restart();
            new BuildEffectInstancesJob
            {
                Count = count,
                EffectCount = definitions.Count,
                Data = data,
                Positions = positions,
                Velocities = velocities,
                Ages = ages,
                Lifetimes = lifetimes,
                Colors = colors,
                Axes = axes,
                Angles = angles,
                Sizes = sizes,
                Effects = effects,
                Counts = alivePerEffect,
                Offsets = effectOffsets,
                Matrices = outMatrices,
                OutColors = outColors,
                OutParams = outParams,
            }.Run();

            for (int e = 0; e < definitions.Count; e++)
            {
                InstancedBatch batch = batches[e];
                int alive = alivePerEffect[e];
                if (batch == null || alive == 0)
                {
                    continue;
                }

                batch.BeginFrame();
                batch.AddRange(outMatrices, outColors, outParams, effectOffsets[e], alive);
                batch.Flush();
            }

            watch.Stop();
            LastCostMs += (float)watch.Elapsed.TotalMilliseconds;
        }

        /// <summary>Removes every particle (run restart, level-up screen cleanup).</summary>
        public void Clear()
        {
            count = 0;
            for (int e = 0; e < MaxEffects; e++)
            {
                alivePerEffect[e] = 0;
            }
        }

        public void Dispose()
        {
            if (!data.IsCreated)
            {
                return;
            }

            data.Dispose();
            alivePerEffect.Dispose();
            effectOffsets.Dispose();
            countRef.Dispose();
            positions.Dispose();
            velocities.Dispose();
            ages.Dispose();
            lifetimes.Dispose();
            colors.Dispose();
            axes.Dispose();
            angles.Dispose();
            sizes.Dispose();
            effects.Dispose();
            outMatrices.Dispose();
            outColors.Dispose();
            outParams.Dispose();
        }

        private int Register(EffectDefinition definition, int depth)
        {
            if (definition == null || depth > MaxChildDepth)
            {
                return -1;
            }

            if (lookup.TryGetValue(definition, out int known))
            {
                return known;
            }

            if (definitions.Count >= MaxEffects)
            {
                UnityEngine.Debug.LogError($"EffectSystem: more than {MaxEffects} effects; '{definition.name}' is not shown.");
                return -1;
            }

            int index = definitions.Count;
            definitions.Add(definition);
            lookup.Add(definition, index);
            batches.Add(definition.Mesh != null && definition.Material != null
                ? new InstancedBatch(definition.Mesh, definition.Material, bounds)
                : null);

            Color[] source = definition.Colors;
            var converted = new float4[source != null && source.Length > 0 ? source.Length : 1];
            for (int c = 0; c < converted.Length; c++)
            {
                Color color = source != null && source.Length > 0 ? source[c].linear : Color.white;
                converted[c] = new float4(color.r, color.g, color.b, color.a);
            }

            linearColors.Add(converted);
            data[index] = EffectData.From(definition);

            // Register children after the parent has its slot, so a cycle stops at the lookup above.
            childIndices.Add(null);
            EffectDefinition[] children = definition.Children;
            var indices = new int[children != null ? children.Length : 0];
            for (int c = 0; c < indices.Length; c++)
            {
                indices[c] = Register(children[c], depth + 1);
            }

            childIndices[index] = indices;
            return index;
        }

        private void SpawnRecursive(int effect, in SpawnArgs spawn, int depth)
        {
            EffectDefinition definition = definitions[effect];
            if (batches[effect] != null)
            {
                SpawnParticles(effect, definition, spawn);
            }

            if (depth >= MaxChildDepth)
            {
                return;
            }

            int[] children = childIndices[effect];
            for (int c = 0; c < children.Length; c++)
            {
                if (children[c] >= 0)
                {
                    SpawnRecursive(children[c], spawn, depth + 1);
                }
            }
        }

        private void SpawnParticles(int effect, EffectDefinition definition, in SpawnArgs spawnArgs)
        {
            float3 position = spawnArgs.Position;
            float2 direction = spawnArgs.Direction;
            float4 tint = spawnArgs.Tint;
            float size = spawnArgs.SizeScale;
            Vector2Int range = definition.Count;
            int wanted = (int)math.round(random.NextInt(range.x, range.y + 1) * math.max(0f, spawnArgs.CountScale));
            int room = math.min(Capacity - count, definition.MaxAlive - alivePerEffect[effect]);
            int spawn = math.min(wanted, math.max(0, room));
            Dropped += wanted - spawn;
            if (spawn <= 0)
            {
                return;
            }

            float4[] palette = linearColors[effect];
            float tintStrength = definition.TintStrength;
            bool aimed = definition.Cone < 360f && math.lengthsq(direction) > 0.0001f;
            float baseAngle = aimed ? math.atan2(direction.y, direction.x) : 0f;
            float halfCone = math.radians(definition.Cone) * 0.5f;
            Vector2 lifetime = definition.Lifetime;
            Vector2 speed = definition.Speed;
            Vector2 upSpeed = definition.UpSpeed;

            for (int n = 0; n < spawn; n++)
            {
                int i = count++;
                float angle = aimed ? baseAngle + random.NextFloat(-halfCone, halfCone) : random.NextFloat(0f, math.PI * 2f);
                float horizontal = random.NextFloat(speed.x, speed.y) * size;
                float2 offset = random.NextFloat2Direction() * random.NextFloat(0f, definition.SpawnRadius * size);

                positions[i] = new float3(position.x + offset.x, position.y + definition.Height, position.z + offset.y);
                velocities[i] = new float3(math.cos(angle) * horizontal, random.NextFloat(upSpeed.x, upSpeed.y) * size, math.sin(angle) * horizontal);
                ages[i] = 0f;
                lifetimes[i] = random.NextFloat(lifetime.x, lifetime.y);

                float4 color = palette[random.NextInt(palette.Length)];
                color.xyz = math.lerp(color.xyz, color.xyz * tint.xyz, tintStrength);
                color.w *= math.saturate(spawnArgs.Alpha);
                colors[i] = color;
                axes[i] = random.NextFloat3Direction();
                angles[i] = random.NextFloat(0f, math.PI * 2f);
                sizes[i] = size;
                effects[i] = (ushort)effect;
            }

            alivePerEffect[effect] += spawn;
        }

        private struct SpawnArgs
        {
            public float3 Position;
            public float2 Direction;
            public float4 Tint;
            public float Alpha;
            public float CountScale;
            public float SizeScale;
        }

        /// <summary>Blittable copy of the per-particle rules of one effect, for the jobs.</summary>
        private struct EffectData
        {
            public float3 Shape;
            public float StartSize;
            public float EndSize;
            public float FadeStart;
            public float Stretch;
            public float Spin;
            public float Gravity;
            public float Drag;
            public byte Floor;
            public byte Flat;

            public static EffectData From(EffectDefinition definition)
            {
                Vector3 shape = definition.Shape;
                return new EffectData
                {
                    Shape = new float3(shape.x, shape.y, shape.z),
                    StartSize = definition.StartSize,
                    EndSize = definition.EndSize,
                    FadeStart = math.saturate(definition.FadeStart),
                    Stretch = definition.Stretch,
                    Spin = math.radians(definition.Spin),
                    Gravity = definition.Gravity,
                    Drag = definition.Drag,
                    Floor = definition.CollideWithFloor ? (byte)1 : (byte)0,
                    Flat = definition.Orientation == EffectOrientation.Flat ? (byte)1 : (byte)0,
                };
            }
        }

        /// <summary>Ages and moves every particle; removes dead ones by moving the last one into their slot.</summary>
        [BurstCompile]
        private struct SimulateEffectsJob : IJob
        {
            // Height of the floor plane particles rest on, so they do not flicker inside the carpet.
            private const float FloorHeight = 0.02f;

            public float DeltaTime;
            public int EffectCount;
            [ReadOnly] public NativeArray<EffectData> Data;
            public NativeArray<int> Count;
            public NativeArray<int> AlivePerEffect;
            public NativeArray<float3> Positions;
            public NativeArray<float3> Velocities;
            public NativeArray<float> Ages;
            public NativeArray<float> Lifetimes;
            public NativeArray<float4> Colors;
            public NativeArray<float3> Axes;
            public NativeArray<float> Angles;
            public NativeArray<float> Sizes;
            public NativeArray<ushort> Effects;

            public void Execute()
            {
                for (int e = 0; e < EffectCount; e++)
                {
                    AlivePerEffect[e] = 0;
                }

                int count = Count[0];
                int i = 0;
                while (i < count)
                {
                    float age = Ages[i] + DeltaTime;
                    if (age >= Lifetimes[i])
                    {
                        count--;
                        Move(count, i);
                        continue;
                    }

                    EffectData data = Data[Effects[i]];
                    float3 velocity = Velocities[i];
                    velocity.y -= data.Gravity * DeltaTime;
                    velocity *= math.max(0f, 1f - data.Drag * DeltaTime);
                    float3 position = Positions[i] + velocity * DeltaTime;
                    if (data.Floor != 0 && position.y < FloorHeight)
                    {
                        position.y = FloorHeight;
                        velocity = new float3(velocity.x * 0.5f, 0f, velocity.z * 0.5f);
                    }

                    Ages[i] = age;
                    Positions[i] = position;
                    Velocities[i] = velocity;
                    AlivePerEffect[Effects[i]]++;
                    i++;
                }

                Count[0] = count;
            }

            private void Move(int from, int to)
            {
                Positions[to] = Positions[from];
                Velocities[to] = Velocities[from];
                Ages[to] = Ages[from];
                Lifetimes[to] = Lifetimes[from];
                Colors[to] = Colors[from];
                Axes[to] = Axes[from];
                Angles[to] = Angles[from];
                Sizes[to] = Sizes[from];
                Effects[to] = Effects[from];
            }
        }

        /// <summary>Groups particles by effect (counting sort) and builds their matrices and faded colors.</summary>
        [BurstCompile]
        private struct BuildEffectInstancesJob : IJob
        {
            public int Count;
            public int EffectCount;
            [ReadOnly] public NativeArray<EffectData> Data;
            [ReadOnly] public NativeArray<float3> Positions;
            [ReadOnly] public NativeArray<float3> Velocities;
            [ReadOnly] public NativeArray<float> Ages;
            [ReadOnly] public NativeArray<float> Lifetimes;
            [ReadOnly] public NativeArray<float4> Colors;
            [ReadOnly] public NativeArray<float3> Axes;
            [ReadOnly] public NativeArray<float> Angles;
            [ReadOnly] public NativeArray<float> Sizes;
            [ReadOnly] public NativeArray<ushort> Effects;
            public NativeArray<int> Counts;
            public NativeArray<int> Offsets;
            public NativeArray<float4x4> Matrices;
            public NativeArray<float4> OutColors;
            public NativeArray<float4> OutParams;

            public void Execute()
            {
                for (int e = 0; e < EffectCount; e++)
                {
                    Counts[e] = 0;
                }

                for (int i = 0; i < Count; i++)
                {
                    Counts[Effects[i]]++;
                }

                int offset = 0;
                for (int e = 0; e < EffectCount; e++)
                {
                    Offsets[e] = offset;
                    offset += Counts[e];
                    Counts[e] = 0;
                }

                for (int i = 0; i < Count; i++)
                {
                    int effect = Effects[i];
                    EffectData data = Data[effect];
                    int slot = Offsets[effect] + Counts[effect];
                    Counts[effect]++;

                    float t = math.saturate(Ages[i] / Lifetimes[i]);
                    float size = math.lerp(data.StartSize, data.EndSize, t);
                    float3 scale = data.Shape * (size * Sizes[i]);
                    float3 velocity = Velocities[i];
                    float speed = math.length(velocity);

                    quaternion rotation;
                    if (data.Stretch > 0f && speed > 0.01f)
                    {
                        rotation = quaternion.LookRotationSafe(velocity / speed, new float3(0f, 1f, 0f));
                        scale.z *= 1f + speed * data.Stretch;
                    }
                    else if (data.Flat != 0)
                    {
                        rotation = quaternion.RotateY(Angles[i] + data.Spin * Ages[i]);
                    }
                    else
                    {
                        rotation = quaternion.AxisAngle(Axes[i], Angles[i] + data.Spin * Ages[i]);
                    }

                    Matrices[slot] = float4x4.TRS(Positions[i], rotation, scale);

                    float fade = t <= data.FadeStart ? 1f : 1f - (t - data.FadeStart) / math.max(0.0001f, 1f - data.FadeStart);
                    float4 color = Colors[i];
                    color.w *= math.saturate(fade);
                    OutColors[slot] = color;
                    OutParams[slot] = float4.zero;
                }
            }
        }
    }
}
