using System;
using System.Collections.Generic;
using Toypocalypse.Core;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace Toypocalypse.Enemies
{
    /// <summary>
    /// Draws the horde with one instanced batch per enemy type. A Burst job interpolates between the last two
    /// ticks and groups the instances by type. Reads only state, never changes the simulation.
    /// </summary>
    public sealed class HordeRenderer : IDisposable
    {
        private readonly HordeSimulation horde;
        private readonly InstancedBatch[] batches;
        private NativeArray<TypeVisual> visuals;
        private NativeArray<int> typeCounts;
        private NativeArray<int> typeOffsets;
        private NativeArray<float4x4> matrices;
        private NativeArray<float4> colors;
        private NativeArray<float4> parameters;

        public HordeRenderer(HordeSimulation horde, Color tierTint)
        {
            this.horde = horde;
            IReadOnlyList<EnemyDefinition> types = horde.TypeDefinitions;
            batches = new InstancedBatch[types.Count];
            visuals = new NativeArray<TypeVisual>(types.Count, Allocator.Persistent);
            typeCounts = new NativeArray<int>(types.Count, Allocator.Persistent);
            typeOffsets = new NativeArray<int>(types.Count, Allocator.Persistent);
            matrices = new NativeArray<float4x4>(horde.Capacity, Allocator.Persistent);
            colors = new NativeArray<float4>(horde.Capacity, Allocator.Persistent);
            parameters = new NativeArray<float4>(horde.Capacity, Allocator.Persistent);

            GridInfo grid = horde.Obstacles.Grid;
            float2 size = new float2(grid.Width, grid.Height) * grid.CellSize;
            var bounds = new Bounds(
                new Vector3(grid.Origin.x + size.x * 0.5f, 0f, grid.Origin.y + size.y * 0.5f),
                new Vector3(size.x + 10f, 20f, size.y + 10f));

            for (int t = 0; t < types.Count; t++)
            {
                EnemyDefinition definition = types[t];
                if (definition.Mesh == null || definition.Material == null)
                {
                    continue;
                }

                batches[t] = new InstancedBatch(definition.Mesh, definition.Material, bounds);
                // Fit the mesh's footprint to the collision diameter, so any mesh matches the simulation.
                Bounds meshBounds = definition.Mesh.bounds;
                float footprint = Mathf.Max(0.0001f, Mathf.Max(meshBounds.size.x, meshBounds.size.z));
                float scale = definition.Radius * 2f * definition.VisualScale / footprint;
                visuals[t] = new TypeVisual
                {
                    Scale = scale,
                    HeightOffset = -meshBounds.min.y * scale,
                    TierTint = new float4(tierTint.r, tierTint.g, tierTint.b, 1f),
                };
            }
        }

        public int DrawnLastFrame { get; private set; }

        public void Render(float alpha)
        {
            new BuildHordeInstancesJob
            {
                Alpha = math.saturate(alpha),
                PrevPositions = horde.PrevPositions,
                Positions = horde.Positions,
                Velocities = horde.Velocities,
                Alive = horde.Alive,
                TypeIndex = horde.TypeIndex,
                Tier = horde.Tier,
                HitFlash = horde.HitFlash,
                WobblePhase = horde.WobblePhase,
                Visuals = visuals,
                TypeCounts = typeCounts,
                TypeOffsets = typeOffsets,
                Matrices = matrices,
                Colors = colors,
                Parameters = parameters,
            }.Run();

            DrawnLastFrame = 0;
            for (int t = 0; t < batches.Length; t++)
            {
                InstancedBatch batch = batches[t];
                if (batch == null || typeCounts[t] == 0)
                {
                    continue;
                }

                batch.BeginFrame();
                batch.AddRange(matrices, colors, parameters, typeOffsets[t], typeCounts[t]);
                batch.Flush();
                DrawnLastFrame += batch.DrawnThisFrame;
            }
        }

        public void Dispose()
        {
            if (visuals.IsCreated)
            {
                visuals.Dispose();
                typeCounts.Dispose();
                typeOffsets.Dispose();
                matrices.Dispose();
                colors.Dispose();
                parameters.Dispose();
            }
        }

        private struct TypeVisual
        {
            public float Scale;
            public float HeightOffset;
            public float4 TierTint;
        }

        [BurstCompile]
        private struct BuildHordeInstancesJob : IJob
        {
            public float Alpha;
            [ReadOnly] public NativeArray<float2> PrevPositions;
            [ReadOnly] public NativeArray<float2> Positions;
            [ReadOnly] public NativeArray<float2> Velocities;
            [ReadOnly] public NativeArray<byte> Alive;
            [ReadOnly] public NativeArray<byte> TypeIndex;
            [ReadOnly] public NativeArray<byte> Tier;
            [ReadOnly] public NativeArray<float> HitFlash;
            [ReadOnly] public NativeArray<float> WobblePhase;
            [ReadOnly] public NativeArray<TypeVisual> Visuals;
            public NativeArray<int> TypeCounts;
            public NativeArray<int> TypeOffsets;
            public NativeArray<float4x4> Matrices;
            public NativeArray<float4> Colors;
            public NativeArray<float4> Parameters;

            public void Execute()
            {
                for (int t = 0; t < TypeCounts.Length; t++)
                {
                    TypeCounts[t] = 0;
                }

                for (int i = 0; i < Alive.Length; i++)
                {
                    if (Alive[i] != 0)
                    {
                        TypeCounts[TypeIndex[i]]++;
                    }
                }

                int offset = 0;
                for (int t = 0; t < TypeCounts.Length; t++)
                {
                    TypeOffsets[t] = offset;
                    offset += TypeCounts[t];
                    TypeCounts[t] = 0;
                }

                for (int i = 0; i < Alive.Length; i++)
                {
                    if (Alive[i] == 0)
                    {
                        continue;
                    }

                    int type = TypeIndex[i];
                    TypeVisual visual = Visuals[type];
                    int slot = TypeOffsets[type] + TypeCounts[type];
                    TypeCounts[type]++;

                    float2 p = math.lerp(PrevPositions[i], Positions[i], Alpha);
                    float2 v = Velocities[i];
                    float yaw = math.lengthsq(v) > 0.0001f ? math.atan2(v.x, v.y) : 0f;
                    Matrices[slot] = float4x4.TRS(
                        new float3(p.x, visual.HeightOffset, p.y),
                        quaternion.RotateY(yaw),
                        new float3(visual.Scale));

                    float tier = math.saturate(Tier[i] * 0.4f);
                    Colors[slot] = math.lerp(new float4(1f), visual.TierTint, tier);
                    Parameters[slot] = new float4(HitFlash[i], WobblePhase[i], 1f, 0f);
                }
            }
        }
    }
}
