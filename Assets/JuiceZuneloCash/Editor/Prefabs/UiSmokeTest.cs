using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using JuiceZuneloCash.Core.Items;
using JuiceZuneloCash.Core.Session;
using JuiceZuneloCash.Core.Withdraw;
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
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace JuiceZuneloCash.EditorTools
{
    /// <summary>
    /// Plays the prefab UI end to end — splash, tutorial, HUD, every popup, the withdraw screen,
    /// the transition, the debug panel — the way the player reaches them, and saves a picture of
    /// every step. For a batchmode Unity on a copy of the project (the editor that has the project
    /// open holds its lock):
    /// <code>
    /// Unity -batchmode -screen-width 1080 -screen-height 2160 -projectPath &lt;copy&gt;
    ///        -executeMethod JuiceZuneloCash.EditorTools.UiSmokeTest.RunHeadless -logFile &lt;file&gt;
    /// </code>
    /// The editor exits with 0 when no check failed and nothing logged an error or exception.
    /// </summary>
    [InitializeOnLoad]
    public static class UiSmokeTest
    {
        private const string ActiveKey = "JuiceZuneloCash.UiSmokeTest.Active";
        private const string OutputKey = "JuiceZuneloCash.UiSmokeTest.Output";
        private const string FailureKey = "JuiceZuneloCash.UiSmokeTest.Failures";
        private const string ScenePath = "Assets/Scenes/SampleScene.unity";
        private const string SaveKey = "juice.zunelo.cash.save";
        private const int Width = 1080;
        private const int Height = 2160;
        private const float TimeoutSeconds = 180f;

        private enum Phase
        {
            Wait,
            Settle,
        }

        private sealed class Step
        {
            public string Name;
            public float Settle;
            public Action Act;
            public Func<string> Check;
        }

        private static readonly List<Step> Steps = new List<Step>();
        private static int index;
        private static Phase phase;
        private static double due;
        private static float started;
        private static RenderTexture captureTarget;
        private static float unscaledAtStart;
        private static float realAtStart;
        private static int failures;
        private static int loggedProblems;

        // The class is rebuilt on every domain reload (entering play mode is one), so the test's
        // state lives in SessionState and the report goes straight to a file.
        static UiSmokeTest()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            if (SessionState.GetBool(ActiveKey, false))
            {
                Application.logMessageReceived += OnLog;
            }
        }

        public static void RunHeadless()
        {
            string output = Path.GetFullPath(Environment.GetEnvironmentVariable("JZC_SMOKE_OUTPUT")
                                             ?? Path.Combine(Path.GetTempPath(), "jzc_smoke"));
            Directory.CreateDirectory(output);
            foreach (string picture in Directory.GetFiles(output, "*.png"))
            {
                File.Delete(picture);
            }

            string report = Path.Combine(output, "report.txt");
            File.WriteAllText(report, string.Empty);
            SessionState.SetString(OutputKey, output);
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetInt(FailureKey, 0);
            Application.logMessageReceived += OnLog;

            // A new game, so the tutorial and the level hint show as they do on first launch.
            PlayerPrefs.DeleteKey(SaveKey);
            int missing = UiPrefabBuilder.Run(true);
            Line("prefabs written, unassigned references: " + missing);
            if (missing > 0)
            {
                EditorApplication.Exit(1);
                return;
            }

            // The scene as the menu leaves it: GameBoot.prefab instanced by the real menu code.
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            SceneSetup.SetUpScene();
            GameBoot[] boots = Object.FindObjectsOfType<GameBoot>(true);
            bool instanced = boots.Length == 1 && PrefabUtility.IsPartOfPrefabInstance(boots[0].gameObject);
            Line("scene '" + ScenePath + "': GameBoot objects " + boots.Length + ", prefab instance " + instanced);
            if (!instanced)
            {
                EditorApplication.Exit(1);
                return;
            }

            // Opened directly, without LoadingScene: the splash belongs to that scene now.
            EditorApplication.EnterPlaymode();
        }

        // ---- Driver -------------------------------------------------------------

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (!SessionState.GetBool(ActiveKey, false))
            {
                return;
            }

            switch (state)
            {
                case PlayModeStateChange.EnteredPlayMode:
                    Begin();
                    break;
                case PlayModeStateChange.ExitingPlayMode:
                    EditorApplication.update -= Tick;
                    int total = failures + loggedProblems;
                    Line("leaving play mode: " + failures + " failed check(s), " + loggedProblems + " error(s) in the log — "
                         + (total == 0 ? "PASSED" : "FAILED"));
                    break;
                case PlayModeStateChange.EnteredEditMode:
                    // Leaving play mode may reload the domain: the count was kept in SessionState.
                    EditorApplication.Exit(SessionState.GetInt(FailureKey, 1));
                    break;
            }
        }

        private static void Begin()
        {
            Line("play mode: screen " + Screen.width + "×" + Screen.height + ", " + SystemInfo.graphicsDeviceType);
            unscaledAtStart = Time.unscaledTime;
            realAtStart = Time.realtimeSinceStartup;
            BindCanvasToCamera();
            Board.FrameVisibleArea(GameArt.DesignWidth / BoardSettings.PixelsPerUnit, GameArt.DesignHeight / BoardSettings.PixelsPerUnit);
            Steps.Clear();
            BuildSteps();
            index = 0;
            phase = Phase.Wait;
            // The splash's first frames are still being laid out; 0.45 s in it is fully up (it lasts 1.2 s).
            due = EditorApplication.timeSinceStartup + 0.45;
            started = Time.realtimeSinceStartup;
            EditorApplication.update += Tick;
        }

        private static void Tick()
        {
            try
            {
                Advance();
            }
            catch (Exception exception)
            {
                Fail("driver stopped at step " + (index < Steps.Count ? Steps[index].Name : "end") + ": " + Unwrap(exception).Message);
                EditorApplication.update -= Tick;
                EditorApplication.ExitPlaymode();
            }
        }

        private static void Advance()
        {
            // The camera shows the artboard as a 1080×2160 phone does. GameBoot frames it from the
            // (fake) screen aspect, which stays the same all run: put it back on every tick.
            Boot.Camera.transform.position = new Vector3(
                GameArt.DesignWidth * 0.5f / BoardSettings.PixelsPerUnit, GameArt.DesignHeight * 0.5f / BoardSettings.PixelsPerUnit, -10f);
            if (Time.realtimeSinceStartup - started > TimeoutSeconds)
            {
                Fail("timeout after " + TimeoutSeconds + " s at step " + (index < Steps.Count ? Steps[index].Name : "end"));
                EditorApplication.update -= Tick;
                EditorApplication.ExitPlaymode();
                return;
            }

            double now = EditorApplication.timeSinceStartup;
            if (phase == Phase.Wait)
            {
                if (now < due)
                {
                    return;
                }

                if (index >= Steps.Count)
                {
                    EditorApplication.update -= Tick;
                    EditorApplication.ExitPlaymode();
                    return;
                }

                Step step = Steps[index];
                try
                {
                    step.Act?.Invoke();
                }
                catch (Exception exception)
                {
                    Fail(step.Name + ": action threw " + Unwrap(exception).Message);
                }

                phase = Phase.Settle;
                due = now + step.Settle;
                return;
            }

            if (now >= due)
            {
                Step step = Steps[index];
                phase = Phase.Wait;
                Capture(step.Name, () =>
                {
                    try
                    {
                        string error = step.Check?.Invoke();
                        if (!string.IsNullOrEmpty(error))
                        {
                            Fail(step.Name + ": " + error);
                        }
                    }
                    catch (Exception exception)
                    {
                        Fail(step.Name + ": check threw " + Unwrap(exception).Message);
                    }

                    index++;
                    due = EditorApplication.timeSinceStartup + 0.1;
                });
            }
        }

        // ---- The walk ----------------------------------------------------------------

        private static void BuildSteps()
        {
            bool musicBefore = false;
            int hammersBefore = 0;
            int bombsBefore = 0;
            MergeElement cup = null;

            Add("00_start", 0f, null, () => Require(Object.FindObjectOfType<GameBoot>() != null && Object.FindObjectOfType<SplashScreen>() == null,
                                                 "GameBoot is not up, or a splash shows although LoadingScene was skipped"));

            Add("01_tutorial", 1.8f, () => Line("after the splash: unscaled time +" + (Time.unscaledTime - unscaledAtStart).ToString("F2")
                                                + " s, real time +" + (Time.realtimeSinceStartup - realAtStart).ToString("F2") + " s"),
                () => Require(Popup<TutorialPopup>() != null && Object.FindObjectOfType<SplashScreen>() == null, "TutorialPopup expected once the splash is gone"));

            Add("02_level_hint", 0.3f, () => Click("Frame/Start", Popup<TutorialPopup>()),
                () => Require(Popup<LevelStartHintPopup>() != null, "LevelStartHintPopup expected"));

            Add("03_hud", 0.4f, () => Click("Frame", Popup<LevelStartHintPopup>()),
                () => Require(!AnyPopup && EventSystem.current != null && Object.FindObjectsOfType<EventSystem>().Length == 1
                              && !Ui.IsModalOpen && Board.IsInputEnabled, "HUD should be alone with one EventSystem"));

            Add("04_settings", 0.3f, () => Click("Settings", Hud()), () => Require(Popup<SettingsPopup>() != null, "SettingsPopup expected"));

            Add("05_settings_toggled", 0.3f, () =>
            {
                musicBefore = Session.Settings.Music;
                Click(Buttons("Frame/Toggles", Popup<SettingsPopup>())[0]);
            }, () => Require(Popup<SettingsPopup>() != null && Session.Settings.Music != musicBefore, "music setting did not flip"));

            Add("06_info_policy", 0.3f, () => Click("Frame/Policy", Popup<SettingsPopup>()),
                () => Require(Popup<InfoPopup>() != null && !Node(Popup<InfoPopup>(), "Frame/No").gameObject.activeSelf, "InfoPopup with a single button expected"));

            // The policy opens on top of Settings, which is back once it closes.
            Add("07_after_info", 0.3f, () => Click("Frame/Yes", Popup<InfoPopup>()),
                () => Require(Popup<SettingsPopup>() != null, "SettingsPopup expected back under the policy"));

            Add("07b_settings_restart", 0.4f, () => Click("Frame/OK", Popup<SettingsPopup>()),
                () => Require(Popup<SettingsPopup>() == null && Popup<RestartPopup>() != null, "Settings Restart did not open RestartPopup"));

            Add("07c_cancel_restart", 0.4f, () => Click("Frame/No", Popup<RestartPopup>()),
                () => Require(Popup<InfoPopup>() == null && !AnyPopup, "popups left open after cancelling restart"));

            Add("08_withdraw", 0.4f, () => Click("Cash", Hud()), () => Require(Withdraw() != null && Withdraw().IsOpen, "WithdrawScreen did not open"));

            Add("09_withdraw_method", 0.3f, () =>
            {
                Node(Withdraw(), "MethodForm/MethodType").GetComponent<InputField>().text = "GCash";
                Node(Withdraw(), "MethodForm/AccountName").GetComponent<InputField>().text = "Test Player";
                Node(Withdraw(), "MethodForm/AccountNumber").GetComponent<InputField>().text = "0917 000 0000";
                Click("MethodForm/Save", Withdraw());
            }, () => Require(Session.Withdraw.HasWithdrawMethod, "withdraw method was not saved"));

            Add("10_withdraw_history", 0.4f, () =>
            {
                // Two records the way the save restores them: one paid out long ago, one failed
                // (a failed one may be resubmitted only while nothing else is extracting).
                DateTime now = Session.Clock.UtcNow;
                var paid = new ReviewEntry("smoke-paid", now.AddDays(-20), 40.0, 1) { Status = ReviewStatus.Success };
                var failed = new ReviewEntry("smoke-failed", now.AddDays(-9), 3.25, 1) { Status = ReviewStatus.Failed };
                Session.Wallet.Credit(100);
                Session.Withdraw.SetState(WithdrawStage.LevelRequirement, false, 1, Session.Withdraw.LevelStageStartActualLevel,
                    Session.Withdraw.LevelStageStartBigLevel, Session.Withdraw.RealSecondsAccumulated, Session.Withdraw.RemainingIdentityAmount, Session.Withdraw.Method,
                    new[] { failed, paid });
                Withdraw().Refresh(Session);
            }, () => Require(Object.FindObjectsOfType<HistoryRow>().Length == 2, "expected 2 history rows"));

            Add("11_after_resubmit", 0.3f, () =>
            {
                HistoryRow row = Object.FindObjectsOfType<HistoryRow>()
                    .FirstOrDefault(r => Node(r, "Resubmit").gameObject.activeSelf && Node(r, "Resubmit").GetComponent<Button>().IsInteractable());
                if (row == null)
                {
                    throw new InvalidOperationException("the failed record offers no Resubmit button");
                }

                Click("Resubmit", row);
            }, () => Require(Withdraw() != null && Withdraw().IsOpen && Session.Withdraw.HasExtractingEntry(), "resubmit did not start a new extraction"));

            Add("12_after_withdraw", 0.3f, () => Click("Close", Withdraw()),
                () => Require(Object.FindObjectOfType<WithdrawScreen>() == null && !AnyPopup, "withdraw screen still open"));

            Add("13_targeting", 0.8f, () =>
            {
                Session.GrantItem(ItemType.Upgrade);
                Click("Items/Item2", Hud());
                cup = Board.SpawnElement(1, new Vector2(Board.ShooterPosition.x, Board.FloorWorldY + 0.8f));
            }, () => Require(Board.TargetingItem == ItemType.Upgrade, "upgrade targeting did not start"));

            Add("14_bubble", 0.4f, () =>
            {
                // How the game maps the cup's top to design coordinates (the bubble follows it).
                Canvas canvas = Ui.GetComponentInChildren<Canvas>(true);
                Camera camera = Boot.Camera;
                RectTransform root = (RectTransform)Hud().parent;
                Vector3 top = new Vector3(cup.transform.position.x, cup.Top, 0f);
                RectTransform canvasRect = (RectTransform)canvas.transform;
                Line("bubble: cup " + cup.transform.position.ToString("F2") + " top " + top.ToString("F2")
                     + " -> screen " + camera.WorldToScreenPoint(top).ToString("F1")
                     + " -> design " + UiKit.WorldToDesign(canvas, root, camera, top).ToString("F1")
                     + "; camera " + camera.transform.position.ToString("F2") + " ortho " + camera.orthographicSize.ToString("F2")
                     + " pixelRect " + camera.pixelRect + " near " + camera.nearClipPlane.ToString("F2")
                     + "; canvas " + canvas.renderMode + " scale " + canvas.scaleFactor.ToString("F2")
                     + " rect " + canvasRect.rect.size + " world " + canvasRect.position.ToString("F2")
                     + " lossy " + canvasRect.lossyScale.ToString("F3")
                     + "; root rect " + root.rect.size + " world " + root.position.ToString("F2") + " lossy " + root.lossyScale.ToString("F3"));
                RaiseBoard("ElementSelected", cup, ItemType.Upgrade);
            },
                () => Require(Object.FindObjectOfType<TargetBubble>() != null && Object.FindObjectOfType<TargetBubble>().IsOpen, "TargetBubble did not show"));

            Add("15_after_upgrade", 0.4f, () => Click("Yes", Object.FindObjectOfType<TargetBubble>()),
                () => Require(cup != null && cup.Tier == 2 && Board.TargetingItem == null && Object.FindObjectOfType<TargetBubble>() == null,
                    "cup tier " + (cup != null ? cup.Tier.ToString() : "gone") + ", targeting " + Board.TargetingItem));

            Add("16_bomb_armed", 0.3f, () =>
            {
                Session.GrantItem(ItemType.Bomb);
                bombsBefore = Session.Inventory.GetCount(ItemType.Bomb);
                Click("Items/Item1", Hud());
            }, () => Require(Board.IsBombArmed, "bomb not armed"));

            Add("17_bomb_launched", 1.4f, () => Call(Board, "Launch"),
                () => Require(!Board.IsBombArmed && Session.Inventory.GetCount(ItemType.Bomb) == bombsBefore - 1, "bomb not launched"));

            Add("18_fail", 0.4f, () => Call(Board, "Fail"), () => Require(Popup<FailPopup>() != null, "FailPopup expected"));

            Add("19_after_play_on", 0.6f, () => Click("Frame/PlayOn", Popup<FailPopup>()),
                () => Require(!AnyPopup && Board.State == BoardState.Playing, "revive did not resume the table"));

            Add("20_fail_again", 0.4f, () => Call(Board, "Fail"), () => Require(Popup<FailPopup>() != null, "FailPopup expected"));

            Add("21_restart_confirm", 0.4f, () => Click("Frame/Restart", Popup<FailPopup>()),
                () => Require(Popup<RestartPopup>() != null, "RestartPopup expected"));

            Add("22_after_restart", 0.5f, () => Click("Frame/Yes", Popup<RestartPopup>()),
                () => Require(!AnyPopup && Board.AliveCount == 0, "table not cleared"));

            Add("23_reward", 0.4f, () =>
            {
                // Merges until a few rewards wait: one per level-up and, from level 6 on, 幸运加成 ones.
                for (int i = 0; i < 400 && Session.PendingRewardCount < 6; i++)
                {
                    Session.OnMerge(5);
                }

                Line("merges " + Session.Levels.MergeCount + ", level " + Session.Levels.Level + ", rewards waiting " + Session.PendingRewardCount);
            }, () => Require(Popup<RewardPopup>() != null, "RewardPopup expected"));

            Add("24_reward_next", 0.4f, () => Click("Frame/OnlyClaim/Link", Popup<RewardPopup>()),
                () => Require(Popup<RewardPopup>() != null, "a second reward popup expected"));

            Add("24b_reward_third", 0.4f, () => Click("Frame/ClaimAll", Popup<RewardPopup>()),
                () => Require(Session.PendingRewardCount == 0 || Popup<RewardPopup>() != null, "reward popup expected while rewards wait"));

            Add("25_after_rewards", 0.4f, () =>
            {
                while (Session.PendingRewardCount > 0)
                {
                    Session.ClaimPendingReward(false);
                }

                if (Popup<RewardPopup>() != null)
                {
                    Click("Frame/ClaimAll", Popup<RewardPopup>());
                }
            }, () => Require(!AnyPopup, "reward popups left open"));

            Add("26_ad_offer", 0.3f, () =>
            {
                hammersBefore = Session.Inventory.GetCount(ItemType.Hammer);
                Ui.OnAddItemClicked(ItemType.Hammer);
            }, () => Require(Popup<AdOfferPopup>() != null, "AdOfferPopup expected"));

            Add("27_after_watch", 0.4f, () => Click("Frame/Watch", Popup<AdOfferPopup>()),
                () => Require(!AnyPopup && Session.Inventory.GetCount(ItemType.Hammer) == hammersBefore + 1, "hammer not granted"));

            Add("28_info_yes_no", 0.3f, () => Ui.ConfirmResetSave(),
                () => Require(Popup<InfoPopup>() != null && Node(Popup<InfoPopup>(), "Frame/No").gameObject.activeSelf, "InfoPopup with No expected"));

            Add("29_after_info_no", 0.3f, () => Click("Frame/No", Popup<InfoPopup>()), () => Require(!AnyPopup, "popups left open"));

            Add("30_transition", 0.3f, () => Call(Ui, "ShowTransition",
                    (object)new[] { "Checking environment", "Secure environment", "Checking eligibility", "Application accepted" },
                    "Please complete the current withdrawal stage to continue the process.", "Continue", null),
                () => Require(Object.FindObjectOfType<TransitionScreen>() != null, "TransitionScreen expected"));

            Add("31_transition_done", 3f, null, () => Require(
                Node(Object.FindObjectOfType<TransitionScreen>(), "Frame/Continue").gameObject.activeSelf, "Continue button not shown yet"));

            Add("32_after_transition", 0.3f, () => Click("Frame/Continue", Object.FindObjectOfType<TransitionScreen>()),
                () => Require(Object.FindObjectOfType<TransitionScreen>() == null && !Ui.IsModalOpen, "transition still open"));

            Add("33_debug_panel", 0.3f, () => Click("DebugToggle", DebugView()), () => Require(DebugView().IsOpen, "debug panel did not open"));

            Add("34_debug_items", 0.3f, () => Click(Buttons("Panel/Buttons", DebugView())[5]),
                () => Require(ItemTypes.All.All(type => Session.Inventory.GetCount(type) >= 5), "debug panel did not hand out items"));

            Add("35_after_debug", 0.3f, () => Click(Buttons("Panel/Buttons", DebugView())[8]), () => Require(!DebugView().IsOpen, "debug panel still open"));

            // New game through the debug panel: the whole UI initialises a second time.
            Add("36_reset_confirm", 0.3f, () =>
            {
                Click("DebugToggle", DebugView());
                Click(Buttons("Panel/Buttons", DebugView())[7]);
            }, () => Require(Popup<InfoPopup>() != null && Node(Popup<InfoPopup>(), "Frame/No").gameObject.activeSelf, "reset confirmation expected"));

            Add("37_after_reset", 2.4f, () => Click("Frame/Yes", Popup<InfoPopup>()),
                () => Require(Popup<TutorialPopup>() != null, "tutorial expected for the new game"));

            Add("38_new_game_hint", 0.3f, () => Click("Frame/Start", Popup<TutorialPopup>()),
                () => Require(Popup<LevelStartHintPopup>() != null, "LevelStartHintPopup expected"));

            Add("39_new_game_hud", 0.4f, () => Click("Frame", Popup<LevelStartHintPopup>()),
                () => Require(!AnyPopup && !Ui.IsModalOpen, "HUD should be free"));
        }

        private static void Add(string name, float settle, Action act, Func<string> check)
        {
            Steps.Add(new Step { Name = name, Settle = settle, Act = act, Check = check });
        }

        // ---- Game accessors ----------------------------------------------------------------

        private static GameBoot Boot => Object.FindObjectOfType<GameBoot>();

        private static GameUI Ui => Boot.Ui;

        private static BoardController Board => Boot.Board;

        private static GameSession Session => Boot.Session;

        private static Transform Hud()
        {
            return Object.FindObjectOfType<GameScreen>().transform;
        }

        private static WithdrawScreen Withdraw()
        {
            return Object.FindObjectOfType<WithdrawScreen>();
        }

        private static DebugPanel DebugView()
        {
            return Object.FindObjectOfType<DebugPanel>();
        }

        /// <summary>The open popup of that kind; one that is still fading out does not count.</summary>
        private static T Popup<T>() where T : PopupView
        {
            return Object.FindObjectsOfType<T>().FirstOrDefault(p => p.IsOpen);
        }

        private static bool AnyPopup => Object.FindObjectsOfType<PopupView>().Any(p => p.IsOpen);

        private static string Popups()
        {
            var names = new List<string>();
            foreach (PopupView popup in Object.FindObjectsOfType<PopupView>())
            {
                names.Add(popup.name.Replace("(Clone)", string.Empty));
            }

            return names.Count == 0 ? "-" : string.Join(", ", names);
        }

        private static Transform Node(Component root, string path)
        {
            if (root == null)
            {
                throw new InvalidOperationException("no " + nameof(Component) + " to look up '" + path + "'");
            }

            Transform node = root.transform.Find(path);
            if (node == null)
            {
                throw new InvalidOperationException("no node '" + path + "' under " + root.name);
            }

            return node;
        }

        private static Button[] Buttons(string path, Component root)
        {
            return Node(root, path).GetComponentsInChildren<Button>(true);
        }

        /// <summary>A tap as the EventSystem delivers it: through the Button's own click handler.</summary>
        private static void Click(string path, Component root)
        {
            Click(Node(root, path).GetComponent<Button>());
        }

        private static void Click(Button button)
        {
            if (button == null)
            {
                throw new InvalidOperationException("no Button on the node");
            }

            if (!button.IsActive() || !button.IsInteractable())
            {
                throw new InvalidOperationException("'" + button.name + "' is not tappable right now");
            }

            ExecuteEvents.Execute(button.gameObject, new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left },
                ExecuteEvents.pointerClickHandler);
        }

        private static string Require(bool condition, string message)
        {
            return condition ? null : message;
        }

        private static object Call(object target, string method, params object[] arguments)
        {
            try
            {
                return target.GetType()
                    .GetMethod(method, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                    .Invoke(target, arguments);
            }
            catch (TargetInvocationException exception)
            {
                throw exception.InnerException ?? exception;
            }
        }

        private static void RaiseBoard(string eventField, params object[] arguments)
        {
            Delegate handlers = typeof(BoardController)
                .GetField(eventField, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)?.GetValue(Board) as Delegate;
            if (handlers == null)
            {
                throw new InvalidOperationException("nothing listens to Board." + eventField);
            }

            foreach (Delegate handler in handlers.GetInvocationList())
            {
                handler.DynamicInvoke(arguments);
            }
        }

        private static Exception Unwrap(Exception exception)
        {
            return exception is TargetInvocationException invocation && invocation.InnerException != null ? invocation.InnerException : exception;
        }

        // ---- Pictures and the report ------------------------------------------------------------

        /// <summary>
        /// A batchmode editor has neither a real screen (it reports 640×480) nor a game view: a
        /// screen-space overlay canvas is never drawn there, and world→UI conversions would mix a
        /// 640×480 canvas with a 1080×2160 camera. The canvas is therefore bound to the main camera
        /// for the whole run and the camera renders a 1080×2160 picture — the layout a phone gets,
        /// one Camera.Render away per step.
        /// </summary>
        private static void BindCanvasToCamera()
        {
            Canvas canvas = Ui.GetComponentInChildren<Canvas>(true);
            captureTarget = new RenderTexture(Width, Height, 24);
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = Boot.Camera;
            canvas.planeDistance = 1f;
            Boot.Camera.targetTexture = captureTarget;
        }

        private static void Capture(string name, Action done)
        {
            try
            {
                Canvas.ForceUpdateCanvases();
                Boot.Camera.Render();
                RenderTexture previous = RenderTexture.active;
                RenderTexture.active = captureTarget;
                var image = new Texture2D(Width, Height, TextureFormat.RGB24, false);
                image.ReadPixels(new Rect(0f, 0f, Width, Height), 0, 0);
                image.Apply();
                RenderTexture.active = previous;
                File.WriteAllBytes(Path.Combine(SessionState.GetString(OutputKey, "."), name + ".png"), image.EncodeToPNG());
                Object.DestroyImmediate(image);
            }
            catch (Exception exception)
            {
                Fail(name + ": no picture — " + Unwrap(exception).Message);
            }

            Canvas canvas = Ui.GetComponentInChildren<Canvas>(true);
            Vector2 size = ((RectTransform)canvas.transform).rect.size;
            Line(name + ".png — popups: " + Popups() + "; canvas " + size.x + "×" + size.y + " at scale " + canvas.scaleFactor.ToString("F2"));
            done();
        }

        private static void OnLog(string message, string stackTrace, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert)
            {
                return;
            }

            SessionState.SetInt(FailureKey, failures + loggedProblems + 1);

            if (message.StartsWith("[UiSmokeTest]", StringComparison.Ordinal))
            {
                return;
            }

            loggedProblems++;
            Line("LOG " + type + ": " + message.Replace("\n", " | "));
            if (!string.IsNullOrEmpty(stackTrace))
            {
                string[] lines = stackTrace.Split('\n');
                Line("    " + string.Join(" | ", lines, 0, Math.Min(3, lines.Length)).Trim());
            }
        }

        private static void Fail(string text)
        {
            failures++;
            SessionState.SetInt(FailureKey, failures + loggedProblems);
            Line("FAIL " + text);
        }

        private static void Line(string text)
        {
            File.AppendAllText(Path.Combine(SessionState.GetString(OutputKey, Path.GetTempPath()), "report.txt"),
                DateTime.Now.ToString("HH:mm:ss.fff ") + text + Environment.NewLine);
            Debug.Log("[UiSmokeTest] " + text.Replace("\n", " | "));
        }
    }
}
