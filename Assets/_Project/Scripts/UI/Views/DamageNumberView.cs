using UnityEngine;
using UnityEngine.UIElements;

namespace Toypocalypse.UI
{
    public enum DamageNumberKind
    {
        /// <summary>Damage dealt to an enemy.</summary>
        Normal,

        /// <summary>A critical hit on an enemy.</summary>
        Crit,

        /// <summary>Damage the local player took.</summary>
        Hurt,
    }

    public struct DamageNumberStyle
    {
        public Color Normal;
        public Color Crit;
        public Color Hurt;
        public float FontSize;
        public float CritFontSize;
        public float HurtFontSize;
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
        private readonly DamageNumberStyle style;
        private readonly string[] numberTexts;
        private int next;

        public DamageNumberView(VisualElement parent, int poolSize, DamageNumberStyle style)
        {
            this.style = style;
            layer = UiStyle.FullScreen(PickingMode.Ignore);
            parent.Add(layer);

            labels = new Label[poolSize];
            worldPositions = new Vector3[poolSize];
            ages = new float[poolSize];
            numberTexts = new string[MaxCachedNumber + 1];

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

        // Numbers up to this value are cached as strings, so showing damage allocates nothing after warm-up.
        private const int MaxCachedNumber = 9999;

        public void Spawn(Vector3 worldPosition, float amount, DamageNumberKind kind)
        {
            if (labels.Length == 0)
            {
                return;
            }

            int i = next;
            next = (next + 1) % labels.Length;

            Label label = labels[i];
            label.text = NumberText(Mathf.Max(1, Mathf.RoundToInt(amount)));
            label.style.color = kind == DamageNumberKind.Crit ? style.Crit : kind == DamageNumberKind.Hurt ? style.Hurt : style.Normal;
            label.style.fontSize = kind == DamageNumberKind.Crit ? style.CritFontSize : kind == DamageNumberKind.Hurt ? style.HurtFontSize : style.FontSize;
            label.style.display = DisplayStyle.Flex;
            worldPositions[i] = worldPosition;
            ages[i] = 0f;
        }

        private string NumberText(int value)
        {
            if (value > MaxCachedNumber)
            {
                return value.ToString();
            }

            return numberTexts[value] ??= value.ToString();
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
