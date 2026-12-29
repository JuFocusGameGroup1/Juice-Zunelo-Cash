using System.Collections.Generic;
using System.IO;
using JuiceZuneloCash.Runtime.Art;
using JuiceZuneloCash.Runtime.Bootstrap;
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
    /// Builds LoadingScene.unity (logo + beach background + loading bar over the SplashScreen
    /// prefab) and registers it first in Build Settings ahead of the main scene. The build runs
    /// in an additive scene and closes it afterwards, leaving the user's open scene untouched.
    /// </summary>
    public static class LoadingSceneSetup
    {
        public const string LoadingScenePath = "Assets/Scenes/LoadingScene.unity";
        public const string DefaultMainScenePath = "Assets/Scenes/SampleScene.unity";
        public const string PreferredMainScenePath = "Assets/Scenes/MainScene.unity";

        [MenuItem("Juice Zunelo Cash/Set Up Loading Scene", false, 1)]
        public static void SetUpLoadingScene()
        {
            Build();
        }

        public static string ResolveMainScenePath()
        {
            if (File.Exists(PreferredMainScenePath))
            {
                return PreferredMainScenePath;
            }

            return DefaultMainScenePath;
        }

        public static void Build()
        {
            string mainScenePath = ResolveMainScenePath();
            if (!File.Exists(mainScenePath))
            {
                throw new FileNotFoundException("Main scene not found at " + mainScenePath);
            }

            string mainSceneName = Path.GetFileNameWithoutExtension(mainScenePath);

            GameObject splashPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/JuiceZuneloCash/ABResources/UI/SplashScreen.prefab");
            if (splashPrefab == null)
            {
                string[] guids = AssetDatabase.FindAssets("SplashScreen t:Prefab");
                foreach (string guid in guids)
                {
                    string p = AssetDatabase.GUIDToAssetPath(guid);
                    if (Path.GetFileNameWithoutExtension(p) == "SplashScreen")
                    {
                        splashPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                        break;
                    }
                }
            }

            if (splashPrefab == null)
            {
                throw new FileNotFoundException("SplashScreen.prefab not found. Run Juice Zunelo Cash → Create Missing UI Prefabs first.");
            }

            GameArt art = GameArtBuilder.GetOrCreateLibrary();
            Scene previousScene = SceneManager.GetActiveScene();
            Scene loadingScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(loadingScene);

            try
            {
                var cameraGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
                cameraGo.tag = "MainCamera";
                Camera camera = cameraGo.GetComponent<Camera>();
                camera.orthographic = true;
                camera.orthographicSize = GameArt.DesignHeight * 0.5f / 100f;
                camera.transform.position = new Vector3(GameArt.DesignWidth * 0.5f / 100f, GameArt.DesignHeight * 0.5f / 100f, -10f);
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(0.49f, 0.8f, 0.95f, 1f);

                var eventSystemGo = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

                var canvasGo = new GameObject("LoadingCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                Canvas canvas = canvasGo.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 100;
                CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(GameArt.DesignWidth, GameArt.DesignHeight);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                scaler.matchWidthOrHeight = 0f;

                RectTransform canvasRect = (RectTransform)canvasGo.transform;
                UiBuilder.Pic("Background", canvasRect, art.Get(GameArt.LoadingBackground), 0f, 0f, GameArt.DesignWidth, GameArt.DesignHeight, true);
                Image background = canvasRect.Find("Background").GetComponent<Image>();
                RectTransform bgRect = background.rectTransform;
                bgRect.anchorMin = Vector2.zero;
                bgRect.anchorMax = Vector2.one;
                bgRect.offsetMin = Vector2.zero;
                bgRect.offsetMax = Vector2.zero;
                bgRect.anchoredPosition = Vector2.zero;

                var designGo = new GameObject("DesignRoot", typeof(RectTransform));
                designGo.transform.SetParent(canvasRect, false);
                var designRoot = designGo.GetComponent<RectTransform>();
                designRoot.anchorMin = designRoot.anchorMax = new Vector2(0.5f, 0f);
                designRoot.pivot = new Vector2(0.5f, 0f);
                designRoot.sizeDelta = new Vector2(GameArt.DesignWidth, GameArt.DesignHeight);
                designRoot.anchoredPosition = Vector2.zero;

                var splashInstance = (GameObject)PrefabUtility.InstantiatePrefab(splashPrefab, loadingScene);
                splashInstance.name = "SplashScreen";
                splashInstance.transform.SetParent(designRoot, false);
                var splashRt = (RectTransform)splashInstance.transform;
                splashRt.anchorMin = Vector2.zero;
                splashRt.anchorMax = Vector2.one;
                splashRt.offsetMin = Vector2.zero;
                splashRt.offsetMax = Vector2.zero;

                // Full-canvas background already draws bg_1; avoid a second stretched copy that would seam on tall screens.
                Image innerBg = splashInstance.GetComponent<Image>();
                if (innerBg != null)
                {
                    innerBg.enabled = false;
                }

                var splashView = splashInstance.GetComponent<SplashScreen>();
                splashView.SetProgress(0f);

                var controllerGo = new GameObject("LoadingController", typeof(LoadingSceneController));
                var controller = controllerGo.GetComponent<LoadingSceneController>();
                var so = new SerializedObject(controller);
                so.FindProperty("_mainSceneName").stringValue = mainSceneName;
                so.FindProperty("_canvas").objectReferenceValue = canvas;
                so.FindProperty("_scaler").objectReferenceValue = scaler;
                so.FindProperty("_designRoot").objectReferenceValue = designRoot;
                so.FindProperty("_splash").objectReferenceValue = splashView;
                so.ApplyModifiedPropertiesWithoutUndo();

                EditorSceneManager.MarkSceneDirty(loadingScene);
                EditorSceneManager.SaveScene(loadingScene, LoadingScenePath);
            }
            finally
            {
                if (loadingScene.IsValid() && loadingScene.isLoaded)
                {
                    EditorSceneManager.CloseScene(loadingScene, true);
                }

                if (previousScene.IsValid() && previousScene.isLoaded)
                {
                    SceneManager.SetActiveScene(previousScene);
                }
            }

            RegisterScenesInBuildSettings(LoadingScenePath, mainScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[Juice Zunelo Cash] Loading scene built at " + LoadingScenePath + ". Build Settings order: [0] " + LoadingScenePath + ", [1] " + mainScenePath + ". Main scene name: " + mainSceneName + ".");
        }

        private static void RegisterScenesInBuildSettings(string loadingPath, string mainPath)
        {
            var updated = new List<EditorBuildSettingsScene>
            {
                new EditorBuildSettingsScene(loadingPath, true),
                new EditorBuildSettingsScene(mainPath, true)
            };

            foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes)
            {
                if (scene.path != loadingPath && scene.path != mainPath)
                {
                    updated.Add(scene);
                }
            }

            EditorBuildSettings.scenes = updated.ToArray();
        }
    }
}
