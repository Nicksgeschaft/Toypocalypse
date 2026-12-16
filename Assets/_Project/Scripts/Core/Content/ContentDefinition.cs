using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Toypocalypse.Core
{
    /// <summary>
    /// Base class of every piece of game content (characters, weapons, passives, augments, enemies, levels ...).
    /// The text id is the stable identity; the display name is the English in-game name from the GDD.
    /// </summary>
    public abstract class ContentDefinition : ScriptableObject
    {
        private static readonly Regex IdPattern = new Regex(@"^[a-z]+(\.[a-z0-9_]+)+$", RegexOptions.CultureInvariant);

        [SerializeField, Tooltip("Stable text id, lower case with dots, e.g. weapon.pea_shooter. Never change it after release.")]
        private string id;

        [SerializeField, Tooltip("English name shown in game.")]
        private string displayName;

        [SerializeField, TextArea(2, 6), Tooltip("English description shown in game.")]
        private string description;

        [SerializeField, Tooltip("Icon in the HUD and on level-up cards. Optional: without one the UI shows a placeholder tile with the initials.")]
        private Sprite icon;

        private ContentId cachedId;
        private string cachedIdSource;

        public string TextId => id;

        public string DisplayName => displayName;

        public string Description => description;

        public Sprite Icon => icon;

        public ContentId Id
        {
            get
            {
                if (!ReferenceEquals(cachedIdSource, id))
                {
                    cachedId = ContentId.FromString(id);
                    cachedIdSource = id;
                }

                return cachedId;
            }
        }

        /// <summary>
        /// Adds a message for every problem with this definition. Subclasses call the base implementation first.
        /// Used by the editor validator; never called in a build.
        /// </summary>
        public virtual void CollectValidationErrors(List<string> errors)
        {
            if (string.IsNullOrEmpty(id))
            {
                errors.Add("Id is empty.");
            }
            else if (!IdPattern.IsMatch(id))
            {
                errors.Add($"Id '{id}' must be lower case words separated by dots, e.g. weapon.pea_shooter.");
            }

            if (string.IsNullOrWhiteSpace(displayName))
            {
                errors.Add("Display name is empty.");
            }
        }

#if UNITY_EDITOR
        /// <summary>Editor-only setup used by project setup tools.</summary>
        public void EditorSetIdentity(string textId, string englishName)
        {
            id = textId;
            displayName = englishName;
        }
#endif
    }
}
