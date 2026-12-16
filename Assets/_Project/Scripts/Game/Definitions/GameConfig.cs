using System.Collections.Generic;
using Toypocalypse.Core;
using Toypocalypse.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Toypocalypse.Game
{
    [CreateAssetMenu(menuName = "Toypocalypse/Config/Game Config", fileName = "GameConfig")]
    public sealed class GameConfig : ScriptableObject
    {
        [SerializeField] private ContentDatabase contentDatabase;
        [SerializeField] private BalanceConfig balance;
        [SerializeField] private InputActionAsset controls;
        [SerializeField] private RunPresentationConfig presentation;
        [SerializeField] private PanelSettings panelSettings;

        [Header("Network")]
        [SerializeField, Tooltip("Prefab with NetworkObject and PlayerAvatar.")]
        private GameObject playerPrefab;

        [Header("Start (until lobby and character select exist)")]
        [SerializeField] private LevelDefinition startLevel;
        [SerializeField] private CharacterDefinition startCharacter;
        [SerializeField] private DifficultyDefinition startDifficulty;

        public ContentDatabase ContentDatabase => contentDatabase;
        public BalanceConfig Balance => balance;
        public InputActionAsset Controls => controls;
        public RunPresentationConfig Presentation => presentation;
        public PanelSettings PanelSettings => panelSettings;
        public GameObject PlayerPrefab => playerPrefab;
        public LevelDefinition StartLevel => startLevel;
        public CharacterDefinition StartCharacter => startCharacter;
        public DifficultyDefinition StartDifficulty => startDifficulty;

        public void CollectValidationErrors(List<string> errors)
        {
            Require(contentDatabase, "content database", errors);
            Require(balance, "balance config", errors);
            Require(controls, "controls (input actions)", errors);
            Require(presentation, "presentation config", errors);
            Require(panelSettings, "UI panel settings", errors);
            Require(playerPrefab, "player prefab", errors);
            Require(startLevel, "start level", errors);
            Require(startCharacter, "start character", errors);
            Require(startDifficulty, "start difficulty", errors);

            if (playerPrefab != null && playerPrefab.GetComponent<PlayerAvatar>() == null)
            {
                errors.Add("GameConfig: the player prefab has no PlayerAvatar.");
            }
        }

        private static void Require(Object value, string label, List<string> errors)
        {
            if (value == null)
            {
                errors.Add($"GameConfig: {label} is missing. Run 'Toypocalypse/Setup/Set Up Project'.");
            }
        }

#if UNITY_EDITOR
        public void EditorSetup(
            ContentDatabase database, BalanceConfig balanceConfig, InputActionAsset inputActions,
            RunPresentationConfig presentationConfig, PanelSettings panel, GameObject player,
            LevelDefinition level, CharacterDefinition character, DifficultyDefinition difficulty)
        {
            contentDatabase = database;
            balance = balanceConfig;
            controls = inputActions;
            presentation = presentationConfig;
            panelSettings = panel;
            playerPrefab = player;
            startLevel = level;
            startCharacter = character;
            startDifficulty = difficulty;
        }
#endif
    }
}
