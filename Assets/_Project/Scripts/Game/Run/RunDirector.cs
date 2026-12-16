using System;
using System.Collections.Generic;
using System.Diagnostics;
using Toypocalypse.Core;
using Toypocalypse.Enemies;
using Toypocalypse.Player;
using Toypocalypse.UI;
using Toypocalypse.Weapons;
using Unity.Mathematics;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;
using Debug = UnityEngine.Debug;

namespace Toypocalypse.Game
{
    public enum RunPhase : byte
    {
        Running = 0,
        LevelUp = 1,
        Victory = 2,
        Defeat = 3,
    }

    /// <summary>Measured numbers for the debug overlay and the smoke test.</summary>
    public struct RunMetrics
    {
        public float FrameMs;
        public float TickMs;
        public float TickMsMax;

        /// <summary>Ticks slower than one 60 FPS frame, counted over the whole run, with the latest and the worst.</summary>
        public int TickSpikes;
        public float LastSpikeMs;
        public float LastSpikeRunTime;
        public float WorstTickMs;
        public float WorstTickRunTime;

        /// <summary>Time the last level-up took to open: rolling offers and building the cards.</summary>
        public float LevelUpOpenMs;
        public int Enemies;
        public int TargetEnemies;
        public int Projectiles;
        public int Orbs;
        public int DrawnEnemies;

        /// <summary>Living effect particles, their main-thread cost and spawns dropped over budget (whole run).</summary>
        public int EffectParticles;
        public float EffectMs;
        public int EffectsDropped;
    }

    /// <summary>
    /// Composition root of one run on the host: creates the simulation systems, spawns the players, runs the
    /// fixed simulation tick, handles experience, level-ups and the end of the run, and drives presentation and UI.
    /// Destroyed with the level scene or when the run restarts.
    /// </summary>
    public sealed partial class RunDirector : MonoBehaviour
    {
        private const float MetricsSmoothing = 0.1f;
        private const float PlayerSpawnSpacing = 1.5f;
        private const float TickSpikeMs = 1000f / 60f;

        // Steps of the replicated speed factor while resuming after a level-up (1/20 = 5 % steps).
        private const float ResumeScaleSteps = 20f;

        private readonly List<PlayerRunState> players = new List<PlayerRunState>(4);
        private readonly List<CardInfo> cardBuffer = new List<CardInfo>(4);
        private readonly HudState hudState = new HudState();
        private readonly Stopwatch tickWatch = new Stopwatch();

        private GameConfig config;
        private BalanceConfig balance;
        private RunPresentationConfig presentation;
        private LevelSceneContext sceneContext;
        private LevelDefinition level;
        private NetworkManager network;
        private Action onPlayAgain;

        private RunClock clock;
        private ObstacleMap obstacles;
        private HordeSimulation horde;
        private EnemySpawner spawner;
        private ProjectileSystem projectiles;
        private OrbitSystem orbits;
        private BlastSystem blasts;
        private AbilitySystem abilities;
        private WeaponWorld world;
        private WeaponSystem weapons;
        private WeaponVisuals visuals;
        private XpOrbSystem orbs;
        private LevelUpService levelUps;
        private int[] collectedXp;

        private HordeRenderer hordeRenderer;
        private WeaponRenderer weaponRenderer;
        private XpOrbRenderer orbRenderer;
        private CombatEventStream events;
        private CombatFeedback feedback;
        private CameraRig cameraRig;
        private float frameWorldDelta;
        private Bounds effectBounds;

        private PlayerRunState localPlayer;
        private PlayerInputReader input;
        private GameObject uiObject;
        private HudView hud;
        private NameplateView nameplates;
        private InputAction scoreboardAction;
        private int lastStatsVersion = -1;
        private readonly List<WeaponDefinition> legendWeapons = new List<WeaponDefinition>(16);
        private LevelUpView levelUpView;
        private ResultView resultView;
        private DamageNumberView damageNumbers;
        private DangerEdgeView dangerEdge;
        private InputAction[] cardActions;
        private InputAction submitAction;

        private int teamLevel = 1;
        private float xp;
        private float xpToNext;
        private int pendingLevelUps;
        private int kills;
        private int gold;
        private float levelUpRemaining;
        private float resumeRemaining;
        private float resumeScale = 1f;
        private uint runSeed;
        private int ticksPerFlowField;
        private int lastSlotsVersion = -1;
        private Unity.Mathematics.Random choiceRandom;
        private RunMetrics metrics;
        private bool initialized;
        private bool shutDown;

        public event Action<RunPhase> PhaseChanged;

        public RunPhase Phase { get; private set; }
        public int Level => teamLevel;
        public int Kills => kills;
        public float RunTime => clock != null ? (float)clock.RunTime : 0f;
        public RunMetrics Metrics => metrics;

        /// <summary>What the HUD shows this frame. Read-only for dev tools and tests.</summary>
        public HudState HudState => hudState;
        public LevelSceneContext SceneContext => sceneContext;

        /// <summary>Combat presentation (effects, hit flashes); read-only for dev tools and tests.</summary>
        public CombatFeedback Feedback => feedback;
        public GameConfig Config => config;
        public PlayerRunState LocalPlayer => localPlayer;

        /// <summary>Test and debug option: the local player picks the first card at once.</summary>
        public bool AutoChooseLevelUps { get; set; }

        public void Initialize(GameConfig gameConfig, LevelSceneContext context, NetworkManager networkManager, Action playAgain)
        {
            config = gameConfig;
            balance = gameConfig.Balance;
            presentation = gameConfig.Presentation;
            sceneContext = context;
            level = context.Level;
            network = networkManager;
            onPlayAgain = playAgain;

            runSeed = SeedUtility.Derive((uint)DateTime.UtcNow.Ticks, (uint)Environment.TickCount);
            choiceRandom = SeedUtility.CreateRandom(runSeed, SeedUtility.Streams.LevelUpOffers, uint.MaxValue);
            clock = new RunClock(balance.SimulationTickRate);
            ticksPerFlowField = Math.Max(1, balance.SimulationTickRate / Math.Max(1, balance.FlowFieldRate));

            long t0 = Stopwatch.GetTimestamp();
            CreateSimulation();
            long t1 = Stopwatch.GetTimestamp();
            CreateRenderers();
            long t2 = Stopwatch.GetTimestamp();
            CreateUi();
            long t3 = Stopwatch.GetTimestamp();
            SpawnPlayers();
            long t4 = Stopwatch.GetTimestamp();
            Debug.Log($"Run setup: simulation {Ms(t0, t1):0.0} ms, renderers {Ms(t1, t2):0.0} ms, UI {Ms(t2, t3):0.0} ms, players {Ms(t3, t4):0.0} ms.");

            xpToNext = balance.XpToNextLevel(teamLevel, players.Count);
            initialized = true;
            SetPhase(RunPhase.Running);
            Debug.Log($"Run started: level '{level.TextId}', {players.Count} player(s), seed {runSeed}.");
        }

        private static double Ms(long from, long to)
        {
            return (to - from) * 1000.0 / Stopwatch.Frequency;
        }

        private void CreateSimulation()
        {
            obstacles = new ObstacleMap(level.ObstacleGrid);

            var allEnemies = new List<EnemyDefinition>();
            config.ContentDatabase.GetAll(allEnemies);
            var hordeTypes = new List<EnemyDefinition>();
            foreach (EnemyDefinition enemy in allEnemies)
            {
                if (enemy.IsHordeEnemy)
                {
                    hordeTypes.Add(enemy);
                }
            }

            // Stable order, so type indices are the same on every machine.
            hordeTypes.Sort((a, b) => string.CompareOrdinal(a.TextId, b.TextId));
            horde = new HordeSimulation(HordeSettings.From(balance), obstacles, hordeTypes);

            var area = new SpawnArea
            {
                RingMin = level.SpawnRingMin,
                RingMax = level.SpawnRingMax,
                RecycleDistance = level.RecycleDistance,
            };

            spawner = new EnemySpawner(horde, level.WaveTable, area, balance, config.StartDifficulty, runSeed);
            projectiles = new ProjectileSystem(balance.ProjectileCapacity);
            orbits = new OrbitSystem(balance.MaxPlayers * balance.WeaponSlots);
            blasts = new BlastSystem();
            world = new WeaponWorld(horde, projectiles, orbits, blasts);
            abilities = new AbilitySystem(new AbilitySettings
            {
                Ability1UnlockLevel = balance.Ability1UnlockLevel,
                UltimateUnlockLevel = balance.UltimateUnlockLevel,
                BuffFadeSteps = balance.AbilityBuffFadeSteps,
            });
            events = new CombatEventStream(balance.MaxHitReportsPerTick * 4);
            world.Events = events;
            weapons = new WeaponSystem(WeaponBehaviorRegistry.CreateDefault());
            visuals = new WeaponVisuals();
            orbs = new XpOrbSystem(balance.XpOrbCapacity, balance.MaxPlayers);
            collectedXp = new int[balance.MaxPlayers];
            levelUps = new LevelUpService(config.ContentDatabase, balance, weapons.Registry, runSeed);
        }

        private void CreateRenderers()
        {
            GridInfo grid = obstacles.Grid;
            float2 size = new float2(grid.Width, grid.Height) * grid.CellSize;
            var bounds = new Bounds(
                new Vector3(grid.Origin.x + size.x * 0.5f, 0f, grid.Origin.y + size.y * 0.5f),
                new Vector3(size.x, size.x, size.y));

            hordeRenderer = new HordeRenderer(horde, presentation.TierTint, new DeathPopSettings
            {
                Duration = presentation.DeathPopDuration,
                Scale = presentation.DeathPopScale,
                Drift = presentation.DeathPopDrift,
                Capacity = presentation.DeathPopCapacity,
            });
            weaponRenderer = new WeaponRenderer(projectiles, orbits, horde, visuals, bounds);
            orbRenderer = new XpOrbRenderer(orbs, presentation.OrbMesh, presentation.OrbMaterial, presentation.OrbColors, presentation.OrbScale, presentation.OrbHeight, bounds);
            effectBounds = bounds;
        }

        private void SpawnPlayers()
        {
            CharacterDefinition character = config.StartCharacter;
            Vector3 spawn = sceneContext.PlayerSpawn != null ? sceneContext.PlayerSpawn.position : Vector3.zero;
            IReadOnlyList<ulong> clients = network.ConnectedClientsIds;

            for (int i = 0; i < clients.Count && i < balance.MaxPlayers; i++)
            {
                ulong clientId = clients[i];
                Vector3 position = spawn + new Vector3(i * PlayerSpawnSpacing, 0f, 0f);
                GameObject instance = Instantiate(config.PlayerPrefab, position, Quaternion.identity);
                var avatar = instance.GetComponent<PlayerAvatar>();
                avatar.SetRadius(character.CollisionRadiusMeters);
                instance.GetComponent<NetworkObject>().SpawnAsPlayerObject(clientId, true);

                var stats = new StatBlock(character.CreateBaseStats(balance));
                var loadout = new Loadout(i, balance.WeaponSlots, balance.StartPassiveSlots, visuals);
                var kit = new PlayerAbilities(character, visuals, SeedUtility.Derive(runSeed, SeedUtility.Streams.Combat, (uint)i));
                var state = new PlayerRunState(i, avatar, character, stats, loadout, kit);
                if (character.SignatureWeapon != null)
                {
                    loadout.AddOrUpgrade(character.SignatureWeapon);
                }

                avatar.LevelUpChoiceReceived += OnLevelUpChoice;
                avatar.AbilityRequested += OnAbilityRequested;
                players.Add(state);
                SyncAvatar(state);

                bool isLocal = clientId == network.LocalClientId;
                if (isLocal)
                {
                    SetUpLocalPlayer(state);
                }

                // The toy model goes in before the hit flash collects the body's renderers.
                avatar.CharacterId.Value = character.Id.Value;
                ToyAnimationDriver body = ToyAnimationDriver.Mount(character.ModelPrefab, avatar);
                feedback.AddPlayer(i, avatar, isLocal, isLocal ? cameraRig : null, body);
            }

            hudState.SlotsVersion++;
        }

        private void SetUpLocalPlayer(PlayerRunState state)
        {
            localPlayer = state;
            input = new PlayerInputReader(config.Controls);
            state.Avatar.ConfigureLocalControl(input, level.ObstacleGrid, sceneContext.ViewCamera);

            Camera viewCamera = sceneContext.ViewCamera;
            if (viewCamera == null)
            {
                return;
            }

            CameraRig rig = viewCamera.GetComponent<CameraRig>();
            if (rig == null)
            {
                rig = viewCamera.gameObject.AddComponent<CameraRig>();
            }

            rig.Configure(state.Avatar.transform, balance.CameraPitch, balance.CameraViewWidth, balance.CameraFieldOfView, balance.CameraFollowSharpness);
            cameraRig = rig;

            // Bloom (in the URP volume profile) only works with the camera's post-processing on.
            viewCamera.allowHDR = true;
            viewCamera.GetUniversalAdditionalCameraData().renderPostProcessing = presentation.PostProcessing;
        }

        private void CreateUi()
        {
            uiObject = new GameObject("RunUI");
            uiObject.SetActive(false);
            uiObject.transform.SetParent(transform, false);
            var document = uiObject.AddComponent<UIDocument>();
            document.panelSettings = config.PanelSettings;
            uiObject.SetActive(true);

            VisualElement root = document.rootVisualElement;
            root.style.position = Position.Absolute;
            root.style.left = 0f;
            root.style.right = 0f;
            root.style.top = 0f;
            root.style.bottom = 0f;
            root.pickingMode = PickingMode.Ignore;

            // Lowest layer: the red edge must never cover numbers or the HUD.
            dangerEdge = new DangerEdgeView(root, presentation.DangerColor);
            damageNumbers = new DamageNumberView(root, presentation.DamageNumberPool, new DamageNumberStyle
            {
                Normal = presentation.DamageColor,
                Crit = presentation.CritColor,
                Hurt = presentation.HurtNumberColor,
                FontSize = presentation.DamageFontSize,
                CritFontSize = presentation.CritFontSize,
                HurtFontSize = presentation.HurtFontSize,
                Lifetime = presentation.DamageNumberLifetime,
                RiseSpeed = presentation.DamageNumberRise,
            });
            feedback = new CombatFeedback(presentation, new EffectSystem(presentation.EffectCapacity, effectBounds, runSeed),
                hordeRenderer, weaponRenderer, projectiles, horde.TypeDefinitions, visuals, damageNumbers, dangerEdge);
            nameplates = new NameplateView(root);

            // The HUD lies above the level-up backdrop so the countdown in the timer slot stays readable.
            levelUpView = new LevelUpView(root);
            hud = new HudView(root, new HudTexts
            {
                StatsTitle = presentation.StatsTitle,
                EvolutionsTitle = presentation.EvolutionsTitle,
                OverlayHint = presentation.OverlayHint,
                LevelFormat = presentation.LevelCardLabel,
                UnlocksAtLevelFormat = presentation.UnlocksAtLevelFormat,
                NotAvailableText = presentation.NotAvailableText,
            });
            resultView = new ResultView(root);

            cardActions = new[]
            {
                config.Controls.FindAction("UI/Card1", true),
                config.Controls.FindAction("UI/Card2", true),
                config.Controls.FindAction("UI/Card3", true),
            };
            submitAction = config.Controls.FindAction("UI/Submit", true);
            scoreboardAction = config.Controls.FindAction("Player/Scoreboard", true);

            // Evolution legend: every weapon that can be offered and has an evolution passive. Owned weapons
            // (the signature weapon) are added when the loadout changes.
            var allWeapons = new List<WeaponDefinition>();
            config.ContentDatabase.GetAll(allWeapons);
            foreach (WeaponDefinition weapon in allWeapons)
            {
                if (weapon.InStartPool && !weapon.IsSignature && !weapon.IsEvolution && weapon.EvolutionPassive != null)
                {
                    legendWeapons.Add(weapon);
                }
            }

            legendWeapons.Sort((a, b) => string.CompareOrdinal(a.TextId, b.TextId));
        }

        private void Update()
        {
            if (!initialized || shutDown)
            {
                return;
            }

            float frameMs = Time.unscaledDeltaTime * 1000f;
            metrics.FrameMs = metrics.FrameMs <= 0f ? frameMs : math.lerp(metrics.FrameMs, frameMs, MetricsSmoothing);

            HandleUiInput();

            frameWorldDelta = 0f;
            if (Phase == RunPhase.Running)
            {
                frameWorldDelta = Time.deltaTime * UpdateResumeScale();
                int steps = clock.Accumulate(frameWorldDelta);
                for (int s = 0; s < steps && Phase == RunPhase.Running; s++)
                {
                    tickWatch.Restart();
                    Tick();
                    float tickMs = (float)tickWatch.Elapsed.TotalMilliseconds;
                    metrics.TickMs = metrics.TickMs <= 0f ? tickMs : math.lerp(metrics.TickMs, tickMs, MetricsSmoothing);
                    metrics.TickMsMax = math.max(metrics.TickMsMax * 0.995f, tickMs);
                    RecordTickSpike(tickMs);
                }
            }
            else if (Phase == RunPhase.LevelUp)
            {
                UpdateLevelUp();
            }

            metrics.Enemies = horde.AliveCount;
            metrics.TargetEnemies = spawner.TargetCount;
            metrics.Projectiles = projectiles.ActiveCount;
            metrics.Orbs = orbs.ActiveCount;

            RefreshHud();
            damageNumbers.Tick(Time.unscaledDeltaTime, sceneContext.ViewCamera);
            nameplates.Tick(hudState.Nameplates, sceneContext.ViewCamera);
        }

        private void RecordTickSpike(float tickMs)
        {
            if (tickMs > metrics.WorstTickMs)
            {
                metrics.WorstTickMs = tickMs;
                metrics.WorstTickRunTime = RunTime;
            }

            if (tickMs > TickSpikeMs)
            {
                metrics.TickSpikes++;
                metrics.LastSpikeMs = tickMs;
                metrics.LastSpikeRunTime = RunTime;
            }
        }

        private void LateUpdate()
        {
            if (!initialized || shutDown)
            {
                return;
            }

            // Players move at frame rate; keep the horde's copy current so blades follow them between ticks.
            for (int i = 0; i < players.Count; i++)
            {
                horde.SetPlayer(i, players[i].Avatar.PositionXZ, players[i].Avatar.Radius, !players[i].IsDead);
            }

            bool running = Phase == RunPhase.Running;
            float alpha = running ? clock.Alpha : 1f;
            float renderTime = (float)clock.RunTime + (running ? clock.Alpha * clock.TickDelta : 0f);
            float renderLag = running ? (1f - clock.Alpha) * clock.TickDelta : 0f;

            // Events first, so pops and afterflights start in the same frame the enemy or projectile disappears.
            feedback.Present(events, frameWorldDelta, Time.unscaledDeltaTime, renderLag, alpha, Time.time);
            events.Clear();

            hordeRenderer.Render(alpha, frameWorldDelta);
            weaponRenderer.Render(alpha, renderTime, frameWorldDelta);
            orbRenderer.Render(alpha, Time.time);
            metrics.DrawnEnemies = hordeRenderer.DrawnLastFrame;
            metrics.EffectParticles = feedback.Effects.ActiveCount;
            metrics.EffectMs = feedback.Effects.LastCostMs;
            metrics.EffectsDropped = feedback.Effects.Dropped;
        }

        private void Tick()
        {
            float dt = clock.TickDelta;
            float runTime = (float)clock.RunTime;
            world.RunTime = runTime;
            world.DeltaTime = dt;

            horde.BeginTick(runTime);
            for (int i = 0; i < players.Count; i++)
            {
                PlayerRunState player = players[i];
                horde.SetPlayer(i, player.Avatar.PositionXZ, player.Avatar.Radius, !player.IsDead);
                orbs.SetPickupRadius(i, player.Stats.Final.PickupRadius);
            }

            horde.Simulate(dt, clock.Tick % ticksPerFlowField == 0);

            for (int i = 0; i < players.Count; i++)
            {
                PlayerRunState player = players[i];
                if (player.IsDead)
                {
                    continue;
                }

                // Abilities first: a buff they start (Fully Wound) already speeds up this tick's weapons.
                abilities.Tick(player.Abilities, new AbilityOwner
                {
                    PlayerIndex = i,
                    Position = player.Avatar.PositionXZ,
                    AimDirection = player.Avatar.AimDirection.Value,
                    Level = teamLevel,
                    Stats = player.Stats.Final,
                }, player.Stats, world);

                var owner = new WeaponOwner
                {
                    PlayerIndex = i,
                    Position = player.Avatar.PositionXZ,
                    AimDirection = player.Avatar.AimDirection.Value,
                    AutoAim = player.Avatar.AutoAim.Value,
                    Stats = player.Stats.Final,
                };
                weapons.Tick(player.Loadout, owner, world);
            }

            projectiles.Simulate(dt, horde, blasts);
            blasts.Resolve(horde);
            orbits.Simulate(runTime, horde);
            horde.ApplyHits();

            HandleDeaths();
            RecordCombatEvents();
            ApplyContactHits();
            UpdatePlayers(dt);

            orbs.Simulate(dt, horde.Players, horde.PlayerCount, balance.OrbMagnetSpeed, balance.OrbCollectDistance, collectedXp);
            GainExperience();

            spawner.Tick(clock.Tick, runTime, CountLivingPlayers());
            clock.CompleteTick();

            CheckRunEnd();
            if (Phase == RunPhase.Running && pendingLevelUps > 0)
            {
                BeginLevelUp();
            }
        }

        private void HandleDeaths()
        {
            for (int d = 0; d < horde.Deaths.Length; d++)
            {
                EnemyDeath death = horde.Deaths[d];
                kills++;
                orbs.Spawn(death.Position, balance.NormalXpForTier(death.Tier));
                if (death.Owner < players.Count)
                {
                    PlayerRunState killer = players[death.Owner];
                    abilities.OnKill(killer.Abilities, false, killer.Index, killer.Avatar.PositionXZ, world);
                }
            }
        }

        private void OnAbilityRequested(PlayerAvatar avatar, AbilitySlot slot, Vector2 aim)
        {
            if (Phase != RunPhase.Running)
            {
                return;
            }

            for (int i = 0; i < players.Count; i++)
            {
                PlayerRunState player = players[i];
                if (player.Avatar == avatar && !player.IsDead)
                {
                    abilities.Request(player.Abilities, slot, new float2(aim.x, aim.y));
                    return;
                }
            }
        }

        /// <summary>
        /// Hands this tick's hits, kills and ended projectiles to the presentation. Shots are added by the weapons
        /// directly. In M2 the same stream is filled on clients from network events.
        /// </summary>
        private void RecordCombatEvents()
        {
            events.Impacts.AddRange(horde.HitReports.AsArray());

            for (int d = 0; d < horde.Deaths.Length; d++)
            {
                EnemyDeath death = horde.Deaths[d];
                events.Kills.Add(new KillEvent
                {
                    Position = death.Position,
                    Direction = death.Direction,
                    EnemyType = death.TypeIndex,
                    Tier = death.Tier,
                });
            }

            events.ProjectileEnds.AddRange(projectiles.Ended.AsArray());
            events.Blasts.AddRange(blasts.Resolved.AsArray());
        }

        private void ApplyContactHits()
        {
            while (horde.ContactHits.TryDequeue(out PlayerContactHit hit))
            {
                if (hit.Player < 0 || hit.Player >= players.Count)
                {
                    continue;
                }

                PlayerRunState player = players[hit.Player];
                if (player.IsDead || player.Invulnerable)
                {
                    continue;
                }

                player.Health -= CombatMath.DamageAfterArmor(hit.Damage, player.Stats.Final.Armor, balance.MaxArmorReduction);
                if (player.Health <= 0f)
                {
                    KillPlayer(player);
                }
            }
        }

        private void KillPlayer(PlayerRunState player)
        {
            player.Health = 0f;
            player.IsDead = true;
            player.Deaths++;
            weapons.RemoveAll(player.Loadout, world);
            abilities.Interrupt(player.Abilities);
            SyncAvatar(player);
        }

        private void UpdatePlayers(float dt)
        {
            for (int i = 0; i < players.Count; i++)
            {
                PlayerRunState player = players[i];
                if (!player.IsDead)
                {
                    StatValues stats = player.Stats.Final;
                    player.Health = math.min(stats.MaxHealth, player.Health + stats.HealthRegen * dt);
                }

                SyncAvatar(player);
            }
        }

        private void SyncAvatar(PlayerRunState player)
        {
            StatValues stats = player.Stats.Final;
            PlayerAvatar avatar = player.Avatar;
            avatar.Health.Value = player.Health;
            avatar.MaxHealth.Value = stats.MaxHealth;
            avatar.MoveSpeed.Value = stats.MoveSpeed;
            avatar.IsDead.Value = player.IsDead;
            avatar.MovementLocked.Value = Phase != RunPhase.Running;

            AbilityStatus status = BuildAbilityStatus(player.Abilities);
            if (!status.Equals(avatar.Abilities.Value))
            {
                avatar.Abilities.Value = status;
            }
        }

        private static AbilityStatus BuildAbilityStatus(PlayerAbilities kit)
        {
            AbilityState ability1 = kit[AbilitySlot.Ability1];
            AbilityState ultimate = kit[AbilitySlot.Ultimate];
            return new AbilityStatus
            {
                Ability1Cooldown = AbilityStatus.Quantize(ability1.CooldownFraction),
                UltimateCooldown = AbilityStatus.Quantize(ultimate.CooldownFraction),
                Ability1Charges = (byte)math.clamp(ability1.Charges, 0, byte.MaxValue),
                UltimateCharges = (byte)math.clamp(ultimate.Charges, 0, byte.MaxValue),
                Charging = ability1.IsCasting ? (byte)AbilitySlot.Ability1 : ultimate.IsCasting ? (byte)AbilitySlot.Ultimate : (byte)0,
                BuffRemaining = AbilityStatus.Quantize(kit.BuffFraction),
                BuffStacks = (byte)math.clamp(kit.StreakTriggers, 0, byte.MaxValue),
                StreakKills = (ushort)math.clamp(kit.StreakKills, 0, ushort.MaxValue),
            };
        }

        private void GainExperience()
        {
            float gained = 0f;
            for (int i = 0; i < players.Count; i++)
            {
                if (collectedXp[i] > 0)
                {
                    gained += collectedXp[i] * players[i].Stats.Final.XpGain;
                }
            }

            if (gained <= 0f)
            {
                return;
            }

            xp += gained;
            while (xp >= xpToNext && teamLevel < balance.MaxLevel)
            {
                xp -= xpToNext;
                LevelUpOnce();
            }
        }

        private void LevelUpOnce()
        {
            teamLevel++;
            pendingLevelUps++;
            gold += balance.GoldPerLevelUp;
            xpToNext = balance.XpToNextLevel(teamLevel, players.Count);
        }

        private int CountLivingPlayers()
        {
            int living = 0;
            for (int i = 0; i < players.Count; i++)
            {
                if (!players[i].IsDead)
                {
                    living++;
                }
            }

            return living;
        }

        private void CheckRunEnd()
        {
            if (CountLivingPlayers() == 0)
            {
                EndRun(false);
            }
            else if (clock.RunTime >= balance.RunDuration && level.Boss == null)
            {
                // Without a boss (M1), surviving until the end of the run wins.
                EndRun(true);
            }
        }

        private void EndRun(bool victory)
        {
            pendingLevelUps = 0;
            clock.SetPaused(true);
            spawner.Enabled = false;
            SetPhase(victory ? RunPhase.Victory : RunPhase.Defeat);
            levelUpView.Hide();

            int seconds = (int)clock.RunTime;
            string summary = $"Time {seconds / 60:00}:{seconds % 60:00}    Level {teamLevel}    Kills {kills}";
            resultView.Show(victory, summary, () => onPlayAgain?.Invoke());
            Debug.Log($"Run ended: {(victory ? "victory" : "defeat")}. {summary}");
        }

        private void HandleUiInput()
        {
            if (levelUpView.IsVisible)
            {
                for (int i = 0; i < cardActions.Length; i++)
                {
                    if (cardActions[i].WasPressedThisFrame())
                    {
                        levelUpView.Choose(i);
                    }
                }
            }

            if (resultView.IsVisible && submitAction.WasPressedThisFrame())
            {
                resultView.PlayAgain();
            }
        }

        private void RefreshHud()
        {
            if (localPlayer == null)
            {
                hud.SetVisible(false);
                return;
            }

            hudState.RunTime = (float)clock.RunTime;
            hudState.RunDuration = balance.RunDuration;
            hudState.Level = teamLevel;
            hudState.XpFraction = xpToNext > 0f ? xp / xpToNext : 0f;
            hudState.Health = localPlayer.Health;
            hudState.MaxHealth = localPlayer.Stats.Final.MaxHealth;
            hudState.Kills = kills;
            hudState.Gold = gold;
            hudState.AutoAim = localPlayer.Avatar.AutoAim.Value;
            hudState.AutoWalk = localPlayer.Avatar.AutoWalk;
            hudState.LevelUpRemaining = Phase == RunPhase.LevelUp ? math.max(0f, levelUpRemaining) : -1f;
            hudState.OverlayOpen = scoreboardAction.IsPressed();
            if (hudState.OverlayOpen && localPlayer.Stats.Version != lastStatsVersion)
            {
                lastStatsVersion = localPlayer.Stats.Version;
                FillHudStats(localPlayer.Stats.Final);
            }

            FillNameplates();

            Loadout loadout = localPlayer.Loadout;
            if (loadout.PassiveSlots != hudState.PassiveSlots || loadout.WeaponSlots != hudState.WeaponSlots)
            {
                hudState.SlotsVersion++;
            }

            if (hudState.SlotsVersion != lastSlotsVersion)
            {
                lastSlotsVersion = hudState.SlotsVersion;
                FillHudSlots(localPlayer);
            }

            FillHudAbilityStatus(localPlayer);
            hud.Refresh(hudState);
        }

        private void FillHudSlots(PlayerRunState player)
        {
            CharacterDefinition character = player.Character;
            hudState.CharacterName = character != null ? character.DisplayName : string.Empty;
            hudState.Portrait = character != null ? character.Icon : null;
            hudState.Abilities[0] = ToHudAbility(character != null ? character.Passive : null, 0);
            hudState.Abilities[1] = ToHudAbility(character != null ? character.Ability1 : null, balance.Ability1UnlockLevel);
            hudState.Abilities[2] = ToHudAbility(character != null ? character.Ultimate : null, balance.UltimateUnlockLevel);

            Loadout loadout = player.Loadout;
            hudState.WeaponSlots = loadout.WeaponSlots;
            hudState.PassiveSlots = loadout.PassiveSlots;

            hudState.Weapons.Clear();
            foreach (WeaponInstance weapon in loadout.Weapons)
            {
                PassiveDefinition evolutionPassive = weapon.Definition.EvolutionPassive;
                hudState.Weapons.Add(new HudSlot
                {
                    Name = weapon.Definition.DisplayName,
                    Description = weapon.Definition.Description,
                    Icon = weapon.Definition.Icon,
                    Level = weapon.Level,
                    MaxLevel = weapon.Definition.LevelCount,
                    IsSignature = weapon.Definition.IsSignature,
                    Detail = EvolutionDetail(weapon.Definition),
                    DetailMet = evolutionPassive != null && loadout.Find(evolutionPassive) != null && weapon.Level >= weapon.Definition.LevelCount,
                });
            }

            hudState.Passives.Clear();
            foreach (PassiveInstance passive in loadout.Passives)
            {
                hudState.Passives.Add(new HudSlot
                {
                    Name = passive.Definition.DisplayName,
                    Description = passive.Definition.Description,
                    Icon = passive.Definition.Icon,
                    Level = passive.Level,
                    MaxLevel = PassiveDefinition.MaxLevel,
                });
            }

            FillEvolutionLegend(loadout);
        }

        /// <summary>Live ability values from the replicated status, so a client's HUD reads the same as the host's.</summary>
        private void FillHudAbilityStatus(PlayerRunState player)
        {
            AbilityStatus status = player.Avatar.Abilities.Value;
            AbilityDefinition passive = player.Character != null ? player.Character.Passive : null;

            ref HudAbility passiveHud = ref hudState.Abilities[(int)AbilitySlot.Passive];
            passiveHud.Active = AbilityStatus.Fraction(status.BuffRemaining);
            passiveHud.Counter = passive != null && passive.Behavior == AbilityBehaviorKind.KillStreakBuff && passive.TriggerKills > 0
                ? status.StreakKills
                : -1;

            ref HudAbility ability1Hud = ref hudState.Abilities[(int)AbilitySlot.Ability1];
            ability1Hud.Cooldown = AbilityStatus.Fraction(status.Ability1Cooldown);
            ability1Hud.Charging = status.Charging == (byte)AbilitySlot.Ability1;
            ability1Hud.Counter = -1;

            ref HudAbility ultimateHud = ref hudState.Abilities[(int)AbilitySlot.Ultimate];
            ultimateHud.Cooldown = AbilityStatus.Fraction(status.UltimateCooldown);
            ultimateHud.Charging = status.Charging == (byte)AbilitySlot.Ultimate;
            ultimateHud.Counter = -1;
        }

        private void FillHudStats(StatValues final)
        {
            hudState.Stats.Clear();
            StatLabel[] labels = presentation.StatLabels;
            for (int i = 0; i < labels.Length; i++)
            {
                hudState.Stats.Add(new HudStatRow
                {
                    Label = labels[i].Label,
                    Value = StatFormatter.Format(final.Get(labels[i].Stat), labels[i].Format),
                });
            }

            hudState.StatsVersion++;
        }

        private void FillNameplates()
        {
            List<HudNameplate> plates = hudState.Nameplates;
            while (plates.Count < players.Count)
            {
                plates.Add(default);
            }

            for (int i = 0; i < plates.Count; i++)
            {
                if (i >= players.Count)
                {
                    plates[i] = default;
                    continue;
                }

                PlayerRunState player = players[i];
                float maxHealth = player.Stats.Final.MaxHealth;
                plates[i] = new HudNameplate
                {
                    Visible = !player.IsDead,
                    WorldPosition = player.Avatar.transform.position + Vector3.up * presentation.NameplateHeight,
                    Name = player.Character != null ? player.Character.DisplayName : string.Empty,
                    Level = teamLevel,
                    HealthFraction = maxHealth > 0f ? player.Health / maxHealth : 0f,
                };
            }
        }

        /// <summary>Tooltip line of a weapon: what it evolves with and into. Empty if it has no evolution.</summary>
        private string EvolutionDetail(WeaponDefinition weapon)
        {
            PassiveDefinition passive = weapon.EvolutionPassive;
            if (weapon.IsEvolution || passive == null)
            {
                return string.Empty;
            }

            string detail = string.Format(presentation.EvolvesWithFormat, weapon.LevelCount, passive.DisplayName);
            return weapon.Evolution != null ? detail + ". " + string.Format(presentation.EvolvesIntoFormat, weapon.Evolution.DisplayName) + "." : detail + ".";
        }

        private void FillEvolutionLegend(Loadout loadout)
        {
            hudState.Evolutions.Clear();
            foreach (WeaponInstance owned in loadout.Weapons)
            {
                AddLegendRow(loadout, owned.Definition);
            }

            foreach (WeaponDefinition weapon in legendWeapons)
            {
                if (loadout.Find(weapon) == null)
                {
                    AddLegendRow(loadout, weapon);
                }
            }
        }

        private void AddLegendRow(Loadout loadout, WeaponDefinition weapon)
        {
            PassiveDefinition passive = weapon.EvolutionPassive;
            if (weapon.IsEvolution || passive == null)
            {
                return;
            }

            WeaponInstance owned = loadout.Find(weapon);
            bool ownsPassive = loadout.Find(passive) != null;
            hudState.Evolutions.Add(new HudEvolutionRow
            {
                Weapon = weapon.DisplayName,
                WeaponIcon = weapon.Icon,
                Passive = passive.DisplayName,
                PassiveIcon = passive.Icon,
                Evolution = weapon.Evolution != null ? weapon.Evolution.DisplayName : string.Empty,
                OwnsWeapon = owned != null,
                OwnsPassive = ownsPassive,
                Ready = owned != null && owned.Level >= weapon.LevelCount && ownsPassive,
            });
        }

        /// <summary>
        /// Warning text when taking <paramref name="passive"/> as a new passive fills the last passive slot while an
        /// owned weapon still needs a different passive to evolve (GDD: the card warns). Null if nothing is blocked.
        /// </summary>
        public string GetEvolutionBlockWarning(PlayerRunState player, PassiveDefinition passive)
        {
            Loadout loadout = player.Loadout;
            if (passive == null || loadout.Find(passive) != null || loadout.Passives.Count != loadout.PassiveSlots - 1)
            {
                return null;
            }

            foreach (WeaponInstance weapon in loadout.Weapons)
            {
                PassiveDefinition needed = weapon.Definition.EvolutionPassive;
                if (!weapon.Definition.IsEvolution && needed != null && needed != passive && loadout.Find(needed) == null)
                {
                    return string.Format(presentation.EvolutionBlockedFormat, weapon.Definition.DisplayName, needed.DisplayName);
                }
            }

            return null;
        }

        private static HudAbility ToHudAbility(AbilityDefinition ability, int unlockLevel)
        {
            return new HudAbility
            {
                Exists = ability != null,
                Name = ability != null ? ability.DisplayName : string.Empty,
                Description = ability != null ? ability.Description : string.Empty,
                Icon = ability != null ? ability.Icon : null,
                UnlockLevel = unlockLevel,
                Counter = -1,
            };
        }

        /// <summary>
        /// Game speed while the run picks up again after a level-up: eases from 0 to 1 over the configured time.
        /// The simulation keeps its fixed ticks and only runs fewer of them per real second, so it stays
        /// host-authoritative and deterministic. The players get the same factor for their own movement.
        /// </summary>
        private float UpdateResumeScale()
        {
            if (resumeRemaining <= 0f)
            {
                return 1f;
            }

            resumeRemaining = math.max(0f, resumeRemaining - Time.unscaledDeltaTime);
            float duration = balance.LevelUpResumeTime;
            float eased = duration > 0f ? math.smoothstep(0f, 1f, 1f - resumeRemaining / duration) : 1f;

            // Quantized so the replicated player factor changes only a few times per resume.
            float scale = math.ceil(eased * ResumeScaleSteps) / ResumeScaleSteps;
            if (scale != resumeScale)
            {
                resumeScale = scale;
                for (int i = 0; i < players.Count; i++)
                {
                    players[i].Avatar.TimeScale.Value = scale;
                }
            }

            return scale;
        }

        private void BeginResume()
        {
            resumeRemaining = balance.LevelUpResumeTime;
            if (resumeRemaining <= 0f)
            {
                return;
            }

            resumeScale = 0f;
            for (int i = 0; i < players.Count; i++)
            {
                players[i].Avatar.TimeScale.Value = 0f;
            }
        }

        private void SetPhase(RunPhase phase)
        {
            Phase = phase;
            for (int i = 0; i < players.Count; i++)
            {
                players[i].Avatar.MovementLocked.Value = phase != RunPhase.Running;
            }

            PhaseChanged?.Invoke(phase);
        }

        /// <summary>Despawns the players and frees all native memory. Safe to call twice.</summary>
        public void Shutdown()
        {
            if (shutDown)
            {
                return;
            }

            shutDown = true;
            initialized = false;

            foreach (PlayerRunState player in players)
            {
                if (player.Avatar == null)
                {
                    continue;
                }

                player.Avatar.LevelUpChoiceReceived -= OnLevelUpChoice;
                player.Avatar.AbilityRequested -= OnAbilityRequested;
                NetworkObject networkObject = player.Avatar.NetworkObject;
                if (network != null && network.IsListening && network.IsServer && networkObject != null && networkObject.IsSpawned)
                {
                    networkObject.Despawn(true);
                }
            }

            players.Clear();
            feedback?.Dispose();
            events?.Dispose();
            hordeRenderer?.Dispose();
            horde?.Dispose();
            projectiles?.Dispose();
            blasts?.Dispose();
            orbits?.Dispose();
            orbs?.Dispose();
            obstacles?.Dispose();

            if (uiObject != null)
            {
                Destroy(uiObject);
            }
        }

        private void OnDestroy()
        {
            Shutdown();
        }
    }
}
