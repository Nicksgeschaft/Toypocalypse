using System;
using System.Collections;
using System.Collections.Generic;
using Toypocalypse.Game;
using Toypocalypse.Player;
using Toypocalypse.Weapons;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Toypocalypse.DevTools
{
    /// <summary>
    /// Scripted play-through for development builds (-scenariotest). Feeds real input events through a virtual
    /// keyboard and checks movement, toggles, the cheat menu, level-ups (by key and by timeout), cheats, taking
    /// damage, victory, defeat and "play again". Every step logs PASS or FAIL; exit code 0 only if all pass and
    /// no error was logged. With -scenariotest-screenshots [folder] it also saves the level-up screen as
    /// levelup.png in that folder.
    /// </summary>
    public sealed class ScenarioTest : MonoBehaviour
    {
        private const string Argument = "-scenariotest";
        private const string ScreenshotArgument = "-scenariotest-screenshots";
        private const float StartTimeoutSeconds = 60f;
        private const string Tag = "[Scenario]";

        // The signature weapon fires at once with a long range, so a fresh run may already have a few kills.
        private const int FreshRunMaxKills = 10;

        private Keyboard keyboard;
        private GameBootstrap bootstrap;
        private int passed;
        private int failed;
        private int errorCount;
        private string firstError;
        private readonly List<string> failures = new List<string>();
        private string screenshotFolder;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), Argument) < 0)
            {
                return;
            }

            var host = new GameObject("ScenarioTest");
            DontDestroyOnLoad(host);
            ScenarioTest test = host.AddComponent<ScenarioTest>();

            string[] args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, ScreenshotArgument);
            if (index >= 0 && index + 1 < args.Length)
            {
                test.screenshotFolder = args[index + 1];
            }
        }

        private void OnEnable()
        {
            Application.logMessageReceived += OnLog;
        }

        private void OnDisable()
        {
            Application.logMessageReceived -= OnLog;
        }

        private void OnLog(string condition, string stackTrace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            {
                errorCount++;
                firstError ??= condition;
            }
        }

        private IEnumerator Start()
        {
            Application.runInBackground = true;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            keyboard = InputSystem.AddDevice<Keyboard>("ScenarioKeyboard");

            float deadline = Time.realtimeSinceStartup + StartTimeoutSeconds;
            while (CurrentRun == null && Time.realtimeSinceStartup < deadline)
            {
                bootstrap ??= DevToolsLocator.FindBootstrap(gameObject);
                yield return null;
            }

            if (!Check("run starts", CurrentRun != null, "no run after 60 s"))
            {
                Finish();
                yield break;
            }

            yield return Wait(0.5f);
            yield return RunScenario();
            Finish();
        }

        private RunDirector CurrentRun => bootstrap != null ? bootstrap.CurrentRun : null;

        private IEnumerator RunScenario()
        {
            RunDirector run = CurrentRun;
            PlayerRunState player = run.LocalPlayer;
            float runDuration = bootstrap.Config.Balance.RunDuration;

            // ---- Start state
            Check("phase is Running", run.Phase == RunPhase.Running, run.Phase.ToString());
            Check("local player exists", player != null, "LocalPlayer is null");
            if (player == null)
            {
                yield break;
            }

            Check("starts with the signature weapon only",
                player.Loadout.Weapons.Count == 1 && player.Loadout.Weapons[0].Definition.TextId == "weapon.nail_volley",
                $"{player.Loadout.Weapons.Count} weapons");
            Check("starts at full health", Mathf.Approximately(player.Health, player.Stats.Final.MaxHealth),
                $"{player.Health} / {player.Stats.Final.MaxHealth}");

            // Quiet arena for the input checks.
            run.SpawnerEnabled = false;
            run.CheatKillAllEnemies();
            run.CheatInvulnerable = true;
            yield return Wait(0.3f);

            // ---- Movement through real input events
            PlayerAvatar avatar = player.Avatar;
            Vector3 start = avatar.transform.position;
            yield return Hold(1f, Key.D);
            Vector3 delta = avatar.transform.position - start;
            float speed = player.Stats.Final.MoveSpeed;
            Check("D moves right at move speed", delta.x > speed * 0.7f && delta.x < speed * 1.3f && Mathf.Abs(delta.z) < 0.3f,
                $"moved {delta.x:0.00} / {delta.z:0.00} m, speed {speed}");

            start = avatar.transform.position;
            yield return Hold(0.5f, Key.W);
            delta = avatar.transform.position - start;
            Check("W moves up", delta.z > speed * 0.3f && Mathf.Abs(delta.x) < 0.3f, $"moved {delta.x:0.00} / {delta.z:0.00} m");

            start = avatar.transform.position;
            yield return Hold(0.5f, Key.W, Key.A);
            delta = avatar.transform.position - start;
            Check("W+A moves diagonally", delta.z > 0.5f && delta.x < -0.5f, $"moved {delta.x:0.00} / {delta.z:0.00} m");
            float diagonal = new Vector2(delta.x, delta.z).magnitude;
            Check("diagonal is not faster", diagonal < speed * 0.5f * 1.2f, $"{diagonal:0.00} m in 0.5 s");

            yield return Wait(0.2f);
            start = avatar.transform.position;
            yield return Wait(0.4f);
            Check("stops without input", (avatar.transform.position - start).magnitude < 0.05f,
                $"drifted {(avatar.transform.position - start).magnitude:0.000} m");

            // ---- Toggles
            bool autoAim = avatar.AutoAim.Value;
            yield return Tap(Key.C);
            Check("C toggles auto-aim", avatar.AutoAim.Value != autoAim, $"still {avatar.AutoAim.Value}");
            yield return Tap(Key.C);
            Check("C toggles auto-aim back", avatar.AutoAim.Value == autoAim, $"now {avatar.AutoAim.Value}");

            yield return Tap(Key.F);
            Check("F turns auto-walk on", avatar.AutoWalk, "auto-walk off");
            start = avatar.transform.position;
            yield return Wait(0.7f);
            Check("auto-walk moves without keys", (avatar.transform.position - start).magnitude > 1f,
                $"moved {(avatar.transform.position - start).magnitude:0.00} m");
            yield return Tap(Key.F);
            Check("F turns auto-walk off", !avatar.AutoWalk, "auto-walk still on");
            yield return Wait(0.2f);
            start = avatar.transform.position;
            yield return Wait(0.3f);
            Check("auto-walk really stopped", (avatar.transform.position - start).magnitude < 0.05f, "still moving");

            // ---- Cheat menu
            CheatMenu menu = FindCheatMenu();
            Check("cheat menu installed", menu != null, "no CheatMenu");
            if (menu != null)
            {
                yield return Tap(Key.F1);
                Check("F1 opens the cheat menu", menu.IsOpen, "closed");
                yield return Tap(Key.F1);
                Check("F1 closes the cheat menu", !menu.IsOpen, "open");
            }

            // ---- Level-up chosen by key
            int levelsBefore = LoadoutLevels(player);
            int teamLevel = run.Level;
            run.CheatAddLevels(1);
            yield return WaitFor(() => run.Phase == RunPhase.LevelUp, 1f);
            Check("level-up opens", run.Phase == RunPhase.LevelUp, run.Phase.ToString());
            Check("level-up offers 3 cards", player.Offers.Count == 3, $"{player.Offers.Count} cards");
            Check("movement locked during level-up", avatar.MovementLocked.Value, "not locked");
            start = avatar.transform.position;
            yield return Hold(0.3f, Key.D);
            Check("no movement during level-up", (avatar.transform.position - start).magnitude < 0.01f, "player moved");
            double frozenTime = run.RunTime;
            yield return Wait(0.3f);
            Check("clock paused during level-up", Math.Abs(run.RunTime - frozenTime) < 0.001, $"{frozenTime:0.000} -> {run.RunTime:0.000}");
            Check("HUD shows the level-up countdown", run.HudState.LevelUpRemaining > 0f, $"{run.HudState.LevelUpRemaining:0.0}");
            if (!string.IsNullOrEmpty(screenshotFolder))
            {
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(screenshotFolder, "levelup.png"));
                yield return Wait(0.2f);
            }

            yield return Tap(Key.Digit1);
            yield return WaitFor(() => run.Phase == RunPhase.Running, 2f);
            Check("key 1 picks a card", run.Phase == RunPhase.Running, run.Phase.ToString());
            Check("picked card is applied", LoadoutLevels(player) == levelsBefore + 1, $"{levelsBefore} -> {LoadoutLevels(player)}");
            Check("team level +1", run.Level == teamLevel + 1, $"{teamLevel} -> {run.Level}");

            double resumeGameStart = run.RunTime;
            float resumeRealStart = Time.unscaledTime;
            yield return Wait(0.25f);
            double resumeGame = run.RunTime - resumeGameStart;
            float resumeReal = Time.unscaledTime - resumeRealStart;
            Check("run speeds up gently after a level-up", resumeGame < resumeReal * 0.6f, $"{resumeGame:0.00} s game time in {resumeReal:0.00} s");
            Check("HUD countdown gone after the level-up", run.HudState.LevelUpRemaining < 0f, $"{run.HudState.LevelUpRemaining:0.0}");
            yield return Wait(1.2f);
            resumeGameStart = run.RunTime;
            resumeRealStart = Time.unscaledTime;
            yield return Wait(0.5f);
            resumeGame = run.RunTime - resumeGameStart;
            resumeReal = Time.unscaledTime - resumeRealStart;
            Check("full speed after resuming", resumeGame > resumeReal * 0.8f && avatar.TimeScale.Value >= 1f, $"{resumeGame:0.00} s game time in {resumeReal:0.00} s, player factor {avatar.TimeScale.Value:0.00}");
            Check("HUD lists the loadout", run.HudState.Weapons.Count == player.Loadout.Weapons.Count && run.HudState.Passives.Count == player.Loadout.Passives.Count,
                $"{run.HudState.Weapons.Count}/{player.Loadout.Weapons.Count} weapons, {run.HudState.Passives.Count}/{player.Loadout.Passives.Count} passives");
            Check("signature weapon comes first in the HUD", run.HudState.Weapons.Count > 0 && run.HudState.Weapons[0].IsSignature, "not first");

            // ---- Several level-ups in a row
            levelsBefore = LoadoutLevels(player);
            teamLevel = run.Level;
            run.CheatAddLevels(3);
            for (int i = 0; i < 3; i++)
            {
                yield return WaitFor(() => run.Phase == RunPhase.LevelUp, 1f);
                yield return Wait(0.1f);
                yield return Tap(i == 1 ? Key.Digit2 : Key.Digit3);
            }

            yield return WaitFor(() => run.Phase == RunPhase.Running, 2f);
            Check("three level-ups in a row", run.Phase == RunPhase.Running && run.Level == teamLevel + 3, $"{run.Phase}, level {run.Level}");
            Check("three cards applied", LoadoutLevels(player) == levelsBefore + 3, $"{levelsBefore} -> {LoadoutLevels(player)}");

            // ---- Level-up timeout picks for the player
            levelsBefore = LoadoutLevels(player);
            run.CheatAddLevels(1);
            yield return WaitFor(() => run.Phase == RunPhase.LevelUp, 1f);
            float opened = Time.realtimeSinceStartup;
            float choiceTime = bootstrap.Config.Balance.LevelUpChoiceTime;
            yield return WaitFor(() => run.Phase == RunPhase.Running, choiceTime + 5f);
            float waited = Time.realtimeSinceStartup - opened;
            Check("timeout picks a card", run.Phase == RunPhase.Running && LoadoutLevels(player) == levelsBefore + 1,
                $"{run.Phase}, levels {levelsBefore} -> {LoadoutLevels(player)}");
            Check("timeout waits the full choice time", waited > choiceTime - 0.5f && waited < choiceTime + 2f, $"{waited:0.0} s");

            // ---- Granting content
            var weapons = new List<WeaponDefinition>();
            bootstrap.Config.ContentDatabase.GetAll(weapons);
            WeaponDefinition pinwheel = weapons.Find(w => w.TextId == "weapon.pinwheel");
            for (int i = 0; i < 7; i++)
            {
                run.CheatGrant(pinwheel);
            }

            WeaponInstance pinwheelInstance = player.Loadout.Find(pinwheel);
            Check("pinwheel granted and capped at max level",
                pinwheelInstance != null && pinwheelInstance.Level == WeaponDefinition.MaxLevel,
                pinwheelInstance == null ? "missing" : $"level {pinwheelInstance.Level}");

            // ---- Spawning, killing, XP
            run.AutoChooseLevelUps = true;
            int killsBefore = run.Kills;
            int spawned = run.CheatSpawnEnemies(100);
            yield return null;
            Check("spawn 100 enemies", spawned >= 95 && run.Metrics.Enemies >= 95, $"spawned {spawned}, alive {run.Metrics.Enemies}");
            yield return Wait(6f);
            Check("weapons kill enemies", run.Kills > killsBefore + 10, $"{run.Kills - killsBefore} kills");
            Check("enemies drop orbs or get collected", run.Metrics.Orbs > 0 || run.Level > teamLevel + 4, $"orbs {run.Metrics.Orbs}");
            run.CheatKillAllEnemies();
            yield return null;
            Check("kill all", run.Metrics.Enemies == 0, $"{run.Metrics.Enemies} left");

            // ---- Healing (taking damage is checked on the fresh run below, where no blades keep enemies away)
            player.Health = player.Stats.Final.MaxHealth * 0.5f;
            run.CheatHealFull();
            Check("heal full", Mathf.Approximately(player.Health, player.Stats.Final.MaxHealth), $"{player.Health}");

            // ---- Victory at the end of the run
            run.CheatKillAllEnemies();
            run.SpawnerEnabled = true;
            run.CheatSkipTime(runDuration - run.RunTime - 3f);
            yield return WaitFor(() => run.Phase == RunPhase.Victory, 15f);
            Check("surviving the run wins", run.Phase == RunPhase.Victory, $"{run.Phase} at {run.RunTime:0.0} s");
            Check("horde fills up late in the run", run.Metrics.Enemies > 300, $"{run.Metrics.Enemies} enemies");
            float endTime = run.RunTime;
            yield return Wait(0.5f);
            Check("clock stops after the run", Mathf.Abs(run.RunTime - endTime) < 0.001f, $"{endTime} -> {run.RunTime}");

            // ---- Play again with Enter
            yield return PlayAgain(run, "after victory");
            run = CurrentRun;
            if (run == null || run.LocalPlayer == null)
            {
                yield break;
            }

            player = run.LocalPlayer;
            avatar = player.Avatar;

            // ---- HUD info: overlay, evolution legend, tooltip text, nameplate, card warning
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Tab));
            yield return Wait(0.2f);
            Check("Tab opens the stats overlay", run.HudState.OverlayOpen && run.HudState.Stats.Count > 0,
                $"open {run.HudState.OverlayOpen}, {run.HudState.Stats.Count} stat rows");
            if (!string.IsNullOrEmpty(screenshotFolder))
            {
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(screenshotFolder, "overlay.png"));
                yield return Wait(0.2f);
            }

            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return Wait(0.2f);
            Check("releasing Tab closes the overlay", !run.HudState.OverlayOpen, "still open");

            Check("evolution legend lists the signature weapon with its passive",
                run.HudState.Evolutions.Exists(row => row.Weapon == "Nail Volley" && row.Passive == "Battery" && row.OwnsWeapon && !row.OwnsPassive),
                $"{run.HudState.Evolutions.Count} rows");
            Check("weapon tooltip names its evolution passive",
                run.HudState.Weapons.Count > 0 && run.HudState.Weapons[0].Detail.Contains("Battery"),
                run.HudState.Weapons.Count > 0 ? run.HudState.Weapons[0].Detail : "no weapons");
            Check("nameplate shown above the player",
                run.HudState.Nameplates.Count == 1 && run.HudState.Nameplates[0].Visible && run.HudState.Nameplates[0].WorldPosition.y > avatar.transform.position.y,
                $"{run.HudState.Nameplates.Count} plates");

            var passives = new List<PassiveDefinition>();
            bootstrap.Config.ContentDatabase.GetAll(passives);
            PassiveDefinition stuffing = passives.Find(p => p.TextId == "passive.stuffing");
            PassiveDefinition tinSkin = passives.Find(p => p.TextId == "passive.tin_skin");
            PassiveDefinition sharpener = passives.Find(p => p.TextId == "passive.sharpener");
            PassiveDefinition battery = passives.Find(p => p.TextId == "passive.battery");
            Check("no warning while passive slots are free", run.GetEvolutionBlockWarning(player, sharpener) == null, "warned too early");
            run.CheatGrant(stuffing);
            run.CheatGrant(tinSkin);
            string warning = run.GetEvolutionBlockWarning(player, sharpener);
            Check("card warns when the last passive slot blocks an evolution", !string.IsNullOrEmpty(warning) && warning.Contains("Battery"), warning ?? "no warning");
            Check("no warning for the passive the evolution needs", run.GetEvolutionBlockWarning(player, battery) == null, "warned for Battery");

            // ---- Nail Volley burst: the tracer bundle is visual only, so one burst is still Count projectiles
            run.SpawnerEnabled = false;
            run.CheatKillAllEnemies();
            bool aimWasAuto = avatar.AutoAim.Value;
            if (aimWasAuto)
            {
                yield return Tap(Key.C);
            }

            WeaponDefinition nailVolley = weapons.Find(w => w.TextId == "weapon.nail_volley");
            int volleys = nailVolley.GetLevel(1).Count;
            int peakProjectiles = 0;
            float burstEnd = Time.unscaledTime + nailVolley.GetLevel(1).Cooldown + 0.3f;
            bool bundleCaptured = string.IsNullOrEmpty(screenshotFolder);
            while (Time.unscaledTime < burstEnd)
            {
                peakProjectiles = Mathf.Max(peakProjectiles, run.Metrics.Projectiles);
                if (!bundleCaptured && run.Metrics.Projectiles >= 2)
                {
                    ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(screenshotFolder, "bundle.png"));
                    bundleCaptured = true;
                }

                yield return null;
            }

            Check("a Nail Volley burst fires one projectile per volley", peakProjectiles > 0 && peakProjectiles <= volleys,
                $"peak {peakProjectiles} projectiles, {volleys} volleys");
            Check("Nail Volley draws a tracer bundle", nailVolley.ProjectileBundle.DrawCount > 1, "single mesh");
            if (aimWasAuto)
            {
                yield return Tap(Key.C);
            }

            run.SpawnerEnabled = true;

            // ---- Defeat
            run.AutoChooseLevelUps = true;
            run.CheatInvulnerable = false;
            run.CheatSkipTime(720f);
            run.CheatSpawnEnemies(300);
            float health = player.Health;
            yield return WaitFor(() => player.Health < health, 20f);
            Check("enemies deal contact damage", player.Health < health, $"health {player.Health}");
            yield return null;
            Check("health synced to the avatar", Mathf.Abs(avatar.Health.Value - player.Health) < 50f, $"{avatar.Health.Value} vs {player.Health}");
            yield return WaitFor(() => run.Phase == RunPhase.Defeat, 60f);
            Check("dying ends the run", run.Phase == RunPhase.Defeat, $"{run.Phase}, health {player.Health}");
            Check("death synced to the avatar", avatar.IsDead.Value, "avatar alive");
            start = avatar.transform.position;
            yield return Hold(0.3f, Key.D);
            Check("dead player cannot move", (avatar.transform.position - start).magnitude < 0.01f, "moved");

            yield return PlayAgain(run, "after defeat");
        }

        private IEnumerator PlayAgain(RunDirector oldRun, string label)
        {
            yield return Tap(Key.Enter);
            yield return WaitFor(() => CurrentRun != null && CurrentRun != oldRun, 5f);
            RunDirector run = CurrentRun;
            Check($"Enter restarts {label}", run != null && run != oldRun, "no new run");
            if (run == null || run == oldRun)
            {
                yield break;
            }

            yield return Wait(0.5f);
            Check($"new run is fresh {label}",
                run.Phase == RunPhase.Running && run.Level == 1 && run.Kills < FreshRunMaxKills && run.RunTime < 2f,
                $"{run.Phase}, level {run.Level}, kills {run.Kills}, time {run.RunTime:0.0}");
            Check($"new run has a fresh loadout {label}",
                run.LocalPlayer != null && run.LocalPlayer.Loadout.Weapons.Count == 1 && run.LocalPlayer.Loadout.Passives.Count == 0,
                run.LocalPlayer == null ? "no player" : $"{run.LocalPlayer.Loadout.Weapons.Count} weapons, {run.LocalPlayer.Loadout.Passives.Count} passives");
            Check($"old run is gone {label}", oldRun == null, "old RunDirector still alive");

            int avatars = 0;
            foreach (NetworkObject spawned in bootstrap.Session.NetworkManager.SpawnManager.SpawnedObjectsList)
            {
                if (spawned.GetComponent<PlayerAvatar>() != null)
                {
                    avatars++;
                }
            }

            Check($"exactly one player object {label}", avatars == 1, $"{avatars} player objects");
            Check($"new player alive {label}", run.LocalPlayer != null && !run.LocalPlayer.Avatar.IsDead.Value && !run.LocalPlayer.Avatar.MovementLocked.Value, "dead or locked");
        }

        // ---------------------------------------------------------------- Helpers

        private static int LoadoutLevels(PlayerRunState player)
        {
            int sum = 0;
            foreach (WeaponInstance weapon in player.Loadout.Weapons)
            {
                sum += weapon.Level;
            }

            foreach (PassiveInstance passive in player.Loadout.Passives)
            {
                sum += passive.Level;
            }

            return sum;
        }

        private CheatMenu FindCheatMenu()
        {
            foreach (GameObject root in gameObject.scene.GetRootGameObjects())
            {
                if (root.TryGetComponent(out CheatMenu menu))
                {
                    return menu;
                }
            }

            return null;
        }

        private IEnumerator Hold(float seconds, params Key[] keys)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
            yield return Wait(seconds);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            yield return null;
        }

        private IEnumerator Tap(Key key)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            yield return null;
        }

        private static IEnumerator Wait(float seconds)
        {
            yield return new WaitForSecondsRealtime(seconds);
        }

        private static IEnumerator WaitFor(Func<bool> condition, float timeout)
        {
            float end = Time.realtimeSinceStartup + timeout;
            while (!condition() && Time.realtimeSinceStartup < end)
            {
                yield return null;
            }
        }

        private bool Check(string step, bool ok, string detail)
        {
            if (ok)
            {
                passed++;
                Debug.Log($"{Tag} PASS {step}");
            }
            else
            {
                failed++;
                failures.Add($"{step} ({detail})");
                Debug.LogWarning($"{Tag} FAIL {step}: {detail}");
            }

            return ok;
        }

        private void Finish()
        {
            if (errorCount > 0)
            {
                failed++;
                failures.Add($"{errorCount} error(s) logged, first: {firstError}");
            }

            Debug.Log($"{Tag} RESULT {passed} passed, {failed} failed");
            foreach (string failure in failures)
            {
                Debug.Log($"{Tag} failed: {failure}");
            }

            Application.Quit(failed == 0 ? 0 : 1);
        }
    }
}
