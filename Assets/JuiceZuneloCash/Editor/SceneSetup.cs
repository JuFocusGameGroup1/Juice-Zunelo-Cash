using JuiceZuneloCash.Runtime.Art;
using JuiceZuneloCash.Runtime.Bootstrap;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace JuiceZuneloCash.EditorTools
{
    /// <summary>
    /// The scene needs exactly one instance of GameBoot.prefab — the board, the canvas with every
    /// screen and the EventSystem — with the art library assigned. Set Up Scene puts it there,
    /// replacing a GameBoot that is not the prefab (from before the UI was prefabs) in place.
    /// </summary>
    public static class SceneSetup
    {
        private const string SaveKey = "juice.zunelo.cash.save";

        [MenuItem("Juice Zunelo Cash/Set Up Scene", false, 0)]
        public static void SetUpScene()
        {
            GameObject prefab = UiPrefabBuilder.EnsureGameBootPrefab();
            Scene scene = SceneManager.GetActiveScene();
            bool wasDirty = scene.isDirty;
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Set Up Juice Zunelo Cash");
            int replaced = 0;

            GameBoot keep = null;
            foreach (GameBoot boot in Object.FindObjectsOfType<GameBoot>(true))
            {
                if (keep == null && IsPrefabInstance(boot.gameObject, prefab))
                {
                    keep = boot;
                    continue;
                }

                if (keep == null)
                {
                    // Same name, parent and transform as the object it replaces.
                    Transform old = boot.transform;
                    GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                    instance.name = old.name;
                    instance.transform.SetParent(old.parent, false);
                    instance.transform.localPosition = old.localPosition;
                    instance.transform.localRotation = old.localRotation;
                    Undo.RegisterCreatedObjectUndo(instance, "Set Up Juice Zunelo Cash");
                    keep = instance.GetComponent<GameBoot>();
                    replaced++;
                }

                Undo.DestroyObjectImmediate(boot.gameObject);
            }

            if (keep == null)
            {
                GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                Undo.RegisterCreatedObjectUndo(instance, "Set Up Juice Zunelo Cash");
                keep = instance.GetComponent<GameBoot>();
            }

            Undo.CollapseUndoOperations(undoGroup);

            GameArt library = GameArtBuilder.GetOrCreateLibrary();
            if (keep.Art != library)
            {
                keep.AssignArt(library);
            }

            Selection.activeGameObject = keep.gameObject;
            if (!wasDirty && !string.IsNullOrEmpty(scene.path))
            {
                EditorSceneManager.SaveScene(scene);
            }
            else
            {
                // The scene had changes of its own before this; leave saving to the user.
                EditorSceneManager.MarkSceneDirty(scene);
            }

            Debug.Log("[Juice Zunelo Cash] Scene '" + scene.name + "' " + (replaced > 0 ? "now holds" : "already holds")
                      + " GameBoot.prefab (board + UI + EventSystem) with the art library assigned"
                      + (wasDirty ? " — save the scene when you are ready." : ".") + " Press Play.");
        }

        private static bool IsPrefabInstance(GameObject target, GameObject prefab)
        {
            return PrefabUtility.IsPartOfPrefabInstance(target)
                   && PrefabUtility.GetCorrespondingObjectFromSource(target) == prefab;
        }

        [MenuItem("Juice Zunelo Cash/Delete Save (PlayerPrefs)", false, 50)]
        public static void DeleteSave()
        {
            if (!PlayerPrefs.HasKey(SaveKey))
            {
                Debug.Log("[Juice Zunelo Cash] No save found under " + SaveKey + ".");
                return;
            }

            PlayerPrefs.DeleteKey(SaveKey);
            PlayerPrefs.Save();
            Debug.Log("[Juice Zunelo Cash] Save deleted.");
        }

        [MenuItem("Juice Zunelo Cash/Print Save", false, 51)]
        public static void PrintSave()
        {
            Debug.Log(PlayerPrefs.HasKey(SaveKey)
                ? PlayerPrefs.GetString(SaveKey, string.Empty)
                : "[Juice Zunelo Cash] No save found.");
        }
    }
}
