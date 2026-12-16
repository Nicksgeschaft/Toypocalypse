using UnityEngine;

namespace Toypocalypse.Player
{
    /// <summary>Look of the flash on a player's body when they take damage.</summary>
    public struct HurtFlashSettings
    {
        public Color Color;
        public float Strength;
        public float Duration;
    }

    /// <summary>
    /// Watches one avatar's replicated health and flashes its body red when it drops. Works the same on host and
    /// clients because it only reads the health NetworkVariable. Tick returns the damage seen this frame, so the
    /// caller can show a number or shake the camera. Uses a MaterialPropertyBlock only while flashing.
    /// </summary>
    public sealed class PlayerHurtFeedback
    {
        // Health changes smaller than this are rounding noise from replication, not hits.
        private const float MinimumDrop = 0.01f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private readonly PlayerAvatar avatar;
        private readonly HurtFlashSettings settings;
        private readonly Renderer[] renderers;
        private readonly Color[] baseColors;
        private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        private float lastHealth;
        private float flash;
        private bool blockApplied;

        public PlayerHurtFeedback(PlayerAvatar avatar, HurtFlashSettings settings)
        {
            this.avatar = avatar;
            this.settings = settings;
            Transform root = avatar.VisualRoot != null ? avatar.VisualRoot : avatar.transform;
            renderers = root.GetComponentsInChildren<Renderer>(true);
            baseColors = new Color[renderers.Length];
            for (int i = 0; i < renderers.Length; i++)
            {
                Material material = renderers[i].sharedMaterial;
                baseColors[i] = material != null && material.HasProperty(BaseColorId) ? material.GetColor(BaseColorId) : Color.white;
            }

            lastHealth = avatar.Health.Value;
        }

        public PlayerAvatar Avatar => avatar;

        /// <summary>Current flash strength 0..1 (for tests).</summary>
        public float Flash => flash;

        /// <summary>Updates the flash; returns the health lost since the last call (0 if none).</summary>
        public float Tick(float deltaTime)
        {
            if (avatar == null)
            {
                return 0f;
            }

            float health = avatar.Health.Value;
            float lost = lastHealth - health;
            lastHealth = health;
            if (lost > MinimumDrop)
            {
                flash = 1f;
            }
            else
            {
                lost = 0f;
            }

            if (flash > 0f)
            {
                Apply(settings.Strength * flash);
                flash = Mathf.Max(0f, flash - deltaTime / Mathf.Max(0.01f, settings.Duration));
            }
            else if (blockApplied)
            {
                Clear();
            }

            return lost;
        }

        /// <summary>Restores the normal look (end of run).</summary>
        public void Clear()
        {
            flash = 0f;
            blockApplied = false;
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null)
                {
                    renderers[i].SetPropertyBlock(null);
                }
            }
        }

        private void Apply(float strength)
        {
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null)
                {
                    continue;
                }

                block.SetColor(BaseColorId, Color.Lerp(baseColors[i], settings.Color, strength));
                renderers[i].SetPropertyBlock(block);
            }

            blockApplied = true;
        }
    }
}
