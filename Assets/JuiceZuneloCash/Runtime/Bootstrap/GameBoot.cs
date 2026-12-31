using System;
using JuiceZuneloCash.Core.Analytics;
using JuiceZuneloCash.Core.Configuration;
using JuiceZuneloCash.Core.Random;
using JuiceZuneloCash.Core.Save;
using JuiceZuneloCash.Core.Services;
using JuiceZuneloCash.Core.Session;
using JuiceZuneloCash.Core.Withdraw;
using JuiceZuneloCash.Runtime.Art;
using JuiceZuneloCash.Runtime.Board;
using JuiceZuneloCash.Runtime.Services;
using JuiceZuneloCash.Runtime.UI;
using UnityEngine;
using UnityEngine.EventSystems;

namespace JuiceZuneloCash.Runtime.Bootstrap
{
    /// <summary>
    /// Composition root of GameBoot.prefab: builds the config and the services, starts the session
    /// and wires the board and the UI together. The prefab nests the board and the whole canvas
    /// (HUD, withdraw screen, debug panel, popup references); the scene only holds an instance of
    /// it (menu: Juice Zunelo Cash → Set Up Scene).
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class GameBoot : MonoBehaviour
    {
        [SerializeField] private BoardController _board;
        [SerializeField] private GameUI _ui;
        [SerializeField] private GameArt _art;
        [SerializeField] private float _autosaveSeconds = 5f;
        [SerializeField] private string _androidAnalyticsClass = "";
        [SerializeField] private string _androidAnalyticsMethod = "";

        private GameConfig _config;
        private DebugClock _clock;
        private MockAdService _ads;
        private PlayerPrefsSaveRepository _repository;
        private JuiceAnalytics _analytics;
        private UnityJuiceAnalytics _analyticsLifecycle;
        private Camera _camera;
        private float _autosaveTimer;
        private float _lastAspect = -1f;

        public GameArt Art => _art;

        public GameSession Session { get; private set; }

        public MockAdService Ads => _ads;

        public DebugClock Clock => _clock;

        public BoardController Board => _board;

        public GameUI Ui => _ui;

        public Camera Camera => _camera;

        public IAnalytics Analytics => _analytics;

        public JuiceAnalytics JuiceAnalytics => _analytics;

        public ISaveRepository Repository => _repository;

        public void AssignArt(GameArt art)
        {
            _art = art;
#if UNITY_EDITOR
            UnityEditor.EditorUtility.SetDirty(this);
#endif
        }

        private void Awake()
        {
            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 0;

            if (_art == null)
            {
                Debug.LogError("[Juice Zunelo Cash] GameBoot has no GameArt assigned. In the editor: menu Juice Zunelo Cash → Set Up Scene (or press Play once so the library is assigned automatically). For a build, the GameBoot prefab already references the library.");
            }

            // Both are nested in the prefab; the lookup only matters for a hand-built GameBoot.
            _ui = _ui != null ? _ui : GetComponentInChildren<GameUI>(true);
            if (_board == null || _ui == null)
            {
                Debug.LogError("[Juice Zunelo Cash] GameBoot has no Board or UI assigned. They are nested in GameBoot.prefab: in the editor use the menu Juice Zunelo Cash → Set Up Scene (it replaces a bare GameBoot with the prefab).");
            }

            _config = GameConfig.CreateDefault();
            _clock = new DebugClock(new SystemClock());
            _ads = new MockAdService();
            _repository = new PlayerPrefsSaveRepository();
            IAnalyticsTransport transport = !string.IsNullOrEmpty(_androidAnalyticsClass) && !string.IsNullOrEmpty(_androidAnalyticsMethod)
                ? new AndroidBuryPointTransport(_androidAnalyticsClass, _androidAnalyticsMethod)
                : (IAnalyticsTransport)new DebugAnalyticsTransport();
            _analytics = new JuiceAnalytics(
                transport,
                fakeMoneyProvider: () => Session != null ? Session.Wallet.Balance : 0d,
                withdrawMethodProvider: () => Session != null ? Session.Withdraw.Method.MethodType : "",
                levelInfoProvider: () =>
                {
                    if (Session == null)
                    {
                        return null;
                    }

                    LevelDisplayInfo display = Session.GetLevelDisplay();
                    return new Newtonsoft.Json.Linq.JObject
                    {
                        ["level_id"] = display.Level,
                        ["actual_level"] = Session.Levels.Level,
                        ["merge_count"] = Session.Levels.MergeCount,
                        ["target_level"] = display.TargetLevel,
                    };
                });
            AnalyticsHub.Current = _analytics;

            _camera = SetupCamera();
            EnsureEventSystem();
            StartSession(false);
            _analyticsLifecycle = gameObject.AddComponent<UnityJuiceAnalytics>();
            _analyticsLifecycle.Initialize(this);
            EnsureNativeWithdrawBridge();
        }

        private bool _bridgeEventsSubscribed;

        private void EnsureNativeWithdrawBridge()
        {
            GameObject bridgeGo = GameObject.Find(NativeWithdrawBridge.UnitySendMessageObjectName);
            if (bridgeGo == null)
            {
                bridgeGo = new GameObject(NativeWithdrawBridge.UnitySendMessageObjectName);
            }

            if (bridgeGo.GetComponent<AndroidToUnity>() == null)
            {
                bridgeGo.AddComponent<AndroidToUnity>();
            }

            if (_bridgeEventsSubscribed) return;
            NativeWithdrawBridge.BalanceFromNative += OnBridgeBalanceFromNative;
            NativeWithdrawBridge.WithdrawalStateChanged += OnBridgeWithdrawalStateChanged;
            NativeWithdrawBridge.WithdrawalTimeRewarded += OnBridgeWithdrawalTimeRewarded;
            NativeWithdrawBridge.WithdrawalAction += OnBridgeWithdrawalAction;
            _bridgeEventsSubscribed = true;
        }

        private void OnBridgeBalanceFromNative(double usd, string rawPayload)
        {
            if (Session != null)
            {
                Session.ApplyNativeBalanceFromNative(usd);
            }
        }

        private void OnBridgeWithdrawalStateChanged(int stage, int? completedCycles)
        {
            if (Session != null && Session.Withdraw.ConfirmNativeStage(stage, completedCycles))
            {
                Session.Save();
            }
        }

        private void OnBridgeWithdrawalTimeRewarded()
        {
            if (Session != null && Session.ReduceEligibilityByAd() > 0d)
            {
                _ui?.OnNativeWithdrawTimeChanged();
            }
        }

        private void OnBridgeWithdrawalAction(string action)
        {
            _ui?.OnNativeWithdrawAction(action);
        }

        private void OnDestroy()
        {
            if (_bridgeEventsSubscribed)
            {
                NativeWithdrawBridge.BalanceFromNative -= OnBridgeBalanceFromNative;
                NativeWithdrawBridge.WithdrawalStateChanged -= OnBridgeWithdrawalStateChanged;
                NativeWithdrawBridge.WithdrawalTimeRewarded -= OnBridgeWithdrawalTimeRewarded;
                NativeWithdrawBridge.WithdrawalAction -= OnBridgeWithdrawalAction;
                _bridgeEventsSubscribed = false;
            }

            if (ReferenceEquals(AnalyticsHub.Current, _analytics))
            {
                AnalyticsHub.Current = null;
            }
        }

        /// <summary>Starts over from the stored save, or from scratch when <paramref name="ignoreSave"/> is set.</summary>
        public void RestartSession(bool ignoreSave)
        {
            StartSession(ignoreSave);
        }

        /// <summary>清除本地存档并直接开启全新存档（不先把当前旧会话 Save 回去），并立即落盘初始存档。</summary>
        public void ClearSaveAndRestart()
        {
            _repository.Delete();
            Session = GameSession.Start(_config, new SystemRandom(), _clock, _repository, _analytics, ignoreSave: true);
            _board.Initialize(Session, _camera, _art);
            _ui.Initialize(this);
            Session.Save();
            _autosaveTimer = 0f;
        }

        private void StartSession(bool ignoreSave)
        {
            if (Session != null)
            {
                Session.Save();
            }

            Session = GameSession.Start(_config, new SystemRandom(), _clock, _repository, _analytics, ignoreSave);
            _board.Initialize(Session, _camera, _art);
            _ui.Initialize(this);
            _autosaveTimer = 0f;
        }

        private void Update()
        {
            if (Session == null)
            {
                return;
            }

            // 累计在线游玩 only counts while the table is actually playable.
            if (_board.IsInputEnabled && !_ui.IsModalOpen)
            {
                Session.AddPlaySeconds(Time.unscaledDeltaTime);
            }

            if (Session.Tick())
            {
                _ui.Toast("Withdrawal review failed — you can resubmit it from the withdraw screen.");
            }

            if (Session.IsDirty)
            {
                _autosaveTimer += Time.unscaledDeltaTime;
                if (_autosaveTimer >= _autosaveSeconds)
                {
                    _autosaveTimer = 0f;
                    Session.Save();
                }
            }
        }

        private void LateUpdate()
        {
            FrameArtboard();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused)
            {
                SaveNow();
            }
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused)
            {
                SaveNow();
            }
        }

        private void OnApplicationQuit()
        {
            SaveNow();
        }

        private void SaveNow()
        {
            Session?.Save();
        }

        private Camera SetupCamera()
        {
            Camera camera = Camera.main;
            if (camera == null)
            {
                var cameraObject = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
                cameraObject.tag = "MainCamera";
                camera = cameraObject.GetComponent<Camera>();
            }

            camera.orthographic = true;
            camera.transform.rotation = Quaternion.identity;
            camera.transform.position = new Vector3(0f, 0f, -10f);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.49f, 0.8f, 0.95f, 1f);
            return camera;
        }

        /// <summary>
        /// The artboard is 540×1080 design pixels = 5.4×10.8 world units with its bottom-left at
        /// the origin. The camera always shows the full artboard: width-fit on tall screens (extra
        /// sky above), height-fit on wide ones (extra beach at the sides, covered by the board).
        /// </summary>
        private void FrameArtboard()
        {
            float aspect = (float)Screen.width / Mathf.Max(1, Screen.height);
            if (Mathf.Approximately(aspect, _lastAspect))
            {
                return;
            }

            _lastAspect = aspect;
            float width = Mathf.Max(GameArt.DesignWidth, GameArt.DesignHeight * aspect) / BoardSettings.PixelsPerUnit;
            float height = Mathf.Max(GameArt.DesignHeight, GameArt.DesignWidth / aspect) / BoardSettings.PixelsPerUnit;
            _camera.orthographicSize = height * 0.5f;
            _camera.transform.position = new Vector3(width * 0.5f, height * 0.5f, -10f);
            _board.FrameVisibleArea(width, height);
        }

        private static void EnsureEventSystem()
        {
            // The prefab brings its own EventSystem. EventSystem.current is only set once that
            // component's OnEnable has run — after this Awake (execution order -100) — so look
            // for the component instead of creating a second one.
            if (FindObjectOfType<EventSystem>() != null)
            {
                return;
            }

            var eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            DontDestroyOnLoad(eventSystem);
        }
    }
}
