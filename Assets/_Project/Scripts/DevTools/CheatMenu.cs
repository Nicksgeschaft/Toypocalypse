using System.Collections.Generic;
using Toypocalypse.Core;
using Toypocalypse.Game;
using Toypocalypse.UI;
using Toypocalypse.Weapons;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Toypocalypse.DevTools
{
    /// <summary>
    /// Cheat menu and debug overlay (F1), only in the editor and development builds: levels, weapons and passives,
    /// spawning, time skip, invulnerability, and live numbers (frame and tick time, enemies, projectiles, orbs).
    /// </summary>
    public sealed class CheatMenu : MonoBehaviour
    {
        private const float OverlayRefreshSeconds = 0.25f;

        private GameBootstrap bootstrap;
        private InputAction toggleAction;
        private UIDocument document;
        private VisualElement panel;
        private Label stats;
        private Button invulnerableButton;
        private Button spawnerButton;
        private float nextOverlayRefresh;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            var host = new GameObject("DevTools");
            DontDestroyOnLoad(host);
            GameBootstrap found = DevToolsLocator.FindBootstrap(host);
            if (found == null || found.Config == null || found.Config.PanelSettings == null)
            {
                Destroy(host);
                return;
            }

            host.AddComponent<CheatMenu>().Initialize(found);
        }

        private void Initialize(GameBootstrap gameBootstrap)
        {
            bootstrap = gameBootstrap;
            toggleAction = bootstrap.Config.Controls.FindAction("Player/DevMenu", false);

            document = gameObject.AddComponent<UIDocument>();
            document.panelSettings = bootstrap.Config.PanelSettings;
            document.sortingOrder = 100;
            BuildPanel(document.rootVisualElement);
            panel.style.display = DisplayStyle.None;
        }

        public bool IsOpen => panel != null && panel.style.display != DisplayStyle.None;

        private RunDirector Run => bootstrap != null ? bootstrap.CurrentRun : null;

        private void Update()
        {
            if (toggleAction != null && toggleAction.WasPressedThisFrame())
            {
                bool show = panel.style.display == DisplayStyle.None;
                panel.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            }

            if (panel.style.display == DisplayStyle.None || Time.unscaledTime < nextOverlayRefresh)
            {
                return;
            }

            nextOverlayRefresh = Time.unscaledTime + OverlayRefreshSeconds;
            RunDirector run = Run;
            if (run == null)
            {
                stats.text = "No run.";
                return;
            }

            RunMetrics m = run.Metrics;
            int seconds = (int)run.RunTime;
            stats.text =
                $"Frame {m.FrameMs:0.0} ms ({1000f / Mathf.Max(0.01f, m.FrameMs):0} FPS)\n" +
                $"Tick {m.TickMs:0.00} ms, max {m.TickMsMax:0.00} ms\n" +
                $"Enemies {m.Enemies} / target {m.TargetEnemies}, drawn {m.DrawnEnemies}\n" +
                $"Projectiles {m.Projectiles}, orbs {m.Orbs}\n" +
                $"Effects {m.EffectParticles} particles, {m.EffectMs:0.00} ms, dropped {m.EffectsDropped}\n" +
                $"Time {seconds / 60:00}:{seconds % 60:00}, level {run.Level}, kills {run.Kills}, {run.Phase}";
            invulnerableButton.text = $"Invulnerable: {(run.CheatInvulnerable ? "ON" : "OFF")}";
            spawnerButton.text = $"Spawner: {(run.SpawnerEnabled ? "ON" : "OFF")}";
        }

        private void BuildPanel(VisualElement root)
        {
            panel = UiStyle.Box(UiStyle.Panel, 10f, 8f);
            panel.style.position = Position.Absolute;
            panel.style.right = 12f;
            panel.style.top = 70f;
            panel.style.width = 330f;
            root.Add(panel);

            panel.Add(UiStyle.Label("DEV MENU  [F1]", 18f, UiStyle.Accent, FontStyle.Bold));
            stats = UiStyle.Label(string.Empty, 13f, UiStyle.Text);
            stats.style.marginTop = 6f;
            stats.style.marginBottom = 6f;
            panel.Add(stats);

            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.style.maxHeight = 520f;
            panel.Add(scroll);

            AddButton(scroll, "+1 level", () => Run?.CheatAddLevels(1));
            AddButton(scroll, "+5 levels", () => Run?.CheatAddLevels(5));
            AddButton(scroll, "Spawn 100 enemies", () => Run?.CheatSpawnEnemies(100));
            AddButton(scroll, "Spawn 500 enemies", () => Run?.CheatSpawnEnemies(500));
            AddButton(scroll, "Kill all enemies", () => Run?.CheatKillAllEnemies());
            AddButton(scroll, "Skip 1:00", () => Run?.CheatSkipTime(60f));
            AddButton(scroll, "Heal full", () => Run?.CheatHealFull());
            AddButton(scroll, "Reset ability cooldowns", () => Run?.CheatResetCooldowns());
            AddButton(scroll, "Evolve ready weapons", () => Run?.CheatEvolveWeapons());
            invulnerableButton = AddButton(scroll, "Invulnerable", () =>
            {
                RunDirector run = Run;
                if (run != null)
                {
                    run.CheatInvulnerable = !run.CheatInvulnerable;
                }
            });
            spawnerButton = AddButton(scroll, "Spawner", () =>
            {
                RunDirector run = Run;
                if (run != null)
                {
                    run.SpawnerEnabled = !run.SpawnerEnabled;
                }
            });

            ContentDatabase database = bootstrap.Config.ContentDatabase;
            var weapons = new List<WeaponDefinition>();
            database.GetAll(weapons);
            foreach (WeaponDefinition weapon in weapons)
            {
                if (!weapon.IsEvolution)
                {
                    WeaponDefinition captured = weapon;
                    AddButton(scroll, $"Weapon: {weapon.DisplayName}", () => Run?.CheatGrant(captured));
                }
            }

            var passives = new List<PassiveDefinition>();
            database.GetAll(passives);
            foreach (PassiveDefinition passive in passives)
            {
                PassiveDefinition captured = passive;
                AddButton(scroll, $"Passive: {passive.DisplayName}", () => Run?.CheatGrant(captured));
            }
        }

        private static Button AddButton(VisualElement parent, string text, System.Action onClick)
        {
            var button = new Button(onClick) { text = text };
            button.style.marginTop = 3f;
            button.style.fontSize = 14f;
            button.style.color = UiStyle.Text;
            button.style.backgroundColor = UiStyle.PanelLight;
            button.style.unityTextAlign = TextAnchor.MiddleLeft;
            parent.Add(button);
            return button;
        }
    }
}
