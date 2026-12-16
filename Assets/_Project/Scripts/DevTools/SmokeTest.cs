using System;
using System.Globalization;
using Toypocalypse.Game;
using UnityEngine;

namespace Toypocalypse.DevTools
{
    /// <summary>
    /// Automatic run check for development builds.
    ///   -smoketest [seconds]          play a run for that long (default 30) with auto-picked level-ups
    ///   -smoketest-stress [enemies]   keep that many enemies alive (default 1000) to measure performance
    ///   -smoketest-screenshot [path]  save a screenshot at the end
    ///   -smoketest-skip [seconds]     jump ahead in the run first, to measure the late game
    /// The player is invulnerable during the test. Exit code 0 if the run started, enemies died, the team leveled
    /// up (not required in stress mode, where damage spreads over the crowd) and no error was logged; 1 otherwise. Frame and tick times are written to the log.
    /// </summary>
    public sealed class SmokeTest : MonoBehaviour
    {
        private const string Argument = "-smoketest";
        private const string StressArgument = "-smoketest-stress";
        private const string ScreenshotArgument = "-smoketest-screenshot";
        private const string SkipArgument = "-smoketest-skip";
        private const float SpikeLogFrameMs = 50f;
        private const float SpikeWarmupSeconds = 2f;
        private const int MaxSpikeLogs = 25;
        private const float DefaultSeconds = 30f;
        private const int DefaultStressEnemies = 1000;
        private const float StartTimeoutSeconds = 60f;
        private const int MaxFrameSamples = 400000;
        private const int StressSpawnBatch = 200;

        private readonly float[] frameSamples = new float[MaxFrameSamples];
        private GameBootstrap bootstrap;
        private RunDirector run;
        private float duration = DefaultSeconds;
        private int stressEnemies;
        private string screenshotPath;
        private float skipSeconds;
        private int spikeLogs;
        private int seenTickSpikes;
        private RunPhase lastPhase;
        private FrameProbe probe;
        private int gcRunsAtStart;
        private long allocatedBytes;
        private int allocatedFrames;
        private int allocatingFrames;
        private float runStartedAt = -1f;
        private int frameCount;
        private int errorCount;
        private string firstError;
        private float tickSum;
        private float tickMax;
        private int tickSamples;
        private int peakEnemies;
        private int finishFrames = -1;
        private bool passed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            string[] args = Environment.GetCommandLineArgs();
            if (Array.IndexOf(args, Argument) < 0)
            {
                return;
            }

            var host = new GameObject("SmokeTest");
            DontDestroyOnLoad(host);
            var test = host.AddComponent<SmokeTest>();
            test.duration = ReadFloat(args, Argument, DefaultSeconds);
            if (Array.IndexOf(args, StressArgument) >= 0)
            {
                test.stressEnemies = (int)ReadFloat(args, StressArgument, DefaultStressEnemies);
            }

            test.screenshotPath = ReadString(args, ScreenshotArgument);
            test.skipSeconds = Array.IndexOf(args, SkipArgument) >= 0 ? ReadFloat(args, SkipArgument, 0f) : 0f;
        }

        private void OnEnable()
        {
            Application.logMessageReceived += OnLog;
            probe = new FrameProbe();
            Debug.Log("[SmokeTest] started");
        }

        private void OnDisable()
        {
            Application.logMessageReceived -= OnLog;
            probe?.Dispose();
            probe = null;
        }

        private void OnLog(string condition, string stackTrace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            {
                errorCount++;
                firstError ??= condition;
            }
        }

        private void Update()
        {
            if (finishFrames >= 0)
            {
                // Give the screenshot a frame to be written, then quit.
                if (finishFrames-- == 0)
                {
                    Application.Quit(passed ? 0 : 1);
                }

                return;
            }

            if (run == null)
            {
                WaitForRun();
                return;
            }

            float elapsed = Time.realtimeSinceStartup - runStartedAt;
            if (frameCount < MaxFrameSamples)
            {
                frameSamples[frameCount++] = Time.unscaledDeltaTime * 1000f;
            }

            RunMetrics metrics = run.Metrics;
            if (run.Phase != lastPhase)
            {
                if (run.Phase == RunPhase.LevelUp)
                {
                    Debug.Log($"[SmokeTest] level-up at run time {run.RunTime:0.0} s, opening took {metrics.LevelUpOpenMs:0.0} ms");
                }

                lastPhase = run.Phase;
            }

            float frameMs = Time.unscaledDeltaTime * 1000f;
            if (frameMs > SpikeLogFrameMs && spikeLogs < MaxSpikeLogs)
            {
                spikeLogs++;
                string phase = elapsed > SpikeWarmupSeconds ? string.Empty : " (warm-up)";
                Debug.Log($"[SmokeTest] frame spike{phase} {frameMs:0.0} ms at run time {run.RunTime:0.0} s, {metrics.Enemies} enemies | {probe.Describe()}");
            }

            if (elapsed > SpikeWarmupSeconds)
            {
                long allocated = probe.LastAllocatedBytes;
                allocatedBytes += allocated;
                allocatedFrames++;
                if (allocated > 0)
                {
                    allocatingFrames++;
                }
            }

            probe.Tick();

            if (metrics.TickSpikes != seenTickSpikes)
            {
                if (spikeLogs < MaxSpikeLogs)
                {
                    spikeLogs++;
                    Debug.Log($"[SmokeTest] tick spike {metrics.LastSpikeMs:0.0} ms at run time {metrics.LastSpikeRunTime:0.0} s ({metrics.TickSpikes - seenTickSpikes} new), {metrics.Enemies} enemies");
                }

                seenTickSpikes = metrics.TickSpikes;
            }

            if (metrics.TickMs > 0f)
            {
                tickSum += metrics.TickMs;
                tickMax = Mathf.Max(tickMax, metrics.TickMs);
                tickSamples++;
            }

            peakEnemies = Mathf.Max(peakEnemies, metrics.Enemies);

            if (stressEnemies > 0 && metrics.Enemies < stressEnemies)
            {
                run.CheatSpawnEnemies(Mathf.Min(StressSpawnBatch, stressEnemies - metrics.Enemies));
            }

            if (elapsed >= duration)
            {
                Finish();
            }
        }

        private void WaitForRun()
        {
            if (bootstrap == null)
            {
                bootstrap = DevToolsLocator.FindBootstrap(gameObject);
            }

            if (bootstrap != null && bootstrap.CurrentRun != null)
            {
                run = bootstrap.CurrentRun;
                run.AutoChooseLevelUps = true;
                run.CheatInvulnerable = true;
                if (skipSeconds > 0f)
                {
                    run.CheatSkipTime(skipSeconds);
                }

                runStartedAt = Time.realtimeSinceStartup;
                gcRunsAtStart = GC.CollectionCount(0);
                Debug.Log($"[SmokeTest] run found, playing {duration:0} s{(stressEnemies > 0 ? $" with {stressEnemies} enemies" : string.Empty)}");
                return;
            }

            if (Time.realtimeSinceStartup > StartTimeoutSeconds)
            {
                Report(false, "the run did not start in time");
            }
        }

        private void Finish()
        {
            Array.Sort(frameSamples, 0, frameCount);
            float average = 0f;
            for (int i = 0; i < frameCount; i++)
            {
                average += frameSamples[i];
            }

            average /= Mathf.Max(1, frameCount);
            float p95 = frameCount > 0 ? frameSamples[Mathf.Min(frameCount - 1, (int)(frameCount * 0.95f))] : 0f;
            float worst = frameCount > 0 ? frameSamples[frameCount - 1] : 0f;
            RunMetrics m = run.Metrics;

            Debug.Log(string.Format(CultureInfo.InvariantCulture,
                "[SmokeTest] memory: {0} GC runs, {1:0.0} KB allocated per frame on average, {2} of {3} frames allocate",
                GC.CollectionCount(0) - gcRunsAtStart, allocatedBytes / 1024.0 / Mathf.Max(1, allocatedFrames), allocatingFrames, allocatedFrames));
            Debug.Log(string.Format(CultureInfo.InvariantCulture,
                "[SmokeTest] ticks: {0} slower than 16.7 ms, worst raw tick {1:0.0} ms at run time {2:0.0} s",
                m.TickSpikes, m.WorstTickMs, m.WorstTickRunTime));
            Debug.Log(string.Format(CultureInfo.InvariantCulture,
                "[SmokeTest] metrics: frames {0}, frame avg {1:0.00} ms ({2:0} FPS), p95 {3:0.00} ms, worst {4:0.00} ms, " +
                "tick avg {5:0.00} ms, tick max {6:0.00} ms, enemies now {7}, peak {8}, kills {9}, level {10}, projectiles {11}, orbs {12}, phase {13}",
                frameCount, average, 1000f / Mathf.Max(0.01f, average), p95, worst,
                tickSamples > 0 ? tickSum / tickSamples : 0f, tickMax, m.Enemies, peakEnemies, run.Kills, run.Level, m.Projectiles, m.Orbs, run.Phase));

            if (errorCount > 0)
            {
                Report(false, $"{errorCount} error(s) logged, first: {firstError}");
            }
            else if (run.Kills == 0)
            {
                Report(false, "no enemy died");
            }
            else if (stressEnemies <= 0 && run.Level < 2)
            {
                Report(false, "the team never leveled up");
            }
            else if (stressEnemies > 0 && peakEnemies < stressEnemies * 0.9f)
            {
                Report(false, $"only {peakEnemies} of {stressEnemies} enemies were reached");
            }
            else
            {
                Report(true, "run played, enemies died, levels gained, no errors");
            }
        }

        private void Report(bool success, string reason)
        {
            passed = success;
            Debug.Log($"[SmokeTest] {(success ? "PASSED" : "FAILED")}: {reason}");
            if (!string.IsNullOrEmpty(screenshotPath))
            {
                ScreenCapture.CaptureScreenshot(screenshotPath);
            }

            finishFrames = 3;
        }

        private static float ReadFloat(string[] args, string name, float fallback)
        {
            int index = Array.IndexOf(args, name);
            if (index >= 0 && index + 1 < args.Length
                && float.TryParse(args[index + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out float value))
            {
                return value;
            }

            return fallback;
        }

        private static string ReadString(string[] args, string name)
        {
            int index = Array.IndexOf(args, name);
            return index >= 0 && index + 1 < args.Length && !args[index + 1].StartsWith("-", StringComparison.Ordinal) ? args[index + 1] : null;
        }
    }
}
