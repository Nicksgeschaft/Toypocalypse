using System.IO;
using Toypocalypse.Core;
using Toypocalypse.Core.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Toypocalypse.Game.Editor
{
    /// <summary>
    /// One-click project setup: creates the config assets, the difficulties, the Boot and Run scenes
    /// and the build scene list. Safe to run again; existing assets and scenes are kept.
    /// </summary>
    public static class ProjectSetup
    {
        public const string BootScenePath = "Assets/_Project/Scenes/Boot.unity";
        public const string RunScenePath = "Assets/_Project/Scenes/Run.unity";

        private const string ConfigFolder = "Assets/_Project/Data/Config";
        private const string DifficultyFolder = "Assets/_Project/Data/Difficulties";
        private const string ControlsPath = "Assets/_Project/Input/ToypocalypseControls.inputactions";

        [MenuItem("Toypocalypse/Setup/Set Up Project")]
        public static void SetUpProjectMenu()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                SetUpProject();
            }
        }

        /// <summary>Creates everything that is missing. No dialogs, so it also runs in batch mode.</summary>
        public static void SetUpProject()
        {
            EnsureFolder(ConfigFolder);
            EnsureFolder(DifficultyFolder);
            EnsureFolder(Path.GetDirectoryName(BootScenePath).Replace('\\', '/'));

            var balance = LoadOrCreate<BalanceConfig>(ConfigFolder + "/BalanceConfig.asset");
            var database = LoadOrCreate<ContentDatabase>(ConfigFolder + "/ContentDatabase.asset");

            CreateDifficulty("Story", "difficulty.story", 0, 1f, 1f, 1f, 1f);
            CreateDifficulty("Hard", "difficulty.hard", 1, 3f, 2f, 1.5f, 1.5f);
            CreateDifficulty("Extreme", "difficulty.extreme", 2, 7f, 3f, 2f, 2.25f);

            var controls = AssetDatabase.LoadAssetAtPath<InputActionAsset>(ControlsPath);
            if (controls == null)
            {
                Debug.LogError($"Project setup: controls not found at {ControlsPath}.");
            }

            var gameConfig = LoadOrCreate<GameConfig>(ConfigFolder + "/GameConfig.asset");
            if (gameConfig.ContentDatabase == null || gameConfig.Balance == null || gameConfig.Controls == null)
            {
                gameConfig.EditorSetup(database, balance, controls, Path.GetFileNameWithoutExtension(RunScenePath));
                EditorUtility.SetDirty(gameConfig);
            }

            AssetDatabase.SaveAssets();
            ContentTools.RebuildDatabase();

            CreateBootSceneIfMissing(gameConfig);
            CreateRunSceneIfMissing();

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(BootScenePath, true),
                new EditorBuildSettingsScene(RunScenePath, true),
            };

            PlayModeStartScene.Apply();
            EditorSceneManager.OpenScene(BootScenePath, OpenSceneMode.Single);

            Debug.Log("Project setup done. Press Play: Boot starts a local host session and loads the Run scene.");
        }

        private static void CreateDifficulty(string assetName, string id, int order, float health, float attack, float ability, float gold)
        {
            string path = $"{DifficultyFolder}/{assetName}.asset";
            if (AssetDatabase.LoadAssetAtPath<DifficultyDefinition>(path) != null)
            {
                return;
            }

            var difficulty = ScriptableObject.CreateInstance<DifficultyDefinition>();
            difficulty.EditorSetIdentity(id, assetName);
            difficulty.EditorSetup(order, health, attack, ability, gold);
            AssetDatabase.CreateAsset(difficulty, path);
        }

        private static void CreateBootSceneIfMissing(GameConfig gameConfig)
        {
            if (File.Exists(BootScenePath))
            {
                return;
            }

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var bootstrapObject = new GameObject("GameBootstrap");
            var bootstrap = bootstrapObject.AddComponent<GameBootstrap>();
            bootstrap.EditorSetConfig(gameConfig);
            EditorSceneManager.SaveScene(scene, BootScenePath);
        }

        private static void CreateRunSceneIfMissing()
        {
            if (File.Exists(RunScenePath))
            {
                return;
            }

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Placeholder camera at the GDD angle (about 55 degrees from above); replaced by the player camera rig in M1.
            var cameraObject = new GameObject("Main Camera") { tag = "MainCamera" };
            var camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.16f, 0.14f, 0.2f);
            cameraObject.transform.SetPositionAndRotation(new Vector3(0f, 14f, -10f), Quaternion.Euler(55f, 0f, 0f));

            var lightObject = new GameObject("Directional Light");
            var light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.2f;
            lightObject.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            EditorSceneManager.SaveScene(scene, RunScenePath);
        }

        private static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null)
            {
                return asset;
            }

            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }

    /// <summary>
    /// Makes Play always start from the Boot scene, so the composition root runs no matter which scene is open.
    /// </summary>
    [InitializeOnLoad]
    public static class PlayModeStartScene
    {
        static PlayModeStartScene()
        {
            EditorApplication.delayCall += Apply;
        }

        public static void Apply()
        {
            var bootScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(ProjectSetup.BootScenePath);
            if (bootScene != null && EditorSceneManager.playModeStartScene != bootScene)
            {
                EditorSceneManager.playModeStartScene = bootScene;
            }
        }
    }
}
