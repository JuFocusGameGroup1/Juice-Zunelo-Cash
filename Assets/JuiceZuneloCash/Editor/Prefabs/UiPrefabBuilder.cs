using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using JuiceZuneloCash.Runtime.Art;
using JuiceZuneloCash.Runtime.Bootstrap;
using JuiceZuneloCash.Runtime.Board;
using JuiceZuneloCash.Runtime.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace JuiceZuneloCash.EditorTools
{
    /// <summary>
    /// Writes the UI prefabs under Assets/JuiceZuneloCash/UI from the layouts in <see cref="UiLayouts"/>:
    /// every screen, popup and the GameBoot prefab that nests the board, the canvas and the popup
    /// references. After the first run the prefabs are the source of truth — edit them in the
    /// editor. "Create Missing" never touches existing prefabs; "Regenerate All" replaces them
    /// (with a confirmation) and is only for starting over from the layout code.
    /// </summary>
    public static class UiPrefabBuilder
    {
        public const string Folder = "Assets/JuiceZuneloCash/UI";
        public const string GameBootPrefabPath = Folder + "/GameBoot.prefab";

        /// <summary>The popups that insist on a choice: tapping the backdrop must not close them.</summary>
        private static readonly string[] ChoicePopups = { "FailPopup", "LevelUpPopup", "LuckyBonusPopup", "TutorialPopup", "LevelStartHintPopup" };

        [MenuItem("Juice Zunelo Cash/Create Missing UI Prefabs", false, 20)]
        public static void CreateMissingMenu()
        {
            Run(false);
        }

        [MenuItem("Juice Zunelo Cash/Regenerate All UI Prefabs...", false, 21)]
        public static void RegenerateMenu()
        {
            bool confirmed = !File.Exists(GameBootPrefabPath) || EditorUtility.DisplayDialog(
                "Regenerate all UI prefabs",
                "This replaces every UI prefab under " + Folder + " with the layout code's version. " +
                "Edits made to the prefabs in the editor are lost. Continue?",
                "Regenerate",
                "Cancel");
            if (confirmed)
            {
                Run(true);
            }
        }

        /// <summary>The GameBoot prefab, generating whatever is missing on the way.</summary>
        public static GameObject EnsureGameBootPrefab()
        {
            Run(false);
            return AssetDatabase.LoadAssetAtPath<GameObject>(GameBootPrefabPath);
        }

        /// <summary>Command-line entry: Unity -batchmode -quit -executeMethod JuiceZuneloCash.EditorTools.UiPrefabBuilder.GenerateHeadless</summary>
        public static void GenerateHeadless()
        {
            bool ok;
            try
            {
                ok = Run(true) == 0;
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                ok = false;
            }

            EditorApplication.Exit(ok ? 0 : 1);
        }

        /// <returns>Number of unassigned references in the prefabs (0 = all good).</returns>
        public static int Run(bool overwrite)
        {
            GameArt library = GameArtBuilder.GetOrCreateLibrary();
            if (!AssetDatabase.IsValidFolder(Folder) && !Directory.Exists(Folder))
            {
                string parent = Path.GetDirectoryName(Folder).Replace('\\', '/');
                AssetDatabase.CreateFolder(parent, Path.GetFileName(Folder));
            }

            Scene scene = SceneManager.GetActiveScene();
            bool wasDirty = scene.isDirty;
            var prefabs = new Dictionary<string, GameObject>();

            Save("GameScreen", overwrite, library, prefabs, art => UiLayouts.GameScreen(art));
            Save("TargetBubble", overwrite, library, prefabs, art => UiLayouts.TargetBubble(art));
            Save("HistoryRow", overwrite, library, prefabs, art => UiLayouts.HistoryRow(art));
            Save("SplashScreen", overwrite, library, prefabs, art => UiLayouts.SplashScreen(art));
            Save("TransitionScreen", overwrite, library, prefabs, art => UiLayouts.TransitionScreen(art));
            Save("WithdrawScreen", overwrite, library, prefabs, art => WithdrawScreen(art, prefabs["HistoryRow"]));
            Save("DebugPanel", overwrite, library, prefabs, _ => UiLayouts.DebugPanel());
            Save("FailPopup", overwrite, library, prefabs, art => UiLayouts.FailPopup(art));
            Save("RestartPopup", overwrite, library, prefabs, art => UiLayouts.RestartPopup(art));
            Save("SettingsPopup", overwrite, library, prefabs, art => UiLayouts.SettingsPopup(art));
            Save("LevelUpPopup", overwrite, library, prefabs, art => UiLayouts.LevelUpPopup(art));
            Save("LuckyBonusPopup", overwrite, library, prefabs, art => UiLayouts.LuckyBonusPopup(art));
            Save("TutorialPopup", overwrite, library, prefabs, art => UiLayouts.TutorialPopup(art));
            Save("LevelStartHintPopup", overwrite, library, prefabs, art => UiLayouts.LevelStartHintPopup(art));
            Save("AdOfferPopup", overwrite, library, prefabs, art => UiLayouts.AdOfferPopup(art));
            Save("InfoPopup", overwrite, library, prefabs, art => UiLayouts.InfoPopup(art));
            Save("NoNetworkPopup", overwrite, library, prefabs, art => UiLayouts.NoNetworkPopup(art));
            Save("GameBoot", overwrite, library, prefabs, art => GameBoot(art, prefabs));

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            int missing = 0;
            foreach (KeyValuePair<string, GameObject> entry in prefabs)
            {
                missing += CountMissingReferences(entry.Value, entry.Key);
            }

            missing += PopupValidator.Validate(prefabs["GameBoot"]);

            if (missing > 0)
            {
                Debug.LogError("[Juice Zunelo Cash] UI prefabs are in place, but " + missing + " reference(s) in them are unassigned (see the lines above).");
            }
            else
            {
                Debug.Log("[Juice Zunelo Cash] UI prefabs complete: " + prefabs.Count + " under " + Folder + ", every view reference assigned.");
            }

            if (!wasDirty && scene.IsValid() && scene.isDirty)
            {
                // Only the temporary build objects dirtied it.
                ClearSceneDirty(scene);
            }

            return missing;
        }

        /// <summary>
        /// Unity flags the active scene as changed the moment a temporary build object is created in
        /// it. After those are gone, take the flag back off, so nobody saves a scene that did not change.
        /// </summary>
        private static void ClearSceneDirty(Scene scene)
        {
            MethodInfo markClean = typeof(EditorSceneManager).GetMethod("MarkSceneClean", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            if (markClean != null)
            {
                markClean.Invoke(null, new object[] { scene });
            }
            else
            {
                Debug.LogWarning("[Juice Zunelo Cash] Scene '" + scene.name + "' shows unsaved changes although nothing in it changed — only the temporary build objects passed through it.");
            }
        }

        private static void Save(string name, bool overwrite, GameArt library, Dictionary<string, GameObject> prefabs, Func<GameArt, GameObject> layout)
        {
            string path = Folder + "/" + name + ".prefab";
            if (!overwrite && File.Exists(path))
            {
                GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (existing != null)
                {
                    prefabs[name] = existing;
                    return;
                }
            }

            GameObject root = layout(library);
            if (Array.IndexOf(ChoicePopups, name) >= 0)
            {
                var view = new SerializedObject(root.GetComponent<PopupView>());
                view.FindProperty("_closeOnBackdrop").boolValue = false;
                view.ApplyModifiedPropertiesWithoutUndo();
            }

            GameObject saved;
            try
            {
                saved = PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }

            if (saved == null)
            {
                throw new InvalidOperationException("Saving " + path + " failed.");
            }

            prefabs[name] = saved;
            Debug.Log("[Juice Zunelo Cash] Wrote " + path + ".");
        }

        private static GameObject WithdrawScreen(GameArt art, GameObject historyRowPrefab)
        {
            GameObject root = UiLayouts.WithdrawScreen(art);
            // The record rows are instantiated from HistoryRow.prefab.
            UiBuilder.SetField(root.GetComponent<WithdrawScreen>(), "_historyRowPrefab", historyRowPrefab.GetComponent<HistoryRow>());
            return root;
        }

        /// <summary>GameBoot.prefab: the composition root with the board, the canvas and every screen nested.</summary>
        private static GameObject GameBoot(GameArt library, Dictionary<string, GameObject> prefabs)
        {
            var root = new GameObject("GameBoot");
            GameBoot boot = root.AddComponent<GameBoot>();
            boot.AssignArt(library);

            var boardObject = new GameObject("Board");
            boardObject.transform.SetParent(root.transform, false);
            BoardController board = boardObject.AddComponent<BoardController>();
            BoardVfxBuilder.Configure(board);
            UiBuilder.SetField(boot, "_board", board);

            var uiObject = new GameObject("UI");
            uiObject.transform.SetParent(root.transform, false);
            GameUI ui = uiObject.AddComponent<GameUI>();

            // Canvas: 540×1080 design px, width-fit on tall screens (GameUI switches the match mode at run time).
            RectTransform canvasRect = UiBuilder.Fill("UICanvas", uiObject.transform);
            Canvas canvas = canvasRect.gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            CanvasScaler scaler = canvasRect.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(540f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0f;
            canvasRect.gameObject.AddComponent<GraphicRaycaster>();

            RectTransform designRoot = UiBuilder.Rect("DesignRoot", canvasRect, 270f, 0f, 540f, 1080f);
            designRoot.anchorMin = designRoot.anchorMax = Vector2.zero;
            designRoot.pivot = new Vector2(0.5f, 0f);
            designRoot.anchoredPosition = new Vector2(270f, 0f);

            RectTransform gameScreen = Nested("GameScreen", designRoot, prefabs);
            RectTransform withdraw = Nested("WithdrawScreen", designRoot, prefabs);
            RectTransform debugPanel = Nested("DebugPanel", designRoot, prefabs);
            RectTransform targetBubble = Nested("TargetBubble", designRoot, prefabs);

            // Popups open above every screen: the manager sits on the design root's last child.
            RectTransform popups = UiBuilder.Fill("Popups", designRoot);
            PopupManager popupManager = popups.gameObject.AddComponent<PopupManager>();

            var eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            eventSystem.transform.SetParent(root.transform, false);

            UiBuilder.SetField(ui, "_canvas", canvas);
            UiBuilder.SetField(ui, "_scaler", scaler);
            UiBuilder.SetField(ui, "_designRoot", designRoot);
            UiBuilder.SetField(ui, "_gameScreen", gameScreen.GetComponent<GameScreen>());
            UiBuilder.SetField(ui, "_withdraw", withdraw.GetComponent<WithdrawScreen>());
            UiBuilder.SetField(ui, "_debug", debugPanel.GetComponent<DebugPanel>());
            UiBuilder.SetField(ui, "_targetBubble", targetBubble.GetComponent<TargetBubble>());
            UiBuilder.SetField(ui, "_popups", popupManager);
            UiBuilder.SetField(popupManager, "_failPopup", View<FailPopup>("FailPopup", prefabs));
            UiBuilder.SetField(popupManager, "_restartPopup", View<RestartPopup>("RestartPopup", prefabs));
            UiBuilder.SetField(popupManager, "_settingsPopup", View<SettingsPopup>("SettingsPopup", prefabs));
            UiBuilder.SetField(popupManager, "_levelUpPopup", View<RewardPopup>("LevelUpPopup", prefabs));
            UiBuilder.SetField(popupManager, "_luckyBonusPopup", View<RewardPopup>("LuckyBonusPopup", prefabs));
            UiBuilder.SetField(popupManager, "_tutorialPopup", View<TutorialPopup>("TutorialPopup", prefabs));
            UiBuilder.SetField(popupManager, "_levelStartHintPopup", View<LevelStartHintPopup>("LevelStartHintPopup", prefabs));
            UiBuilder.SetField(popupManager, "_adOfferPopup", View<AdOfferPopup>("AdOfferPopup", prefabs));
            UiBuilder.SetField(popupManager, "_infoPopup", View<InfoPopup>("InfoPopup", prefabs));
            UiBuilder.SetField(popupManager, "_noNetworkPopup", View<NoNetworkPopup>("NoNetworkPopup", prefabs));
            UiBuilder.SetField(ui, "_splashScreen", View<SplashScreen>("SplashScreen", prefabs));
            UiBuilder.SetField(ui, "_transitionScreen", View<TransitionScreen>("TransitionScreen", prefabs));
            UiBuilder.SetField(boot, "_ui", ui);
            return root;
        }

        /// <summary>An instance of an already saved prefab, nested under the design root.</summary>
        private static RectTransform Nested(string name, Transform parent, Dictionary<string, GameObject> prefabs)
        {
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefabs[name]);
            instance.name = name;
            instance.transform.SetParent(parent, false);
            return (RectTransform)instance.transform;
        }

        private static T View<T>(string name, Dictionary<string, GameObject> prefabs) where T : Component
        {
            T view = prefabs[name].GetComponent<T>();
            if (view == null)
            {
                throw new InvalidOperationException(name + ".prefab has no " + typeof(T).Name + " on its root.");
            }

            return view;
        }

        /// <summary>
        /// Every serialized reference on the prefab's views must point at something, except the
        /// chain reward pills below tier 9, which do not exist on purpose.
        /// </summary>
        public static int CountMissingReferences(GameObject prefab, string name)
        {
            int missing = 0;
            foreach (UiView view in prefab.GetComponentsInChildren<UiView>(true))
            {
                var serialized = new SerializedObject(view);
                SerializedProperty property = serialized.GetIterator();
                bool enterChildren = true;
                while (property.NextVisible(enterChildren))
                {
                    enterChildren = false;
                    if (property.propertyType == SerializedPropertyType.ObjectReference && property.isArray)
                    {
                        for (int i = 0; i < property.arraySize; i++)
                        {
                            if (property.GetArrayElementAtIndex(i).objectReferenceValue == null && !IsOptional(property.propertyPath, i))
                            {
                                Report(name, view, property.propertyPath + "[" + i + "]");
                                missing++;
                            }
                        }
                    }
                    else if (property.propertyType == SerializedPropertyType.ObjectReference && property.objectReferenceValue == null)
                    {
                        Report(name, view, property.propertyPath);
                        missing++;
                    }
                }
            }

            return missing;
        }

        private static bool IsOptional(string path, int index)
        {
            // 合成链展示: only the rewarded tiers 9–16 carry a 金额标注.
            return (path == "_chainRewardPills" || path == "_chainRewardTexts") && index < 8;
        }

        private static void Report(string prefab, UnityEngine.Object view, string field)
        {
            Debug.LogError("[Juice Zunelo Cash] " + prefab + ": " + view.GetType().Name + "." + field + " is not assigned.");
        }
    }
}
