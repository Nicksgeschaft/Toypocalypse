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
    /// starts the session (solo is a host session with one player), loads the level for everyone and starts a
    /// run once the level is loaded. No singletons: other parts get what they need from here.
    /// </summary>
    [DefaultExecutionOrder(-10000)]
    [DisallowMultipleComponent]
    public sealed class GameBootstrap : MonoBehaviour
    {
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
            session = new SessionService(new SessionSettings((uint)balance.SimulationTickRate, balance.LocalPort));
            session.NetworkManager.AddNetworkPrefab(config.PlayerPrefab);
        }

        private void Start()
        {
            if (session == null)
            {
                return;
            }

            if (!session.StartLocalHost())
            {
                Debug.LogError("GameBootstrap: the local host session could not be started.", this);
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
