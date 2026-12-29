using System.Collections;
using JuiceZuneloCash.Runtime.Art;
using JuiceZuneloCash.Runtime.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace JuiceZuneloCash.Runtime.Bootstrap
{
    /// <summary>
    /// Drives LoadingScene: SplashScreen visuals over a full-screen beach background, a bar fed
    /// by both the minimum display time and the real async scene load progress, then hands off
    /// to the main scene (GameBoot). Also re-frames the design canvas like GameUI does.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class LoadingSceneController : MonoBehaviour
    {
        [Header("Target")]
        [Tooltip("主场景在 Build Settings 中的名称（默认 SampleScene；若改名 MainScene 可在此同步修改）")]
        [SerializeField] private string _mainSceneName = "SampleScene";

        [Header("UI References")]
        [SerializeField] private Canvas _canvas;
        [SerializeField] private CanvasScaler _scaler;
        [SerializeField] private RectTransform _designRoot;
        [SerializeField] private SplashScreen _splash;

        [Header("Timing")]
        [Tooltip("进度条至少推进到的最短时长（秒），避免加载太快一闪而过")]
        [SerializeField] private float _minimumDuration = 2.2f;
        [SerializeField] private float _fadeOutSeconds = 0.2f;

        private float _lastAspect = -1f;
        private Coroutine _loadingRoutine;

        public string MainSceneName
        {
            get { return _mainSceneName; }
            set { _mainSceneName = value; }
        }

        public float Progress { get; private set; }

        private void Awake()
        {
            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 0;
        }

        private void Start()
        {
            UpdateCanvasLayout(true);
            if (_splash != null)
            {
                _splash.SetProgress(0f);
            }

            LoadMainScene(_mainSceneName);
        }

        private void Update()
        {
            UpdateCanvasLayout(false);
        }

        public void LoadMainScene(string sceneName)
        {
            if (string.IsNullOrEmpty(sceneName))
            {
                Debug.LogError("[Juice Zunelo Cash] LoadingSceneController has no main scene name set.");
                return;
            }

            if (_loadingRoutine != null)
            {
                StopCoroutine(_loadingRoutine);
            }

            _loadingRoutine = StartCoroutine(RunLoading(sceneName));
        }

        private IEnumerator RunLoading(string sceneName)
        {
            // The first frame after scene start-up is often long; do not let it eat the bar.
            yield return null;

            if (!Application.CanStreamedLevelBeLoaded(sceneName))
            {
                Debug.LogError("[Juice Zunelo Cash] Cannot load scene '" + sceneName + "'. Add it to File → Build Settings → Scenes In Build.");
                _loadingRoutine = null;
                yield break;
            }

            AsyncOperation operation = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
            operation.allowSceneActivation = false;

            float elapsed = 0f;
            float shown = 0f;
            while (operation != null)
            {
                float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
                elapsed += dt;

                float timeProgress = _minimumDuration > 0f ? Mathf.Clamp01(elapsed / _minimumDuration) : 1f;
                float target = operation.progress >= 0.9f ? timeProgress : Mathf.Min(timeProgress, 0.85f);
                shown = Mathf.MoveTowards(shown, target, dt * 2f);
                Progress = shown;
                if (_splash != null)
                {
                    _splash.SetProgress(shown);
                }

                if (operation.progress >= 0.9f && elapsed >= _minimumDuration && shown >= 0.995f)
                {
                    break;
                }

                yield return null;
            }

            Progress = 1f;
            if (_splash != null)
            {
                _splash.SetProgress(1f);
            }

            CanvasGroup group = _splash != null ? _splash.GetComponent<CanvasGroup>() : null;
            if (group != null && _fadeOutSeconds > 0f)
            {
                float fade = 0f;
                while (fade < _fadeOutSeconds)
                {
                    fade += Time.unscaledDeltaTime;
                    group.alpha = 1f - Mathf.Clamp01(fade / _fadeOutSeconds);
                    yield return null;
                }
                group.alpha = 0f;
            }

            if (operation != null)
            {
                operation.allowSceneActivation = true;
            }

            yield return null;
            _loadingRoutine = null;
        }

        private void UpdateCanvasLayout(bool force)
        {
            if (_scaler == null || _canvas == null || _designRoot == null)
            {
                return;
            }

            float aspect = (float)Screen.width / Mathf.Max(1, Screen.height);
            if (!force && Mathf.Approximately(aspect, _lastAspect))
            {
                return;
            }

            _lastAspect = aspect;
            _scaler.matchWidthOrHeight = aspect < GameArt.DesignWidth / GameArt.DesignHeight ? 0f : 1f;
            _designRoot.anchorMin = _designRoot.anchorMax = new Vector2(0.5f, 0f);
            _designRoot.pivot = new Vector2(0.5f, 0f);
            _designRoot.sizeDelta = new Vector2(GameArt.DesignWidth, GameArt.DesignHeight);
            _designRoot.anchoredPosition = Vector2.zero;
            Canvas.ForceUpdateCanvases();
        }
    }
}
