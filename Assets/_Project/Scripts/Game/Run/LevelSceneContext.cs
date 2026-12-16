using UnityEngine;

namespace Toypocalypse.Game
{
    /// <summary>
    /// Root of a level scene: which level it is, the camera, where players start, and the obstacle volumes
    /// that are baked into the level's obstacle grid.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LevelSceneContext : MonoBehaviour
    {
        [SerializeField] private LevelDefinition level;
        [SerializeField] private Camera viewCamera;
        [SerializeField] private Transform playerSpawn;
        [SerializeField, Tooltip("Parent of all ObstacleVolume objects.")] private Transform obstacleRoot;

        public LevelDefinition Level => level;
        public Camera ViewCamera => viewCamera;
        public Transform PlayerSpawn => playerSpawn;
        public Transform ObstacleRoot => obstacleRoot;

#if UNITY_EDITOR
        public void EditorSetup(LevelDefinition levelDefinition, Camera camera, Transform spawn, Transform obstacles)
        {
            level = levelDefinition;
            viewCamera = camera;
            playerSpawn = spawn;
            obstacleRoot = obstacles;
        }
#endif
    }
}
