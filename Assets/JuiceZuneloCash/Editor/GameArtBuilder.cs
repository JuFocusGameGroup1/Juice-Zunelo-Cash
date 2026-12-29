using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using JuiceZuneloCash.Runtime.Art;
using JuiceZuneloCash.Runtime.Bootstrap;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace JuiceZuneloCash.EditorTools
{
    /// <summary>
    /// Keeps the GameArt library in sync with the slices folder and makes sure the GameBoot in the
    /// open scene points at it, so pressing Play works without manual asset wiring.
    /// </summary>
    public static class GameArtBuilder
    {
        public const string SpritesFolder = "Assets/JuiceZuneloCash/Art/Sprites";
        public const string LibraryPath = "Assets/JuiceZuneloCash/Art/GameArt.asset";

        [InitializeOnLoadMethod]
        private static void RegisterPlayModeHook()
        {
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;

            // Build the library as soon as the scripts have compiled, so entering Play mode only
            // has to assign it.
            EditorApplication.delayCall += () =>
            {
                if (!EditorApplication.isPlaying)
                {
                    GetOrCreateLibrary();
                }
            };
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.ExitingEditMode)
            {
                return;
            }

            GameBoot[] boots = UnityEngine.Object.FindObjectsOfType<GameBoot>();
            if (boots.Length == 0)
            {
                Debug.LogWarning("[Juice Zunelo Cash] No GameBoot in the open scene. Use the menu Juice Zunelo Cash → Set Up Scene first.");
                return;
            }

            GameArt library = GetOrCreateLibrary();
            foreach (GameBoot boot in boots)
            {
                if (boot.Art == null)
                {
                    boot.AssignArt(library);
                }
            }
        }

        [MenuItem("Juice Zunelo Cash/Rebuild Art Library", false, 10)]
        public static void RebuildMenu()
        {
            GameArt library = GetOrCreateLibrary();
            Debug.Log("[Juice Zunelo Cash] Art library rebuilt: " + library.Count + " sprites in " + LibraryPath + ".");
        }

        /// <summary>Rebuilds the library whenever a texture under the slices folder is imported.</summary>
        private sealed class SpritesPostprocessor : AssetPostprocessor
        {
            private static void OnPostprocessAllAssets(string[] importedAssets, string[] deletedAssets, string[] movedAssets, string[] movedFromAssetPaths)
            {
                bool touched = importedAssets.Concat(deletedAssets).Concat(movedAssets)
                    .Any(path => path.StartsWith(SpritesFolder + "/", StringComparison.Ordinal));
                if (touched && !EditorApplication.isPlaying)
                {
                    EditorApplication.delayCall += () => GetOrCreateLibrary();
                }
            }
        }

        public static GameArt GetOrCreateLibrary()
        {
            GameArt library = AssetDatabase.LoadAssetAtPath<GameArt>(LibraryPath);
            if (library == null)
            {
                library = ScriptableObject.CreateInstance<GameArt>();
                AssetDatabase.CreateAsset(library, LibraryPath);
            }

            List<GameArt.Entry> entries = AssetDatabase.FindAssets("t:Sprite", new[] { SpritesFolder })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Distinct()
                .OrderBy(path => Path.GetFileNameWithoutExtension(path), StringComparer.Ordinal)
                .Select(path => new GameArt.Entry
                {
                    Name = Path.GetFileNameWithoutExtension(path),
                    Sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path),
                })
                .ToList();

            bool changed = library.Count != entries.Count;
            if (!changed)
            {
                IReadOnlyList<GameArt.Entry> current = library.Entries;
                for (int i = 0; i < entries.Count; i++)
                {
                    if (current[i].Name != entries[i].Name || current[i].Sprite != entries[i].Sprite)
                    {
                        changed = true;
                        break;
                    }
                }
            }

            if (changed)
            {
                library.SetEntries(entries);
                EditorUtility.SetDirty(library);
                AssetDatabase.SaveAssets();
            }

            return library;
        }
    }
}
