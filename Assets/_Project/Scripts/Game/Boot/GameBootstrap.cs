using System;
using System.Collections.Generic;
using Toypocalypse.Core;
using Toypocalypse.Net;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;

namespace Toypocalypse.Game
{
    /// <summary>
    /// Composition root of the game. Lives in the Boot scene and survives scene loads: validates the config,
    /// signs in, starts the session (solo is a private online session with one slot), loads the level for everyone
    /// and starts a run once the level is loaded. No singletons: other parts get what they need from here.
    /// </summary>
    [DefaultExecutionOrder(-10000)]
    [DisallowMultipleComponent]
    public sealed class GameBootstrap : MonoBehaviour
    {
        /// <summary>Start argument for a separate sign-in profile, so several windows on one PC are different players.</summary>
        private const string ProfileArgument = "-profile";

        [SerializeField] private GameConfig config;

        private SessionService session;
        private bool restartRequested;

        public GameConfig Config => config;

        public SessionService Session => session;

        /// <summary>The run in progress on this machine (host), or null.</summary>
        public RunDirector CurrentRun { get; private set; }

        public event Action<RunDirector> RunStarted;

        private void Awake()
        {
            if (!HasValidConfig())
            {
                enabled = false;
                return;
            }

            DontDestroyOnLoad(gameObject);

            config.ContentDatabase.Initialize();
            config.Controls.Enable();
            CreateEventSystem();

            BalanceConfig balance = config.Balance;
            session = new SessionService(new SessionSettings((uint)balance.SimulationTickRate, ReadArgument(ProfileArgument)));
            session.NetworkManager.AddNetworkPrefab(config.PlayerPrefab);
        }

        private void Start()
        {
            if (session == null)
            {
                return;
            }

            // Until the lobby exists (M2 step 2), the game starts straight into a solo run.
            StartSolo();
        }

        private async void StartSolo()
        {
            var request = new SessionRequest(config.Presentation.SoloSessionName, 1, true);
            bool started = await session.CreateAsync(request);
            if (this == null || session == null)
            {
                return;
            }

            if (!started)
            {
                Debug.LogError($"GameBootstrap: the solo session could not be started. {session.LastError}", this);
                return;
            }

            session.NetworkManager.SceneManager.OnLoadEventCompleted += OnLoadEventCompleted;
            session.LoadSceneForAll(config.StartLevel.SceneName);
        }

        private void Update()
        {
            if (!restartRequested)
            {
                return;
            }

            restartRequested = false;
            if (CurrentRun == null)
            {
                return;
            }

            LevelSceneContext context = CurrentRun.SceneContext;
            CurrentRun.Shutdown();
            Destroy(CurrentRun.gameObject);
            CurrentRun = null;
            StartRun(context);
        }

        private void OnLoadEventCompleted(string sceneName, LoadSceneMode mode, List<ulong> completed, List<ulong> timedOut)
        {
            Scene scene = SceneManager.GetSceneByName(sceneName);
            LevelSceneContext context = FindLevelContext(scene);
            if (context == null)
            {
                return;
            }

            if (context.Level == null)
            {
                Debug.LogError($"GameBootstrap: the level scene '{sceneName}' has no LevelDefinition assigned.", context);
                return;
            }

            StartRun(context);
        }

        private void StartRun(LevelSceneContext context)
        {
            var runObject = new GameObject("RunDirector");
            SceneManager.MoveGameObjectToScene(runObject, context.gameObject.scene);
            RunDirector run = runObject.AddComponent<RunDirector>();
            CurrentRun = run;
            run.Initialize(config, context, session.NetworkManager, RequestRestart);
            RunStarted?.Invoke(run);
        }

        private void RequestRestart()
        {
            restartRequested = true;
        }

        private static string ReadArgument(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == name)
                {
                    return args[i + 1];
                }
            }

            return string.Empty;
        }

        private static LevelSceneContext FindLevelContext(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded)
            {
                return null;
            }

            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i].TryGetComponent(out LevelSceneContext context))
                {
                    return context;
                }
            }

            return null;
        }

        private void CreateEventSystem()
        {
            // UI Toolkit panels receive pointer and gamepad input through the event system.
            var eventSystemObject = new GameObject("EventSystem");
            eventSystemObject.transform.SetParent(transform, false);
            eventSystemObject.AddComponent<EventSystem>();
            var module = eventSystemObject.AddComponent<InputSystemUIInputModule>();
            module.AssignDefaultActions();
        }

        private void OnDestroy()
        {
            if (session?.NetworkManager != null && session.NetworkManager.SceneManager != null)
            {
                session.NetworkManager.SceneManager.OnLoadEventCompleted -= OnLoadEventCompleted;
            }

            if (CurrentRun != null)
            {
                CurrentRun.Shutdown();
            }

            session?.Dispose();
            session = null;

            if (config != null && config.Controls != null)
            {
                config.Controls.Disable();
            }
        }

        private bool HasValidConfig()
        {
            if (config == null)
            {
                Debug.LogError("GameBootstrap: no GameConfig assigned. Run 'Toypocalypse/Setup/Set Up Project'.", this);
                return false;
            }

            var errors = new List<string>();
            config.CollectValidationErrors(errors);
            foreach (string error in errors)
            {
                Debug.LogError(error, config);
            }

            return errors.Count == 0;
        }

#if UNITY_EDITOR
        public void EditorSetConfig(GameConfig gameConfig)
        {
            config = gameConfig;
        }
#endif
    }
}
