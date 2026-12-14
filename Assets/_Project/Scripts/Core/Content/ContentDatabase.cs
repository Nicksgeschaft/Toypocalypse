using System.Collections.Generic;
using UnityEngine;

namespace Toypocalypse.Core
{
    /// <summary>
    /// Lists every content definition of the game. Built by the editor menu
    /// "Toypocalypse/Content/Rebuild Content Database" and loaded once at boot.
    /// </summary>
    [CreateAssetMenu(menuName = "Toypocalypse/Config/Content Database", fileName = "ContentDatabase")]
    public sealed class ContentDatabase : ScriptableObject
    {
        [SerializeField]
        private List<ContentDefinition> definitions = new List<ContentDefinition>();

        private Dictionary<ContentId, ContentDefinition> byId;

        public IReadOnlyList<ContentDefinition> Definitions => definitions;

        public bool IsInitialized => byId != null;

        /// <summary>
        /// Builds the lookup table. Logs an error for missing entries and duplicate ids
        /// and keeps the first definition of a duplicate.
        /// </summary>
        public void Initialize()
        {
            byId = new Dictionary<ContentId, ContentDefinition>(definitions.Count);

            for (int i = 0; i < definitions.Count; i++)
            {
                ContentDefinition definition = definitions[i];
                if (definition == null)
                {
                    Debug.LogError($"ContentDatabase: entry {i} is missing. Rebuild the content database.", this);
                    continue;
                }

                ContentId id = definition.Id;
                if (!id.IsValid)
                {
                    Debug.LogError($"ContentDatabase: '{definition.name}' has no id.", definition);
                    continue;
                }

                if (byId.TryGetValue(id, out ContentDefinition existing))
                {
                    Debug.LogError(
                        $"ContentDatabase: '{definition.name}' and '{existing.name}' share the id '{definition.TextId}' (or its hash).",
                        definition);
                    continue;
                }

                byId.Add(id, definition);
            }
        }

        public bool TryGet<T>(ContentId id, out T definition) where T : ContentDefinition
        {
            EnsureInitialized();

            if (byId.TryGetValue(id, out ContentDefinition found) && found is T typed)
            {
                definition = typed;
                return true;
            }

            definition = null;
            return false;
        }

        public T Get<T>(ContentId id) where T : ContentDefinition
        {
            if (TryGet(id, out T definition))
            {
                return definition;
            }

            throw new KeyNotFoundException($"ContentDatabase: no {typeof(T).Name} with {id}.");
        }

        /// <summary>Fills <paramref name="results"/> with every definition of type <typeparamref name="T"/>.</summary>
        public void GetAll<T>(List<T> results) where T : ContentDefinition
        {
            results.Clear();
            for (int i = 0; i < definitions.Count; i++)
            {
                if (definitions[i] is T typed)
                {
                    results.Add(typed);
                }
            }
        }

        private void EnsureInitialized()
        {
            if (byId == null)
            {
                Initialize();
            }
        }

        private void OnEnable()
        {
            // Asset reloads in the editor keep stale lookups otherwise.
            byId = null;
        }

#if UNITY_EDITOR
        public void EditorSetDefinitions(List<ContentDefinition> newDefinitions)
        {
            definitions = newDefinitions;
            byId = null;
        }
#endif
    }
}
