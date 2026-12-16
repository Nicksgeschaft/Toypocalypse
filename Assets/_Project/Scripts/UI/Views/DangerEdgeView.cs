using System;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace Toypocalypse.UI
{
    /// <summary>
    /// A red glow along the screen edges that pulses while the local player is low on health. The gradient
    /// texture is generated once; per frame only the opacity changes. Lies below the HUD so numbers stay readable.
    /// </summary>
    public sealed class DangerEdgeView : IDisposable
    {
        // Resolution of the generated gradient; it is stretched to the screen, so it can stay small.
        private const int TextureSize = 128;

        // Radius (center = 0, edge midpoints = 1) where the glow starts, and the falloff curve.
        private const float GlowStart = 0.55f;
        private const float GlowExponent = 1.6f;

        // Pulse depth: opacity swings between (1 - depth) and 1 of the intensity.
        private const float PulseDepth = 0.4f;

        private readonly VisualElement layer;
        private readonly Texture2D texture;
        private float shownOpacity = -1f;

        public DangerEdgeView(VisualElement parent, Color color)
        {
            texture = CreateGradient();
            layer = UiStyle.FullScreen(PickingMode.Ignore);
            layer.style.backgroundImage = new StyleBackground(texture);
            layer.style.unityBackgroundImageTintColor = color;
            layer.style.opacity = 0f;
            layer.style.display = DisplayStyle.None;
            parent.Add(layer);
        }

        /// <summary>Current opacity (for tests).</summary>
        public float Opacity => Mathf.Max(0f, shownOpacity);

        /// <summary>intensity 0..1 (0 = hidden); time and pulseRate drive the pulse.</summary>
        public void Tick(float intensity, float time, float pulseRate)
        {
            float pulse = 1f - PulseDepth * (0.5f + 0.5f * Mathf.Sin(time * pulseRate * Mathf.PI * 2f));
            float opacity = Mathf.Clamp01(intensity) * pulse;
            if (Mathf.Abs(opacity - shownOpacity) < 0.005f)
            {
                return;
            }

            shownOpacity = opacity;
            layer.style.opacity = opacity;
            layer.style.display = opacity > 0f ? DisplayStyle.Flex : DisplayStyle.None;
        }

        public void Dispose()
        {
            if (texture != null)
            {
                Object.Destroy(texture);
            }
        }

        private static Texture2D CreateGradient()
        {
            var gradient = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                name = "DangerEdge",
            };

            var pixels = new Color32[TextureSize * TextureSize];
            float corner = Mathf.Sqrt(2f);
            for (int y = 0; y < TextureSize; y++)
            {
                for (int x = 0; x < TextureSize; x++)
                {
                    float u = (x + 0.5f) / TextureSize * 2f - 1f;
                    float v = (y + 0.5f) / TextureSize * 2f - 1f;
                    float distance = Mathf.Sqrt(u * u + v * v);
                    float glow = Mathf.Clamp01((distance - GlowStart) / (corner - GlowStart));
                    byte alpha = (byte)Mathf.RoundToInt(Mathf.Pow(glow, 1f / GlowExponent) * 255f);
                    pixels[y * TextureSize + x] = new Color32(255, 255, 255, alpha);
                }
            }

            gradient.SetPixels32(pixels);
            gradient.Apply(false, true);
            return gradient;
        }
    }
}
