using UnityEngine;
using UnityEngine.UIElements;

namespace Toypocalypse.UI
{
    public struct DamageNumberStyle
    {
        public Color Normal;
        public Color Crit;
        public float FontSize;
        public float CritFontSize;
        public float Lifetime;
        public float RiseSpeed;
    }

    /// <summary>
    /// Floating damage numbers from a fixed pool of labels. Each number sticks to its world position and rises;
    /// when the pool is full, the oldest number is reused.
    /// </summary>
    public sealed class DamageNumberView
    {
        private readonly VisualElement layer;
        private readonly Label[] labels;
        private readonly Vector3[] worldPositions;
        private readonly float[] ages;
        private readonly bool[] crits;
        private readonly DamageNumberStyle style;
        private int next;

        public DamageNumberView(VisualElement parent, int poolSize, DamageNumberStyle style)
        {
            this.style = style;
            layer = UiStyle.FullScreen(PickingMode.Ignore);
            parent.Add(layer);

            labels = new Label[poolSize];
            worldPositions = new Vector3[poolSize];
            ages = new float[poolSize];
            crits = new bool[poolSize];

            for (int i = 0; i < poolSize; i++)
            {
                Label label = UiStyle.Label(string.Empty, style.FontSize, style.Normal, FontStyle.Bold);
                label.style.position = Position.Absolute;
                label.style.display = DisplayStyle.None;
                layer.Add(label);
                labels[i] = label;
                ages[i] = float.MaxValue;
            }
        }

        public void Spawn(Vector3 worldPosition, float amount, bool crit)
        {
            int i = next;
            next = (next + 1) % labels.Length;

            Label label = labels[i];
            label.text = Mathf.RoundToInt(amount).ToString();
            label.style.color = crit ? style.Crit : style.Normal;
            label.style.fontSize = crit ? style.CritFontSize : style.FontSize;
            label.style.display = DisplayStyle.Flex;
            worldPositions[i] = worldPosition;
            ages[i] = 0f;
            crits[i] = crit;
        }

        public void Tick(float deltaTime, Camera camera)
        {
            IPanel panel = layer.panel;
            if (panel == null || camera == null)
            {
                return;
            }

            for (int i = 0; i < labels.Length; i++)
            {
                if (ages[i] >= style.Lifetime)
                {
                    continue;
                }

                ages[i] += deltaTime;
                Label label = labels[i];
                if (ages[i] >= style.Lifetime)
                {
                    label.style.display = DisplayStyle.None;
                    continue;
                }

                Vector3 world = worldPositions[i] + Vector3.up * (ages[i] * style.RiseSpeed);
                Vector2 point = RuntimePanelUtils.CameraTransformWorldToPanel(panel, world, camera);
                label.style.left = point.x;
                label.style.top = point.y;
                label.style.opacity = 1f - Mathf.Clamp01((ages[i] / style.Lifetime - 0.6f) / 0.4f);
            }
        }

        public void Clear()
        {
            for (int i = 0; i < labels.Length; i++)
            {
                ages[i] = float.MaxValue;
                labels[i].style.display = DisplayStyle.None;
            }
        }
    }
}
