using System.Collections.Generic;
using Toypocalypse.Core;
using UnityEngine;

namespace Toypocalypse.Enemies
{
    public enum EnemyRole : byte
    {
        Standard = 0,
        Fast = 1,
        Tough = 2,
        Ranged = 3,
        MiniBoss = 4,
        Boss = 5,
    }

    /// <summary>
    /// A Glitch monster. Values are the GDD start values for Story at tier 0, in runtime units
    /// (meters, m/s, seconds). Tiers, elites and difficulty are applied by the simulation.
    /// Normal enemies and elites live in the horde arrays; mini-bosses and bosses become their own objects.
    /// </summary>
    [CreateAssetMenu(menuName = "Toypocalypse/Content/Enemy", fileName = "Enemy")]
    public sealed class EnemyDefinition : ContentDefinition
    {
        [SerializeField] private EnemyRole role;

        [Header("Combat")]
        [SerializeField, Min(1f)] private float health = 40f;
        [SerializeField, Min(0f), Tooltip("Damage per hit.")] private float damage = 10f;
        [SerializeField, Min(0.05f), Tooltip("Seconds between attacks.")] private float attackInterval = 1f;
        [SerializeField, Min(0f), Tooltip("Meters. 0 = melee contact.")] private float attackRange;
        [SerializeField, Min(0f), Tooltip("Armor of the enemy.")] private float armor;

        [Header("Movement")]
        [SerializeField, Min(0f), Tooltip("m/s. Players move at 3.5 m/s.")] private float moveSpeed = 3f;
        [SerializeField, Min(0.05f), Tooltip("Collision radius in meters.")] private float radius = 0.35f;
        [SerializeField, Tooltip("Flies over structures (e.g. 8-Bit Ghost).")] private bool ignoresStructures;

        [Header("Presentation (instanced rendering)")]
        [SerializeField] private Mesh mesh;
        [SerializeField, Tooltip("Must have GPU instancing enabled.")] private Material material;
        [SerializeField, Min(0.01f)] private float visualScale = 1f;
        [SerializeField, Tooltip("Spawned when the enemy dies (stuffing, confetti ...).")]
        private EffectDefinition deathEffect;
        [SerializeField, Tooltip("Tint the death effect takes on (by its tint strength); usually the body color.")]
        private Color effectColor = Color.white;

        public EnemyRole Role => role;
        public float Health => health;
        public float Damage => damage;
        public float AttackInterval => attackInterval;
        public float AttackRange => attackRange;
        public float Armor => armor;
        public float MoveSpeed => moveSpeed;
        public float Radius => radius;
        public bool IgnoresStructures => ignoresStructures;
        public Mesh Mesh => mesh;
        public Material Material => material;
        public float VisualScale => visualScale;
        public EffectDefinition DeathEffect => deathEffect;
        public Color EffectColor => effectColor;

        /// <summary>True for enemies simulated in the horde arrays (normal enemies and their elite variants).</summary>
        public bool IsHordeEnemy => role <= EnemyRole.Ranged;

        public override void CollectValidationErrors(List<string> errors)
        {
            base.CollectValidationErrors(errors);

            if (IsHordeEnemy && (mesh == null || material == null))
            {
                errors.Add("Horde enemies need a mesh and a material for instanced rendering.");
            }

            if (material != null && !material.enableInstancing)
            {
                errors.Add($"Material '{material.name}' must have GPU instancing enabled.");
            }

            if (deathEffect != null)
            {
                deathEffect.CollectValidationErrors(errors);
            }

            if (role == EnemyRole.Ranged && attackRange <= 0f)
            {
                errors.Add("Ranged enemies need an attack range.");
            }
        }
    }
}
