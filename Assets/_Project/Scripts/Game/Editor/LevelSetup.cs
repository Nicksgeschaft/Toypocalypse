using System.IO;
using Toypocalypse.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using static Toypocalypse.Game.Editor.SetupUtility;

namespace Toypocalypse.Game.Editor
{
    /// <summary>
    /// Builds the graybox Kid's Room scene (120 x 120 m, furniture as obstacles) and bakes obstacle grids
    /// from ObstacleVolume renderers. The bake also runs from the menu for hand-edited levels.
    /// </summary>
    public static class LevelSetup
    {
        public const string KidsRoomSceneName = "KidsRoom";
        public const string KidsRoomScenePath = "Assets/_Project/Scenes/KidsRoom.unity";

        private const float RoomSize = 120f;
        private const float WallThickness = 1f;
        private const float WallHeight = 4f;

        private struct Furniture
        {
            public string Name;
            public Vector3 Center;
            public Vector3 Size;
            public Color Color;

            public Furniture(string name, float x, float z, float width, float depth, float height, Color color)
            {
                Name = name;
                Center = new Vector3(x, height * 0.5f, z);
                Size = new Vector3(width, height, depth);
                Color = color;
            }
        }

        private static readonly Furniture[] KidsRoomFurniture =
        {
            new Furniture("Bed", -40f, 35f, 14f, 22f, 3f, new Color(0.35f, 0.5f, 0.85f)),
            new Furniture("Pillow", -40f, 44f, 10f, 3f, 3.8f, new Color(0.95f, 0.95f, 0.9f)),
            new Furniture("Wardrobe", 45f, 52f, 14f, 5f, 8f, new Color(0.55f, 0.36f, 0.22f)),
            new Furniture("Desk", 40f, -35f, 10f, 6f, 3.5f, new Color(0.75f, 0.58f, 0.38f)),
            new Furniture("Chair", 40f, -29f, 3f, 3f, 2f, new Color(0.85f, 0.3f, 0.3f)),
            new Furniture("ToyBox", -35f, -40f, 7f, 4.5f, 2.5f, new Color(0.9f, 0.35f, 0.3f)),
            new Furniture("Bookshelf", -56f, 0f, 3f, 16f, 6f, new Color(0.5f, 0.34f, 0.22f)),
            new Furniture("BlockTowerA", 15f, 18f, 2f, 2f, 4f, new Color(0.95f, 0.8f, 0.2f)),
            new Furniture("BlockTowerB", -18f, 12f, 2f, 2f, 3f, new Color(0.3f, 0.75f, 0.4f)),
            new Furniture("BlockTowerC", 20f, -15f, 3f, 3f, 2.5f, new Color(0.3f, 0.55f, 0.95f)),
            new Furniture("BlockTowerD", -12f, -20f, 2f, 2f, 5f, new Color(0.9f, 0.45f, 0.75f)),
            new Furniture("BrickWall", 8f, 30f, 10f, 1f, 1.5f, new Color(0.95f, 0.25f, 0.25f)),
            new Furniture("BrickWallB", -28f, -10f, 1f, 9f, 1.5f, new Color(0.25f, 0.45f, 0.95f)),
            new Furniture("Drum", 28f, 8f, 3f, 3f, 2f, new Color(0.9f, 0.85f, 0.75f)),
            new Furniture("Teddy", 0f, -42f, 4f, 3f, 4.5f, new Color(0.7f, 0.5f, 0.3f)),
        };

        /// <summary>Creates the Kid's Room scene if it does not exist and bakes its grid. Returns the scene path.</summary>
        public static void CreateKidsRoomIfMissing(LevelDefinition level, ObstacleGrid grid)
        {
            if (File.Exists(KidsRoomScenePath))
            {
                if (!grid.IsBaked)
                {
                    Scene existing = EditorSceneManager.OpenScene(KidsRoomScenePath, OpenSceneMode.Single);
                    BakeScene(existing);
                }

                return;
            }

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            string materials = ContentSetup.MaterialRoot + "/Level";
            EnsureFolder(materials);

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.52f, 0.6f);

            var root = new GameObject("KidsRoom");
            var context = root.AddComponent<LevelSceneContext>();

            var cameraObject = new GameObject("Main Camera") { tag = "MainCamera" };
            cameraObject.transform.SetParent(root.transform, false);
            var camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.12f, 0.1f, 0.16f);
            camera.nearClipPlane = 0.3f;
            camera.farClipPlane = 200f;
            cameraObject.transform.SetPositionAndRotation(new Vector3(0f, 20f, -14f), Quaternion.Euler(55f, 0f, 0f));

            var lightObject = new GameObject("Sun");
            lightObject.transform.SetParent(root.transform, false);
            var light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.15f;
            light.color = new Color(1f, 0.96f, 0.9f);
            light.shadows = LightShadows.Soft;
            lightObject.transform.rotation = Quaternion.Euler(52f, -35f, 0f);

            var spawn = new GameObject("PlayerSpawn");
            spawn.transform.SetParent(root.transform, false);

            Primitive(PrimitiveType.Cube, "Floor", root.transform, new Vector3(0f, -0.1f, 0f), new Vector3(RoomSize, 0.2f, RoomSize),
                LitMaterial(materials + "/Carpet.mat", new Color(0.78f, 0.66f, 0.52f), 0.05f));
            Primitive(PrimitiveType.Cylinder, "Rug", root.transform, new Vector3(0f, 0.01f, 0f), new Vector3(18f, 0.01f, 18f),
                LitMaterial(materials + "/Rug.mat", new Color(0.55f, 0.75f, 0.85f), 0.05f));

            var obstacles = new GameObject("Obstacles");
            obstacles.transform.SetParent(root.transform, false);

            Material wall = LitMaterial(materials + "/Wall.mat", new Color(0.92f, 0.86f, 0.75f));
            float half = RoomSize * 0.5f - WallThickness * 0.5f;
            AddObstacle(obstacles.transform, "WallNorth", new Vector3(0f, WallHeight * 0.5f, half), new Vector3(RoomSize, WallHeight, WallThickness), wall, CellFlags.Barrier);
            AddObstacle(obstacles.transform, "WallSouth", new Vector3(0f, WallHeight * 0.5f, -half), new Vector3(RoomSize, WallHeight, WallThickness), wall, CellFlags.Barrier);
            AddObstacle(obstacles.transform, "WallEast", new Vector3(half, WallHeight * 0.5f, 0f), new Vector3(WallThickness, WallHeight, RoomSize), wall, CellFlags.Barrier);
            AddObstacle(obstacles.transform, "WallWest", new Vector3(-half, WallHeight * 0.5f, 0f), new Vector3(WallThickness, WallHeight, RoomSize), wall, CellFlags.Barrier);

            foreach (Furniture furniture in KidsRoomFurniture)
            {
                Material material = LitMaterial($"{materials}/{furniture.Name}.mat", furniture.Color);
                AddObstacle(obstacles.transform, furniture.Name, furniture.Center, furniture.Size, material, CellFlags.Structure);
            }

            context.EditorSetup(level, camera, spawn.transform, obstacles.transform);
            EditorSceneManager.SaveScene(scene, KidsRoomScenePath);
            Bake(context);
        }

        [MenuItem("Toypocalypse/Level/Bake Obstacle Grid (Open Scene)")]
        public static void BakeOpenScene()
        {
            BakeScene(SceneManager.GetActiveScene());
        }

        public static void BakeScene(Scene scene)
        {
            LevelSceneContext context = null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                context = root.GetComponentInChildren<LevelSceneContext>(true);
                if (context != null)
                {
                    break;
                }
            }

            Bake(context);
        }

        public static void Bake(LevelSceneContext context)
        {
            if (context == null || context.Level == null || context.Level.ObstacleGrid == null)
            {
                Debug.LogError("Bake: the scene needs a LevelSceneContext with a level that has an obstacle grid.");
                return;
            }

            ObstacleGrid grid = context.Level.ObstacleGrid;
            Vector2 origin = new Vector2(grid.Origin.x, grid.Origin.y);
            float cellSize = grid.CellSize;
            int width = grid.Width;
            int height = grid.Height;
            var cells = new byte[width * height];
            int marked = 0;

            ObstacleVolume[] volumes = context.ObstacleRoot != null
                ? context.ObstacleRoot.GetComponentsInChildren<ObstacleVolume>()
                : context.GetComponentsInChildren<ObstacleVolume>();

            foreach (ObstacleVolume volume in volumes)
            {
                if (!volume.TryGetComponent(out Renderer renderer))
                {
                    continue;
                }

                Bounds bounds = renderer.bounds;
                int minX = Mathf.Max(0, Mathf.FloorToInt((bounds.min.x - origin.x) / cellSize));
                int maxX = Mathf.Min(width - 1, Mathf.FloorToInt((bounds.max.x - origin.x) / cellSize));
                int minY = Mathf.Max(0, Mathf.FloorToInt((bounds.min.z - origin.y) / cellSize));
                int maxY = Mathf.Min(height - 1, Mathf.FloorToInt((bounds.max.z - origin.y) / cellSize));

                for (int y = minY; y <= maxY; y++)
                {
                    for (int x = minX; x <= maxX; x++)
                    {
                        // A cell is blocked when its center lies inside the obstacle.
                        float cx = origin.x + (x + 0.5f) * cellSize;
                        float cz = origin.y + (y + 0.5f) * cellSize;
                        if (cx < bounds.min.x || cx > bounds.max.x || cz < bounds.min.z || cz > bounds.max.z)
                        {
                            continue;
                        }

                        int index = y * width + x;
                        if (cells[index] == 0)
                        {
                            marked++;
                        }

                        cells[index] |= (byte)volume.Kind;
                    }
                }
            }

            grid.EditorSetData(origin, cellSize, width, height, cells);
            EditorUtility.SetDirty(grid);
            AssetDatabase.SaveAssets();
            Debug.Log($"Bake: {grid.name} has {marked} blocked cells of {cells.Length} from {volumes.Length} volumes.");
        }

        private static void AddObstacle(Transform parent, string name, Vector3 center, Vector3 size, Material material, CellFlags kind)
        {
            GameObject obstacle = Primitive(PrimitiveType.Cube, name, parent, center, size, material);
            obstacle.AddComponent<ObstacleVolume>().EditorSetKind(kind);
            obstacle.isStatic = true;
        }
    }
}
