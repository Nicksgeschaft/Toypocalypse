using System.IO;
using Toypocalypse.Core;
using Toypocalypse.Core.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using static Toypocalypse.Game.Editor.SetupUtility;

namespace Toypocalypse.Game.Editor
{
    /// <summary>
    /// One-click project setup: config assets, difficulties, M1 content, materials, player prefab, UI panel
    /// settings, the Boot and Kid's Room scenes and the build scene list. Safe to run again: existing assets and
    /// scenes are kept, only missing references are filled in.
    /// </summary>
    public static class ProjectSetup
    {
        public const string BootScenePath = "Assets/_Project/Scenes/Boot.unity";

        private const string ObsoleteRunScenePath = "Assets/_Project/Scenes/Run.unity";
        private const string ConfigFolder = "Assets/_Project/Data/Config";
        private const string DifficultyFolder = "Assets/_Project/Data/Difficulties";
        private const string ControlsPath = "Assets/_Project/Input/ToypocalypseControls.inputactions";
        private const string ThemePath = "Assets/_Project/Settings/UI/ToypocalypseTheme.tss";
        private const string PanelSettingsPath = "Assets/_Project/Settings/UI/PanelSettings.asset";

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
            var story = AssetDatabase.LoadAssetAtPath<DifficultyDefinition>(DifficultyFolder + "/Story.asset");

            var controls = AssetDatabase.LoadAssetAtPath<InputActionAsset>(ControlsPath);
            if (controls == null)
            {
                Debug.LogError($"Project setup: controls not found at {ControlsPath}.");
            }

            ContentSetup.Result content = ContentSetup.Create();
            RunPresentationConfig presentation = CreatePresentation(content.OrbMaterial);
            PanelSettings panel = CreatePanelSettings();
            GameObject playerPrefab = PlayerPrefabSetup.CreateIfMissing();

            var gameConfig = LoadOrCreate<GameConfig>(ConfigFolder + "/GameConfig.asset");
            gameConfig.EditorSetup(
                gameConfig.ContentDatabase != null ? gameConfig.ContentDatabase : database,
                gameConfig.Balance != null ? gameConfig.Balance : balance,
                gameConfig.Controls != null ? gameConfig.Controls : controls,
                gameConfig.Presentation != null ? gameConfig.Presentation : presentation,
                gameConfig.PanelSettings != null ? gameConfig.PanelSettings : panel,
                gameConfig.PlayerPrefab != null ? gameConfig.PlayerPrefab : playerPrefab,
                gameConfig.StartLevel != null ? gameConfig.StartLevel : content.KidsRoom,
                gameConfig.StartCharacter != null ? gameConfig.StartCharacter : content.Rivet,
                gameConfig.StartDifficulty != null ? gameConfig.StartDifficulty : story);
            EditorUtility.SetDirty(gameConfig);

            AssetDatabase.SaveAssets();
            ContentTools.RebuildDatabase();

            LevelSetup.CreateKidsRoomIfMissing(content.KidsRoom, content.KidsRoomGrid);
            CreateBootSceneIfMissing(gameConfig);

            if (File.Exists(ObsoleteRunScenePath))
            {
                AssetDatabase.DeleteAsset(ObsoleteRunScenePath);
            }

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(BootScenePath, true),
                new EditorBuildSettingsScene(LevelSetup.KidsRoomScenePath, true),
            };

            AssetDatabase.SaveAssets();
            ContentTools.ValidateAll(true);
            PlayModeStartScene.Apply();
            EditorSceneManager.OpenScene(BootScenePath, OpenSceneMode.Single);

            Debug.Log("Project setup done. Press Play: Boot starts a local host session and loads the Kid's Room.");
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

        private static RunPresentationConfig CreatePresentation(Material orbMaterial)
        {
            var presentation = LoadOrCreate<RunPresentationConfig>(ConfigFolder + "/RunPresentation.asset", out bool created);
            if (created || presentation.OrbMesh == null || presentation.OrbMaterial == null)
            {
                presentation.EditorSetOrb(BuiltinMesh(PrimitiveType.Cube), orbMaterial);
                EditorUtility.SetDirty(presentation);
            }

            return presentation;
        }

        private static PanelSettings CreatePanelSettings()
        {
            var panel = LoadOrCreate<PanelSettings>(PanelSettingsPath, out bool created);
            if (created)
            {
                panel.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(ThemePath);
                panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
                panel.referenceResolution = new Vector2Int(1920, 1080);
                panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
                panel.match = 0.5f;
                EditorUtility.SetDirty(panel);
            }

            if (panel.themeStyleSheet == null)
            {
                Debug.LogWarning($"Project setup: UI theme not found at {ThemePath}; UI controls are unstyled.");
            }

            return panel;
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
