using System.Collections.Generic;
using Toypocalypse.Core;
using Toypocalypse.Enemies;
using UnityEngine;

namespace Toypocalypse.Game
{
    /// <summary>One of the four levels (Kid's Room, Backyard, Attic, Living Room).</summary>
    [CreateAssetMenu(menuName = "Toypocalypse/Content/Level", fileName = "Level")]
    public sealed class LevelDefinition : ContentDefinition
    {
        [SerializeField, Min(0), Tooltip("Position in the fixed level order, 0 = first.")]
        private int order;

        [SerializeField, Tooltip("Scene name as listed in the build settings.")]
        private string sceneName;

        [SerializeField] private ObstacleGrid obstacleGrid;
        [SerializeField] private WaveTable waveTable;
        [SerializeField] private EnemyDefinition boss;

        [Header("Spawning (meters)")]
        [SerializeField, Min(1f), Tooltip("Enemies spawn at least this far from every player (just outside the view).")]
        private float spawnRingMin = 14f;

        [SerializeField, Min(1f)] private float spawnRingMax = 18f;

        [SerializeField, Min(1f), Tooltip("Enemies farther than this from every player are recycled.")]
        private float recycleDistance = 30f;

        public int Order => order;
        public string SceneName => sceneName;
        public ObstacleGrid ObstacleGrid => obstacleGrid;
        public WaveTable WaveTable => waveTable;
        public EnemyDefinition Boss => boss;
        public float SpawnRingMin => spawnRingMin;
        public float SpawnRingMax => spawnRingMax;
        public float RecycleDistance => recycleDistance;

        public override void CollectValidationErrors(List<string> errors)
        {
            base.CollectValidationErrors(errors);

            if (string.IsNullOrEmpty(sceneName))
            {
                errors.Add("Scene name is empty.");
            }

            if (obstacleGrid == null)
            {
                errors.Add("Obstacle grid is missing.");
            }
            else if (!obstacleGrid.IsBaked)
            {
                errors.Add($"Obstacle grid '{obstacleGrid.name}' is not baked.");
            }

            if (waveTable == null)
            {
                errors.Add("Wave table is missing.");
            }

            if (spawnRingMax < spawnRingMin)
            {
                errors.Add("Spawn ring max is smaller than min.");
            }

            if (recycleDistance <= spawnRingMax)
            {
                errors.Add("Recycle distance must be larger than the spawn ring, or new enemies are recycled at once.");
            }
        }
    }
}
