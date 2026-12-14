using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Toypocalypse.Game.Editor
{
    /// <summary>
    /// Builds the Windows player. From the menu, or from the command line:
    /// Unity.exe -batchmode -quit -projectPath . -buildTarget Win64
    ///   -executeMethod Toypocalypse.Game.Editor.BuildTool.BuildWindowsFromCommandLine
    /// Development builds include DevTools (cheat menu, smoke test).
    /// </summary>
    public static class BuildTool
    {
        public const string OutputPath = "Builds/Windows/Toypocalypse.exe";

        [MenuItem("Toypocalypse/Build/Windows (Development)")]
        public static void BuildWindowsDevelopmentMenu()
        {
            Build(development: true);
        }

        [MenuItem("Toypocalypse/Build/Windows (Release)")]
        public static void BuildWindowsReleaseMenu()
        {
            Build(development: false);
        }

        /// <summary>Command line entry: sets up the project, builds, and exits with 0 on success, 1 on failure.</summary>
        public static void BuildWindowsFromCommandLine()
        {
            bool success;
            try
            {
                ProjectSetup.SetUpProject();
                bool release = Environment.GetCommandLineArgs().Contains("-release");
                success = Build(development: !release);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                success = false;
            }

            EditorApplication.Exit(success ? 0 : 1);
        }

        private static bool Build(bool development)
        {
            string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0)
            {
                Debug.LogError("Build: no scenes in the build settings. Run 'Toypocalypse/Setup/Set Up Project' first.");
                return false;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(OutputPath));

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = OutputPath,
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = development ? BuildOptions.Development : BuildOptions.None,
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;

            if (summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"Build succeeded: {OutputPath} ({summary.totalSize / (1024 * 1024)} MB, {summary.totalTime.TotalSeconds:F0} s).");
                return true;
            }

            Debug.LogError($"Build failed: {summary.result}, {summary.totalErrors} error(s).");
            return false;
        }
    }
}
