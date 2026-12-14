using UnityEngine;

namespace Toypocalypse.Core
{
    /// <summary>Story, Hard or Extreme with the multipliers from the GDD.</summary>
    [CreateAssetMenu(menuName = "Toypocalypse/Content/Difficulty", fileName = "Difficulty")]
    public sealed class DifficultyDefinition : ContentDefinition
    {
        [SerializeField, Min(0)] private int order;
        [SerializeField, Min(0.01f)] private float enemyHealthMultiplier = 1f;
        [SerializeField, Min(0.01f)] private float enemyAttackDamageMultiplier = 1f;
        [SerializeField, Min(0.01f)] private float enemyAbilityDamageMultiplier = 1f;
        [SerializeField, Min(0.01f)] private float goldMultiplier = 1f;

        /// <summary>Unlock order: 0 = Story, 1 = Hard, 2 = Extreme.</summary>
        public int Order => order;
        public float EnemyHealthMultiplier => enemyHealthMultiplier;
        public float EnemyAttackDamageMultiplier => enemyAttackDamageMultiplier;
        public float EnemyAbilityDamageMultiplier => enemyAbilityDamageMultiplier;
        public float GoldMultiplier => goldMultiplier;

#if UNITY_EDITOR
        public void EditorSetup(int unlockOrder, float health, float attack, float ability, float gold)
        {
            order = unlockOrder;
            enemyHealthMultiplier = health;
            enemyAttackDamageMultiplier = attack;
            enemyAbilityDamageMultiplier = ability;
            goldMultiplier = gold;
        }
#endif
    }
}
