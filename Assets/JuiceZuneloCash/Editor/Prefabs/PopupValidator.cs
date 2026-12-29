using System;
using JuiceZuneloCash.Runtime.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace JuiceZuneloCash.EditorTools
{
    /// <summary>
    /// Checks the popup setup of GameBoot.prefab: every popup prefab the PopupManager points at
    /// still has the nodes its view binds, the Popups node draws above the screens and GameUI
    /// reaches the manager. Meant for prefabs edited by hand — run it after renaming or moving a
    /// node in one. UiPrefabBuilder runs the same check after it (re)generates the prefabs.
    /// </summary>
    public static class PopupValidator
    {
        public const string GameBootPrefabPath = "Assets/JuiceZuneloCash/ABResources/UI/GameBoot.prefab";

        [MenuItem("Juice Zunelo Cash/Validate Popups", false, 30)]
        public static void ValidateMenu()
        {
            GameObject gameBoot = AssetDatabase.LoadAssetAtPath<GameObject>(GameBootPrefabPath);
            if (gameBoot == null)
            {
                Debug.LogError("[Juice Zunelo Cash] " + GameBootPrefabPath + " not found.");
                return;
            }

            Report(Validate(gameBoot));
        }

        /// <summary>Command-line entry: Unity -batchmode -executeMethod JuiceZuneloCash.EditorTools.PopupValidator.ValidateHeadless</summary>
        public static void ValidateHeadless()
        {
            int problems;
            try
            {
                GameObject gameBoot = AssetDatabase.LoadAssetAtPath<GameObject>(GameBootPrefabPath);
                problems = gameBoot == null ? Fail(GameBootPrefabPath + " not found.") : Validate(gameBoot);
                Report(problems);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                problems = 1;
            }

            EditorApplication.Exit(problems == 0 ? 0 : 1);
        }

        private static void Report(int problems)
        {
            if (problems == 0)
            {
                Debug.Log("[Juice Zunelo Cash] Popups OK: every popup prefab resolves its nodes and draws above the screens.");
            }
            else
            {
                Debug.LogError("[Juice Zunelo Cash] " + problems + " popup problem(s) — see the lines above.");
            }
        }

        /// <summary>Checks the prefab asset. Every problem is logged as an error.</summary>
        /// <returns>Number of problems.</returns>
        public static int Validate(GameObject gameBootPrefab)
        {
            if (gameBootPrefab == null)
            {
                return Fail("no GameBoot prefab to check.");
            }

            PopupManager manager = gameBootPrefab.GetComponentInChildren<PopupManager>(true);
            if (manager == null)
            {
                return Fail(AssetDatabase.GetAssetPath(gameBootPrefab) + ": no PopupManager under the design root.");
            }

            int problems = 0;

            // Popups cover the screens only while their node is the design root's last child.
            Transform layer = manager.transform;
            Transform designRoot = layer.parent;
            if (designRoot == null || layer.GetSiblingIndex() != designRoot.childCount - 1)
            {
                problems += Fail(PathOf(designRoot) + ": '" + layer.name + "' must be the last child, above every screen.");
            }

            GameUI ui = gameBootPrefab.GetComponentInChildren<GameUI>(true);
            if (ui == null || new SerializedObject(ui).FindProperty("_popups")?.objectReferenceValue != manager)
            {
                problems += Fail("GameUI does not point at the PopupManager on '" + PathOf(layer) + "'.");
            }

            var serialized = new SerializedObject(manager);
            SerializedProperty property = serialized.GetIterator();
            bool enterChildren = true;
            while (property.NextVisible(enterChildren))
            {
                enterChildren = false;
                if (property.propertyType != SerializedPropertyType.ObjectReference)
                {
                    continue;
                }

                PopupView popup = property.objectReferenceValue as PopupView;
                if (popup == null)
                {
                    if (property.objectReferenceValue == null)
                    {
                        problems += Fail(PathOf(layer) + ": PopupManager." + property.propertyPath + " is not assigned.");
                    }

                    continue;
                }

                problems += ValidatePopup(popup);
            }

            return problems;
        }

        private static int ValidatePopup(PopupView popup)
        {
            string path = AssetDatabase.GetAssetPath(popup);
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                int missing = 0;
                Application.LogCallback count = (message, stackTrace, type) =>
                {
                    // UiView.Find reports every node it cannot find as a warning.
                    if (type == LogType.Warning)
                    {
                        missing++;
                    }
                };
                Application.logMessageReceived += count;
                try
                {
                    root.GetComponent<PopupView>().CollectReferences();
                }
                finally
                {
                    Application.logMessageReceived -= count;
                }

                // Without a raycast target on the root a tap would fall through to the HUD behind the popup.
                Graphic shield = root.GetComponent<Graphic>();
                if (shield == null || !shield.raycastTarget)
                {
                    missing += Fail(path + ": the root has no Image that stops clicks (raycastTarget off or missing).");
                }

                if (missing > 0)
                {
                    Debug.LogError("[Juice Zunelo Cash] " + path + ": " + missing + " problem(s).");
                }
                else
                {
                    Debug.Log("[Juice Zunelo Cash] " + System.IO.Path.GetFileName(path) + ": OK, tap on the backdrop closes it: " + (popup.CloseOnBackdrop ? "on" : "off"));
                }

                return missing;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static int Fail(string message)
        {
            Debug.LogError("[Juice Zunelo Cash] " + message);
            return 1;
        }

        private static string PathOf(Transform node)
        {
            string path = node != null ? node.name : "<no parent>";
            for (Transform parent = node != null ? node.parent : null; parent != null; parent = parent.parent)
            {
                path = parent.name + "/" + path;
            }

            return path;
        }
    }
}
