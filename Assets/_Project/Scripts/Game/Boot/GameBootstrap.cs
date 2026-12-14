using System.Collections.Generic;
using Toypocalypse.Core;
using Toypocalypse.Net;
using UnityEngine;

namespace Toypocalypse.Game
{
    /// <summary>
    /// Composition root. Lives in the Boot scene, creates the game's services once and hands them to the
    /// systems that need them. No other code creates services or looks them up globally.
    /// M0: loads content, starts a local host session and loads the run scene.
    /// </summary>
    [DefaultExecutionOrder(-10000)]
    [DisallowMultipleComponent]
    public sealed class GameBootstrap : MonoBehaviour
    {
        [SerializeField] private GameConfig config;

        private SessionService session;

        public GameConfig Config => config;

        public SessionService Session => session;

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

            BalanceConfig balance = config.Balance;
            session = new SessionService(new SessionSettings((uint)balance.SimulationTickRate, balance.LocalPort));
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

            session.LoadSceneForAll(config.RunSceneName);
        }

        private void OnDestroy()
        {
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
