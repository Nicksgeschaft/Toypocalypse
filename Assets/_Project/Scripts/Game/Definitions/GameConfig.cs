using System.Collections.Generic;
using Toypocalypse.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Toypocalypse.Game
{
    /// <summary>
    /// Root configuration handed to the composition root. The only asset the boot scene references directly.
    /// </summary>
    [CreateAssetMenu(menuName = "Toypocalypse/Config/Game Config", fileName = "GameConfig")]
    public sealed class GameConfig : ScriptableObject
    {
        [SerializeField] private ContentDatabase contentDatabase;
        [SerializeField] private BalanceConfig balance;
        [SerializeField] private InputActionAsset controls;

        [SerializeField, Tooltip("Scene loaded after boot until the lobby exists (M0/M1).")]
        private string runSceneName = "Run";

        public ContentDatabase ContentDatabase => contentDatabase;
        public BalanceConfig Balance => balance;
        public InputActionAsset Controls => controls;
        public string RunSceneName => runSceneName;

        /// <summary>Adds a message for every missing reference.</summary>
        public void CollectValidationErrors(List<string> errors)
        {
            if (contentDatabase == null)
            {
                errors.Add("GameConfig: content database is missing.");
            }

            if (balance == null)
            {
                errors.Add("GameConfig: balance config is missing.");
            }

            if (controls == null)
            {
                errors.Add("GameConfig: controls (input actions) are missing.");
            }

            if (string.IsNullOrEmpty(runSceneName))
            {
                errors.Add("GameConfig: run scene name is empty.");
            }
        }

#if UNITY_EDITOR
        public void EditorSetup(ContentDatabase database, BalanceConfig balanceConfig, InputActionAsset inputActions, string runScene)
        {
            contentDatabase = database;
            balance = balanceConfig;
            controls = inputActions;
            runSceneName = runScene;
        }
#endif
    }
}
