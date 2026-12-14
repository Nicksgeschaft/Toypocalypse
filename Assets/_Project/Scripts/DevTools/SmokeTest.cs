using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Toypocalypse.DevTools
{
    /// <summary>
    /// Automatic start check for development builds. Start the player with "-smoketest":
    /// it waits until the Run scene is loaded, keeps running a few seconds and quits with exit code 0.
    /// Exit code 1 if an error or exception is logged, or if the Run scene does not load in time.
    /// </summary>
    public sealed class SmokeTest : MonoBehaviour
    {
        private const string Argument = "-smoketest";
        private const string RunSceneName = "Run";
        private const float StayInRunSeconds = 5f;
        private const float TimeoutSeconds = 60f;

        private float runSceneLoadedAt = -1f;
        private int errorCount;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), Argument) < 0)
            {
                return;
            }

            var host = new GameObject("SmokeTest");
            DontDestroyOnLoad(host);
            host.AddComponent<SmokeTest>();
        }

        private void OnEnable()
        {
            Application.logMessageReceived += OnLog;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Debug.Log("[SmokeTest] started");
        }

        private void OnDisable()
        {
            Application.logMessageReceived -= OnLog;
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            Debug.Log($"[SmokeTest] scene loaded: {scene.name}");
            if (scene.name == RunSceneName && runSceneLoadedAt < 0f)
            {
                runSceneLoadedAt = Time.realtimeSinceStartup;
            }
        }

        private void OnLog(string condition, string stackTrace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            {
                errorCount++;
            }
        }

        private void Update()
        {
            float now = Time.realtimeSinceStartup;

            if (runSceneLoadedAt >= 0f && now - runSceneLoadedAt >= StayInRunSeconds)
            {
                Finish(errorCount == 0, errorCount == 0 ? "run scene reached, no errors" : $"{errorCount} error(s) logged");
            }
            else if (now >= TimeoutSeconds)
            {
                Finish(false, "run scene not loaded in time");
            }
        }

        private void Finish(bool passed, string reason)
        {
            Debug.Log($"[SmokeTest] {(passed ? "PASSED" : "FAILED")}: {reason}");
            enabled = false;
            Application.Quit(passed ? 0 : 1);
        }
    }
}
