using Toypocalypse.Core;
using Unity.Mathematics;
using UnityEngine;

namespace Toypocalypse.Player
{
    /// <summary>Draws experience orbs instanced; color by value (small, medium, large).</summary>
    public sealed class XpOrbRenderer
    {
        private readonly XpOrbSystem orbs;
        private readonly InstancedBatch batch;
        private readonly Vector4[] tierColors;
        private readonly float scale;
        private readonly float height;

        public XpOrbRenderer(XpOrbSystem orbs, Mesh mesh, Material material, Color[] colorsBySize, float scale, float height, Bounds worldBounds)
        {
            this.orbs = orbs;
            batch = new InstancedBatch(mesh, material, worldBounds);
            tierColors = new Vector4[colorsBySize.Length];
            for (int i = 0; i < colorsBySize.Length; i++)
            {
                tierColors[i] = colorsBySize[i];
            }

            this.scale = scale;
            this.height = height;
        }

        public void Render(float alpha, float time)
        {
            batch.BeginFrame();
            for (int i = 0; i < orbs.Capacity; i++)
            {
                if (orbs.Alive[i] == 0)
                {
                    continue;
                }

                float2 p = math.lerp(orbs.PrevPositions[i], orbs.Positions[i], alpha);
                int value = orbs.Value[i];
                int colorIndex = math.clamp(value <= 1 ? 0 : value <= 3 ? 1 : 2, 0, tierColors.Length - 1);
                float size = scale * (1f + math.min(value, 25) * 0.04f);
                float bob = math.sin(time * 4f + i) * 0.05f;
                Matrix4x4 matrix = Matrix4x4.TRS(
                    new Vector3(p.x, height + bob, p.y),
                    Quaternion.Euler(45f, time * 90f + i * 13f, 45f),
                    new Vector3(size, size, size));
                batch.Add(matrix, tierColors[colorIndex], Vector4.zero);
            }

            batch.Flush();
        }
    }
}
