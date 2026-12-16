using System;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;

namespace Toypocalypse.Core
{
    /// <summary>
    /// Draws many copies of one mesh with Graphics.RenderMeshInstanced. Every instance carries a color and
    /// four shader parameters (_InstanceColor, _InstanceParams in the InstancedToy shader).
    /// Fill it each frame with Add or AddRange, then call Flush; no allocations after construction.
    /// </summary>
    public sealed class InstancedBatch
    {
        public const int MaxPerDraw = 1023;

        private static readonly int ColorId = Shader.PropertyToID("_InstanceColor");
        private static readonly int ParamsId = Shader.PropertyToID("_InstanceParams");

        private readonly Matrix4x4[] matrices = new Matrix4x4[MaxPerDraw];
        private readonly Vector4[] colors = new Vector4[MaxPerDraw];
        private readonly Vector4[] parameters = new Vector4[MaxPerDraw];
        private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        private readonly Mesh mesh;
        private RenderParams renderParams;
        private int count;

        public InstancedBatch(Mesh mesh, Material material, Bounds worldBounds)
        {
            if (mesh == null)
            {
                throw new ArgumentNullException(nameof(mesh));
            }

            if (material == null)
            {
                throw new ArgumentNullException(nameof(material));
            }

            this.mesh = mesh;
            renderParams = new RenderParams(material)
            {
                worldBounds = worldBounds,
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
                matProps = block,
            };
        }

        public int DrawnThisFrame { get; private set; }

        public void Add(in Matrix4x4 matrix, in Vector4 color, in Vector4 instanceParams)
        {
            matrices[count] = matrix;
            colors[count] = color;
            parameters[count] = instanceParams;
            count++;
            if (count == MaxPerDraw)
            {
                Draw();
            }
        }

        /// <summary>Adds instances prepared by a job. All three arrays use the same indices.</summary>
        public void AddRange(NativeArray<float4x4> sourceMatrices, NativeArray<float4> sourceColors, NativeArray<float4> sourceParams, int start, int length)
        {
            NativeArray<Matrix4x4> m = sourceMatrices.Reinterpret<Matrix4x4>();
            NativeArray<Vector4> c = sourceColors.Reinterpret<Vector4>();
            NativeArray<Vector4> p = sourceParams.Reinterpret<Vector4>();

            int done = 0;
            while (done < length)
            {
                int chunk = Math.Min(MaxPerDraw - count, length - done);
                NativeArray<Matrix4x4>.Copy(m, start + done, matrices, count, chunk);
                NativeArray<Vector4>.Copy(c, start + done, colors, count, chunk);
                NativeArray<Vector4>.Copy(p, start + done, parameters, count, chunk);
                count += chunk;
                done += chunk;
                if (count == MaxPerDraw)
                {
                    Draw();
                }
            }
        }

        /// <summary>Draws what is left and resets the frame counter.</summary>
        public void Flush()
        {
            Draw();
        }

        public void BeginFrame()
        {
            count = 0;
            DrawnThisFrame = 0;
        }

        private void Draw()
        {
            if (count == 0)
            {
                return;
            }

            block.SetVectorArray(ColorId, colors);
            block.SetVectorArray(ParamsId, parameters);
            renderParams.matProps = block;
            Graphics.RenderMeshInstanced(renderParams, mesh, 0, matrices, count);
            DrawnThisFrame += count;
            count = 0;
        }
    }
}
