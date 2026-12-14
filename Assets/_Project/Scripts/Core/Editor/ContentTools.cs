using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Toypocalypse.Core.Editor
{
    /// <summary>Editor menus to rebuild the content database and validate all content.</summary>
    public static class ContentTools
    {
        private const string MenuRoot = "Toypocalypse/Content/";

        [MenuItem(MenuRoot + "Rebuild Content Database")]
        public static void RebuildDatabaseMenu()
        {
            ContentDatabase database = RebuildDatabase();
            if (database != null)
            {
                Debug.Log($"Content database rebuilt: {database.Definitions.Count} definitions.", database);
            }
        }

        [MenuItem(MenuRoot + "Validate All Content")]
        public static void ValidateAllMenu()
        {
            int problems = ValidateAll(logEachProblem: true);
            if (problems == 0)
            {
                Debug.Log("Content validation: no problems found.");
            }
            else
            {
                Debug.LogError($"Content validation: {problems} problem(s) found. See the errors above.");
            }
        }

        /// <summary>
        /// Collects every ContentDefinition asset into the project's single ContentDatabase.
        /// Returns null when no database asset exists yet.
        /// </summary>
        public static ContentDatabase RebuildDatabase()
        {
            string[] databaseGuids = AssetDatabase.FindAssets($"t:{nameof(ContentDatabase)}");
            if (databaseGuids.Length == 0)
            {
                return null;
            }

            if (databaseGuids.Length > 1)
            {
                Debug.LogError("More than one ContentDatabase asset exists. Keep exactly one.");
            }

            var database = AssetDatabase.LoadAssetAtPath<ContentDatabase>(AssetDatabase.GUIDToAssetPath(databaseGuids[0]));
            List<ContentDefinition> definitions = LoadAllDefinitions();

            bool changed = definitions.Count != database.Definitions.Count
                || definitions.Where((d, i) => database.Definitions[i] != d).Any();

            if (changed)
            {
                database.EditorSetDefinitions(definitions);
                EditorUtility.SetDirty(database);
                AssetDatabase.SaveAssetIfDirty(database);
            }

            return database;
        }

        /// <summary>Validates every definition and checks for duplicate ids. Returns the number of problems.</summary>
        public static int ValidateAll(bool logEachProblem)
        {
            int problems = 0;
            var errors = new List<string>();
            var seenIds = new Dictionary<uint, ContentDefinition>();

            foreach (ContentDefinition definition in LoadAllDefinitions())
            {
                errors.Clear();
                definition.CollectValidationErrors(errors);

                if (definition.Id.IsValid)
                {
                    if (seenIds.TryGetValue(definition.Id.Value, out ContentDefinition other))
                    {
                        errors.Add($"Id '{definition.TextId}' is also used by '{other.name}'.");
                    }
                    else
                    {
                        seenIds.Add(definition.Id.Value, definition);
                    }
                }

                if (errors.Count == 0)
                {
                    continue;
                }

                problems += errors.Count;
                if (logEachProblem)
                {
                    var message = new StringBuilder();
                    message.Append(definition.GetType().Name).Append(" '").Append(definition.name).Append("':");
                    foreach (string error in errors)
                    {
                        message.Append("\n  - ").Append(error);
                    }

                    Debug.LogError(message.ToString(), definition);
                }
            }

            return problems;
        }

        private static List<ContentDefinition> LoadAllDefinitions()
        {
            return AssetDatabase.FindAssets($"t:{nameof(ContentDefinition)}")
                .Select(guid => AssetDatabase.GUIDToAssetPath(guid))
                .Distinct()
                .OrderBy(path => path, System.StringComparer.Ordinal)
                .SelectMany(path => AssetDatabase.LoadAllAssetsAtPath(path))
                .OfType<ContentDefinition>()
                .ToList();
        }
    }

    /// <summary>Keeps the content database in sync when definitions are created, moved or deleted.</summary>
    internal sealed class ContentDatabaseSync : AssetPostprocessor
    {
        private static void OnPostprocessAllAssets(
            string[] importedAssets, string[] deletedAssets, string[] movedAssets, string[] movedFromAssetPaths)
        {
            bool relevant = deletedAssets.Any(IsAssetFile)
                || importedAssets.Concat(movedAssets).Any(IsContentDefinition);

            if (relevant)
            {
                // Defer: the asset database must not be modified while it is still importing.
                EditorApplication.delayCall += () => ContentTools.RebuildDatabase();
            }
        }

        private static bool IsAssetFile(string path) => path.EndsWith(".asset", System.StringComparison.OrdinalIgnoreCase);

        private static bool IsContentDefinition(string path)
        {
            return IsAssetFile(path) && typeof(ContentDefinition).IsAssignableFrom(AssetDatabase.GetMainAssetTypeAtPath(path));
        }
    }
}
