using System;
using System.Globalization;
using JuiceZuneloCash.Core.Ad;
using JuiceZuneloCash.Core.Items;
using JuiceZuneloCash.Core.Session;
using JuiceZuneloCash.Core.Services;
using JuiceZuneloCash.Core.Withdraw;
using JuiceZuneloCash.Runtime.Art;
using JuiceZuneloCash.Runtime.Board;
using JuiceZuneloCash.Presentation;
using JuiceZuneloCash.Runtime.Bootstrap;
using JuiceZuneloCash.Runtime.Services;
using UnityEngine;
using UnityEngine.UI;

namespace JuiceZuneloCash.Runtime.UI
{
    /// <summary>
    /// UI controller, nested in GameBoot.prefab: owns the canvas and design root, the HUD / withdraw
    /// / debug views nested in the same prefab and every flow between them. It never builds nodes,
    /// and it does not manage popups either — it decides which one opens, with what copy and what a
    /// button does; <see cref="PopupManager"/> opens, stacks and queues them. The logic itself stays
    /// in GameSession.
    /// </summary>
    public sealed class GameUI : MonoBehaviour
    {
        [Header("Canvas (nested in GameBoot.prefab)")]
        [SerializeField] private Canvas _canvas;
        [SerializeField] private CanvasScaler _scaler;
        [SerializeField] private RectTransform _designRoot;
        [SerializeField] private GameScreen _gameScreen;
        [SerializeField] private WithdrawScreen _withdraw;
        [SerializeField] private DebugPanel _debug;
        [SerializeField] private TargetBubble _targetBubble;

        [Header("Popups")]
        [SerializeField] private PopupManager _popups;
        [SerializeField] private SplashScreen _splashScreen;
        [SerializeField] private TransitionScreen _transitionScreen;

        private GameBoot _boot;
        private GameSession _session;
        private BoardController _board;
        private GameArt _art;
        private TransitionScreen _transition;
        private CashFlyEffect _cashFly;
        private Vector2 _rewardClaimOriginLocal;
        private HudStatePresenter _hudPresenter;
        private IBoardControl _boardControl;
        private IAdService _fallbackAds;
        private bool _rewardPopupDismissed;
        private bool _showingRewardPopup;

        public GameBoot Boot => _boot;

        public GameSession Session => _session;

        public DebugClock Clock => _boot.Clock;

        public GameArt Art => _art;

        public RectTransform DesignRoot => _designRoot;

        /// <summary>Opens, stacks and queues the popups; this class only says which one and why.</summary>
        public PopupManager Popups => _popups;

        public bool IsModalOpen =>
            (_popups != null && _popups.AnyOpen) || _transition != null
            || (_withdraw != null && _withdraw.IsOpen)
            || (_debug != null && _debug.IsOpen)
            || _nativeWithdrawPageOpen;

        // ---- Lifecycle ------------------------------------------------------------

        public void Initialize(GameBoot boot)
        {
            _boot = boot;
            _session = boot.Session;
            _board = boot.Board;
            _art = boot.Art;
            _popups = _popups != null ? _popups : GetComponentInChildren<PopupManager>(true);
            if (_popups == null)
            {
                Debug.LogError("[Juice Zunelo Cash] GameBoot has no PopupManager under its design root, so no popup can open.");
            }

            Detach();
            Subscribe();
            if (_popups != null)
            {
                _popups.CloseAll();
                _popups.ClearQueue();
            }
            _rewardPopupDismissed = false;

            if (_transition != null)
            {
                Destroy(_transition.gameObject);
                _transition = null;
            }

            // 本地 UGUI 提现页不再作为提现入口使用，常驻隐藏；提现统一走 NativeWithdrawBridge 原生协议。
            if (_withdraw != null)
            {
                if (_withdraw.IsOpen)
                {
                    _withdraw.Close();
                }
                _withdraw.gameObject.SetActive(false);
            }

            if (_debug.IsOpen)
            {
                _debug.Close();
            }

            _gameScreen.Bind(this);
            _nativeWithdrawPageOpen = false;
            _withdraw.Bind(this);
            _debug.Bind(this);
            _targetBubble.Bind(OnTargetConfirmed, el =>
            {
                if (el == null) return Vector2.zero;
                Vector3 top = new Vector3(el.transform.position.x, el.Top, 0f);
                return UiKit.WorldToDesign(_canvas, _designRoot, _boot.Camera, top);
            });
            _targetBubble.Hide();
            _gameScreen.ShowTargetingHint(null);
            _gameScreen.SetTargetingOverlay(false);
            _gameScreen.RefreshAll(_session, _board);
            _boardControl = _board != null ? new BoardControlAdapter(_board) : null;
            _hudPresenter?.Dispose();
            _hudPresenter = new HudStatePresenter(_session, _gameScreen);
            EnqueueStartupPopups();
            UpdateModalState();
        }

        private void EnqueueStartupPopups()
        {
            if (!_session.TutorialShown)
            {
                EnqueuePopup(ShowTutorial);
            }

            EnqueuePopup(ShowLevelStartHint);
        }

        private void OnDestroy()
        {
            Detach();
        }

        private void Detach()
        {
            _hudPresenter?.Dispose();
            _hudPresenter = null;
            if (_session != null)
            {
                _session.PendingRewardAdded -= OnPendingRewardAdded;
                _session.PendingQueueChanged -= OnSessionChanged;
                _session.RewardClaimed -= OnRewardClaimed;
                _session.Wallet.Changed -= OnSessionChanged;
                _session.Levels.LevelChanged -= OnLevelChanged;
                _session.Inventory.Changed -= OnInventoryChanged;
                _session.InterstitialTriggered -= OnInterstitialTriggered;
                _session.Withdraw.StageChanged -= OnStageChanged;
                _session.Withdraw.ProgressChanged -= OnWithdrawChanged;
                _session.Withdraw.ReviewSubmitted -= OnReviewEntryChanged;
                _session.Withdraw.ReviewFailed -= OnReviewEntryChanged;
                _session.Withdraw.ReviewCompleted -= OnReviewEntryChanged;
                _session.Withdraw.MethodChanged -= OnWithdrawChanged;
            }

            if (_board != null)
            {
                _board.Failed -= OnBoardFailed;
                _board.Merged -= OnBoardMerged;
                _board.ElementSelected -= OnElementSelected;
                _board.BombArmedChanged -= OnBombArmedChanged;
                _board.TargetingChanged -= OnTargetingChanged;
                _board.DispenserChanged -= OnDispenserChanged;
            }

            if (_popups != null)
            {
                _popups.Changed -= OnPopupsChanged;
            }
        }

        private void Subscribe()
        {
            _session.PendingRewardAdded += OnPendingRewardAdded;
            _session.PendingQueueChanged += OnSessionChanged;
            _session.RewardClaimed += OnRewardClaimed;
            _session.Wallet.Changed += OnSessionChanged;
            _session.Levels.LevelChanged += OnLevelChanged;
            _session.Inventory.Changed += OnInventoryChanged;
            _session.InterstitialTriggered += OnInterstitialTriggered;
            _session.Withdraw.StageChanged += OnStageChanged;
            _session.Withdraw.ProgressChanged += OnWithdrawChanged;
            _session.Withdraw.ReviewSubmitted += OnReviewEntryChanged;
            _session.Withdraw.ReviewFailed += OnReviewEntryChanged;
            _session.Withdraw.ReviewCompleted += OnReviewEntryChanged;
            _session.Withdraw.MethodChanged += OnWithdrawChanged;

            _board.Failed += OnBoardFailed;
            _board.Merged += OnBoardMerged;
            _board.ElementSelected += OnElementSelected;
            _board.BombArmedChanged += OnBombArmedChanged;
            _board.TargetingChanged += OnTargetingChanged;
            _board.DispenserChanged += OnDispenserChanged;

            if (_popups != null)
            {
                _popups.Changed += OnPopupsChanged;
            }
        }

        private void Update()
        {
            if (_session == null)
            {
                return;
            }

            // The camera always shows 540 design pixels across (tall screens) or 1080 down (wide
            // screens); the canvas follows so one design pixel is one design pixel everywhere.
            float aspect = (float)Screen.width / Mathf.Max(1, Screen.height);
            _scaler.matchWidthOrHeight = aspect < GameArt.DesignWidth / GameArt.DesignHeight ? 0f : 1f;
            UiKit.LayoutDesignRoot(_designRoot, _canvas);

            _gameScreen.UpdateHighlight(_board);
            _gameScreen.UpdateToast();

            if (_cashFly != null && _session != null && _session.PendingRewardCount > 0)
            {
                TryShowRewardPopup();
            }

            _hudPresenter?.Tick(Time.unscaledDeltaTime);
        }

        // ---- Modal handling -----------------------------------------------------------

        private void EnqueuePopup(Action show)
        {
            if (_popups != null)
            {
                _popups.Enqueue(show);
            }
        }

        /// <summary>The stack or the queue changed: the board pauses while a popup is up.</summary>
        private void OnPopupsChanged()
        {
            if (_popups.AnyOpen)
            {
                _targetBubble.Hide();
            }
            else if (_board.TargetingItem.HasValue)
            {
                // An item may still be waiting for a target under the popups: bring its hint back.
                _gameScreen.ShowTargetingHint(TargetingHint(_board.TargetingItem.Value));
            }

            UpdateModalState();
            if (!IsModalOpen) _gameScreen.ShowProgressBubbleAgain();
            TryShowRewardPopup();
        }

        private void UpdateModalState()
        {
            if (_board != null)
            {
                _board.SetPaused(IsModalOpen);
            }
        }

        public void Toast(string message)
        {
            if (_gameScreen != null)
            {
                _gameScreen.Toast(message);
            }
        }

        // ---- Session / board events ------------------------------------------------

        private void OnPendingRewardAdded(PendingReward reward)
        {
            // 不再往 PopupManager._queue 逐个塞弹窗动作，统一以 GameSession._pending 队首为准一次只弹一个。
            _rewardPopupDismissed = false;
            TryShowRewardPopup();
        }

        private void OnBoardFailed()
        {
            EnqueuePopup(ShowFailPopup);
        }

        private void OnLevelChanged(int level)
        {
            OnSessionChanged();
        }

        private void OnStageChanged(WithdrawStage from, WithdrawStage to)
        {
            OnWithdrawChanged();
        }

        private void OnReviewEntryChanged(ReviewEntry entry)
        {
            OnWithdrawChanged();
        }

        private void OnSessionChanged()
        {
            if (_hudPresenter != null)
            {
                _hudPresenter.RefreshNow();
            }
            else if (_gameScreen != null)
            {
                _gameScreen.RefreshCash(_session);
                _gameScreen.RefreshLevel(_session);
                _gameScreen.RefreshWithdraw(_session);
                _gameScreen.RefreshChain(_session);
            }
            if (_withdraw != null && _withdraw.IsOpen)
            {
                _withdraw.Refresh(_session);
            }
            RefreshLevelStartHint();
        }

        private void OnRewardClaimed(ClaimResult result)
        {
            OnSessionChanged();
            if (result != null && result.Amount > 0d)
            {
                PlayCashFly(result.Amount, _rewardClaimOriginLocal, true);
            }
        }

        private void OnInventoryChanged(ItemType item)
        {
            if (_hudPresenter != null) _hudPresenter.RefreshNow();
            else if (_gameScreen != null) _gameScreen.RefreshItems(_session, _board);
        }

        private void OnBoardMerged(MergeReport report)
        {
            if (_hudPresenter != null)
            {
                _hudPresenter.RefreshNow();
            }
            else if (_gameScreen != null)
            {
                _gameScreen.RefreshCash(_session);
                _gameScreen.RefreshLevel(_session);
                _gameScreen.RefreshChain(_session);
            }

            if (report != null && report.CashReward > 0d)
            {
                PlayCashFly(report.CashReward, WorldToDesignLocal(_board.LastMergeUnityPosition));
            }
        }

        private void OnDispenserChanged()
        {
            if (_hudPresenter != null) _hudPresenter.RefreshNow();
            else if (_gameScreen != null) _gameScreen.RefreshNext(_session);
        }

        private void OnWithdrawChanged()
        {
            OnSessionChanged();
        }

        private void OnInterstitialTriggered(InterstitialTrigger trigger)
        {
            if (!_session.Ads.ShouldShowInterstitial())
            {
                return;
            }

            // 每次播放插屏或者激励视频都会刷新间隔时间.
            _session.Ads.NotifyAdShown(AdType.Interstitial);
            _boot.Ads.ShowInterstitial(null);
        }

        private void OnBombArmedChanged(bool armed)
        {
            _gameScreen.RefreshItems(_session, _board);
            if (armed)
            {
                _gameScreen.ShowTargetingHint("Drag to aim, release to launch the bomb");
            }
            else if (_board == null || !_board.TargetingItem.HasValue)
            {
                _gameScreen.ShowTargetingHint(null);
            }
        }

        private void OnTargetingChanged(ItemType? item)
        {
            _targetBubble.Hide();
            _gameScreen.SetTargetingOverlay(item.HasValue);
            _debug?.SetSuppressedForTargeting(item.HasValue);
            if (!item.HasValue)
            {
                _gameScreen.ShowTargetingHint(null);
                return;
            }

            // 教学 mockups: the bubble above the 发放区 says what to tap.
            _gameScreen.ShowTargetingHint(TargetingHint(item.Value));
        }

        private static string TargetingHint(ItemType item)
        {
            return item == ItemType.Hammer ? "Tap any item to smash it !" : "Tap on item to upgrade it !";
        }

        // ---- HUD callbacks ---------------------------------------------------------------

        private bool _nativeWithdrawPageOpen;

        public bool IsNativeWithdrawPageOpen => _nativeWithdrawPageOpen;

        /// <summary>顶部金额 Cash 区域点击：对齐 Casual OpenPageFromHeader，不强制关卡门槛。</summary>
        public void OnCashClicked()
        {
            OpenNativeWithdrawPage(false);
        }

        /// <summary>顶部 Withdraw 按钮点击：对齐 Casual OpenPage(true)，等级阶段未达标时不打开原生页。</summary>
        public void OnWithdrawClicked()
        {
            OpenNativeWithdrawPage(true);
        }

        private void OpenNativeWithdrawPage(bool requireLevelGoal)
        {
            if (_session == null || _nativeWithdrawPageOpen || NativeWithdrawBridge.IsAdShowing)
            {
                return;
            }

            WithdrawController withdraw = _session.Withdraw;
            if (IsModalOpen || (requireLevelGoal && withdraw.Stage == WithdrawStage.LevelRequirement && !withdraw.IsLevelRequirementMet))
            {
                return;
            }

            _board.CancelTargeting();
            withdraw.RequestNativeStage();
            _nativeWithdrawPageOpen = true;
            UpdateModalState();

            _boot.JuiceAnalytics?.WithdrawView(withdraw.Method != null ? withdraw.Method.MethodType : string.Empty);
            WithdrawalPageState state = BuildNativeWithdrawPageState();
            NativeWithdrawBridge.ShowWithdraw(state.userLevel, state.money, state.stage, state);

            UpdateModalState();
            _hudPresenter?.RefreshNow();
        }

        public void OnNativeWithdrawAction(string action)
        {
            switch (action)
            {
                case "withdrawal_opened":
                    _nativeWithdrawPageOpen = true;
                    UpdateModalState();
                    break;

                case "withdrawal_return":
                case "withdrawal_continue":
                case "withdrawal_fail":
                    _nativeWithdrawPageOpen = false;
                    UpdateModalState();
                    _hudPresenter?.RefreshNow();
                    RefreshLevelStartHint();
                    ResumePopups();
                    break;

                case "withdrawal_watch_video":
                    if (_session != null && _session.Withdraw.Stage == WithdrawStage.Eligibility && !_session.Withdraw.IsEligibilityMet && !NativeWithdrawBridge.IsAdShowing)
                    {
                        OnWatchTimeAdClicked();
                    }
                    break;
            }
        }

        public void OnNativeWithdrawTimeChanged()
        {
            _hudPresenter?.RefreshNow();
            if (_nativeWithdrawPageOpen && _session != null)
            {
                NativeWithdrawBridge.UpdateWithdraw(BuildNativeWithdrawPageState());
            }
        }

        private WithdrawalPageState BuildNativeWithdrawPageState()
        {
            WithdrawController w = _session.Withdraw;
            LevelDisplayInfo display = _session.GetLevelDisplay();
            int levelTable = w.IsFirstWithdrawal ? 1 : 2;
            int levelGoal = w.IsFirstWithdrawal ? w.TargetLevel : (w.TargetLevel - w.LevelStageStartBigLevel);
            if (levelGoal <= 0) levelGoal = 40;

            int cycleBase = w.IsFirstWithdrawal ? 1 : w.LevelStageStartBigLevel;
            int completedInCycle = Mathf.Clamp(display.Level - cycleBase, 0, levelGoal);
            int cycleStartMainLevel = Mathf.Max(0, cycleBase - 1);
            double remainingRealSeconds = Math.Max(0d, w.RequiredRealSeconds - w.RealSecondsAccumulated);
            bool levelGoalReached = w.IsLevelRequirementMet;
            bool withdrawalReady = w.IsStageRequirementMet && w.Stage != WithdrawStage.Review;

            string buttonAction;
            if (w.Stage == WithdrawStage.Eligibility && !w.IsEligibilityMet)
            {
                buttonAction = "watchRewardedVideo";
            }
            else if (w.Stage == WithdrawStage.IdentityVerification)
            {
                buttonAction = w.IsIdentityMet ? "withdraw" : "earnIdentityMoney";
            }
            else
            {
                buttonAction = levelGoalReached ? "withdraw" : "reachLevel";
            }

            return new WithdrawalPageState
            {
                stage = (int)w.Stage,
                state = (int)w.Stage,
                userLevel = display.Level.ToString(CultureInfo.InvariantCulture),
                money = Math.Round(_session.Wallet.Balance, 2).ToString(CultureInfo.InvariantCulture),
                updateOnly = false,
                levelGoalReached = levelGoalReached,
                completedMainLevel = cycleStartMainLevel + completedInCycle,
                completedCycles = w.CompletedCycles,
                levelTable = levelTable,
                levelGoal = levelGoal,
                cycleStartMainLevel = cycleStartMainLevel,
                luckyCardClaimed = false,
                withdrawalReady = withdrawalReady,
                nextStage = withdrawalReady ? w.NextNativeStage : (int)w.Stage,
                playedMinutes = Mathf.Max(0, Mathf.FloorToInt((float)w.DisplayMinutesElapsed)),
                remainingRealSeconds = remainingRealSeconds,
                remainingDisplayMinutes = Mathf.Max(0, Mathf.CeilToInt((float)w.DisplayMinutesRemaining)),
                identityTargetMoney = w.IdentityTarget,
                identityEarnedMoney = w.IdentityTarget - w.RemainingIdentityAmount,
                remainingIdentityMoney = w.RemainingIdentityAmount,
                identityProgress = w.IdentityProgress,
                identityComplete = w.IsIdentityMet,
                buttonAction = buttonAction
            };
        }

        public void OnWithdrawScreenClosed()
        {
            UpdateModalState();
            ResumePopups();
        }

        public void OnDebugOpened()
        {
            _board.CancelTargeting();
            UpdateModalState();
        }

        public void OnDebugClosed()
        {
            UpdateModalState();
            ResumePopups();
        }

        /// <summary>The withdraw screen and the debug panel hold the queue back like a popup does.</summary>
        private void ResumePopups()
        {
            if (_popups != null)
            {
                _popups.ShowNext();
            }
            TryShowRewardPopup();
        }

        /// <summary>Debug shortcut: asks for confirmation, then drops the save and starts a new game.</summary>
        public void ConfirmResetSave()
        {
            EnqueuePopup(() => ShowInfo("New game?", "This deletes the save and starts a brand new game.", "Reset", () => _boot.RestartSession(true)));
        }

        public void OnSettingsClicked()
        {
            if (IsModalOpen)
            {
                return;
            }

            EnqueuePopup(ShowSettingsPopup);
        }

        public void OnItemClicked(ItemType type)
        {
            if (IsModalOpen)
            {
                return;
            }

            ItemUseController.HandleClick(_session, BoardControl, ResolveAds(), type);
        }

        public void OnAddItemClicked(ItemType type)
        {
            if (IsModalOpen)
            {
                return;
            }

            ItemUseController.HandleAddClick(_session, ResolveAds(), type);
        }

        private IBoardControl BoardControl => _boardControl ??= _board != null ? new BoardControlAdapter(_board) : null;

        private IAdService ResolveAds()
        {
            if (_boot != null && _boot.Ads != null)
            {
                return _boot.Ads;
            }

            _fallbackAds ??= new MockAdService();
            return _fallbackAds;
        }

        /// <summary>The player taps a cup: "This one?" + Yes appear at the cup (教程2).</summary>
        private void OnElementSelected(MergeElement element, ItemType item)
        {
            if (element == null || !element.IsAlive || _session == null)
            {
                _targetBubble.Hide();
                return;
            }

            if (item == ItemType.Upgrade && element.Tier >= _session.Chain.MaxTier)
            {
                _targetBubble.Hide();
                _gameScreen.ShowTargetingNotice("This cup is already at the highest level.");
                return;
            }

            Vector3 top = new Vector3(element.transform.position.x, element.Top, 0f);
            _targetBubble.Show(element, item, UiKit.WorldToDesign(_canvas, _designRoot, _boot.Camera, top));
        }

        private void OnTargetConfirmed(MergeElement element, ItemType item)
        {
            if (_board == null)
            {
                return;
            }

            if (element == null || !element.IsAlive || _session == null || !_session.Inventory.HasAny(item))
            {
                _board.CancelTargeting();
                return;
            }

            bool applied = _board.ApplyTargetedItem(element, item);
            if (applied)
            {
                _session.TryUseItem(item);
                _board.CancelTargeting();
            }
            else if (item == ItemType.Upgrade && element.Tier >= _session.Chain.MaxTier)
            {
                _gameScreen.ShowTargetingNotice("This cup is already at the highest level.");
            }
            else
            {
                _board.CancelTargeting();
            }
        }



        public void OnWatchTimeAdClicked()
        {
            WatchRewarded(completed =>
            {
                if (!completed)
                {
                    Toast("Video not completed.");
                    return;
                }

                double removed = _session.ReduceEligibilityByAd();
                Toast("-" + (removed / 60.0).ToString("F0") + " min real time.");
                _withdraw.Refresh(_session);
            });
        }

        public void OnResubmitClicked(string entryId)
        {
            if (_session.ResubmitReview(entryId))
            {
                Toast("Withdrawal resubmitted.");
            }
            else
            {
                Toast("Could not resubmit: not enough available cash.");
            }

            _withdraw.Refresh(_session);
        }

        private void WatchRewarded(Action<bool> onCompleted)
        {
            if (NativeWithdrawBridge.IsAdShowing || _boot == null || _boot.Ads == null)
            {
                onCompleted?.Invoke(false);
                return;
            }

            NativeWithdrawBridge.IsAdShowing = true;
            _boot.Ads.ShowRewarded(completed =>
            {
                NativeWithdrawBridge.IsAdShowing = false;
                _session.Ads.NotifyAdShown(AdType.Rewarded);
                onCompleted(completed);
            });
        }

        // ---- Popups ---------------------------------------------------------------------

        private void ShowTutorial()
        {
            TutorialPopup popup = _popups.Replace<TutorialPopup>();
            if (popup != null)
            {
                _boot.JuiceAnalytics?.NewbieGuide(1, false, 1);
                popup.Bind(() => _session.MarkCompleteTutorial());
            }
        }

        private void ShowLevelStartHint()
        {
            if (_session == null || _session.Withdraw.Stage == WithdrawStage.Review)
            {
                return;
            }

            LevelStartHintPopup popup = _popups.Replace<LevelStartHintPopup>();
            RefreshLevelStartHint(popup);
        }

        private void RefreshLevelStartHint(LevelStartHintPopup popup = null)
        {
            if (_session == null || _popups == null) return;
            if (popup == null) popup = _popups.GetComponentInChildren<LevelStartHintPopup>(false);
            if (popup == null) return;

            WithdrawController withdraw = _session.Withdraw;
            LevelDisplayInfo display = _session.GetLevelDisplay();
            string balance = WithdrawCopy.FormatCash(_session.Wallet.Balance);
            popup.Bind(balance, WithdrawCopy.GetLevelStartHintTarget(withdraw, display), WithdrawCopy.IsLevelStartHintReady(withdraw));
        }

        private void TryShowRewardPopup()
        {
            if (_showingRewardPopup || _rewardPopupDismissed || IsModalOpen || (_cashFly != null && _cashFly.IsBusy) || _session == null || _session.PendingRewardCount <= 0)
            {
                return;
            }

            _showingRewardPopup = true;
            try
            {
                ShowRewardPopup();
            }
            finally
            {
                _showingRewardPopup = false;
            }
        }

        private void ShowRewardPopup()
        {
            if (_popups == null || _session == null)
            {
                return;
            }

            PendingReward pending = _session.PeekPendingReward();
            if (pending == null)
            {
                return;
            }

            bool clickedClaim = false;
            RewardPopup popup = _popups.Replace(pending.Kind == PendingRewardKind.LuckyBonus ? _popups.LuckyBonusPrefab : _popups.LevelUpPrefab);
            if (popup == null)
            {
                return;
            }

            popup.Closed += () =>
            {
                if (!clickedClaim)
                {
                    _rewardPopupDismissed = true;
                }
            };

            var rewardTrack = _boot.JuiceAnalytics?.BeginReward(pending.Kind == PendingRewardKind.LuckyBonus, pending.Level);
            rewardTrack?.Show();

            void ClaimAd(bool completed)
            {
                if (completed)
                {
                    ClaimResult result = _session.ClaimPendingReward(pending, true);
                    if (result != null)
                    {
                        rewardTrack?.Claim(true, result.Amount);
                    }
                }
            }

            // actionBeforeClose=true：先把当前显示的 pending 出队领取，再 Close 弹窗并触发 OnPopupsChanged 接下一笔。
            popup.Bind("$+" + WithdrawCopy.FormatAmount(pending.AdAmount), "Only Claim +" + WithdrawCopy.FormatCash(pending.NoAdAmount),
                () =>
                {
                    clickedClaim = true;
                    CaptureRewardClaimOrigin();
                    WatchRewarded(ClaimAd);
                },
                () =>
                {
                    clickedClaim = true;
                    CaptureRewardClaimOrigin();
                    ClaimResult result = _session.ClaimPendingReward(pending, false);
                    if (result != null)
                    {
                        rewardTrack?.Claim(false, result.Amount);
                    }
                },
                true);
        }

        private void ShowFailPopup()
        {
            _popups.Replace<FailPopup>()?.Bind(
                () => WatchRewarded(completed =>
                {
                    if (!completed)
                    {
                        Toast("Video not completed.");
                        EnqueuePopup(ShowFailPopup);
                        return;
                    }

                    int removed = _board.PerformRevive();
                    _session.NotifyRevived();
                    Toast(removed + (removed == 1 ? " cup" : " cups") + " cleared from the top.");
                }),
                () => EnqueuePopup(() => ShowRestartConfirm(true)));
        }

        private void ShowRestartConfirm(bool afterFail)
        {
            _popups.Replace<RestartPopup>()?.Bind(() => DoRestart(afterFail));
        }

        private void DoRestart(bool afterFail)
        {
            _board.ClearBoard();
            _session.NotifyRestart(afterFail);
            Toast("Table cleared.");
            EnqueuePopup(ShowLevelStartHint);
        }

        private void ShowSettingsPopup()
        {
            // The popup stays while a toggle flips, and underneath the policy / terms until they close.
            _popups.Replace<SettingsPopup>()?.Bind(
                () => _session.Settings,
                index => _session.UpdateSettings(SettingsCommands.Toggle(_session.Settings, index)),
                () => ShowInfo("Privacy Policy", "Not part of this build yet.", "OK", null, true),
                () => ShowInfo("User Terms", "Not part of this build yet.", "OK", null, true),
                () => EnqueuePopup(() => ShowRestartConfirm(false)),
                () => ShowInfo("Reset saved data?", "All progress, levels and cash balance will be deleted. This cannot be undone.", "Reset", () => _boot.ClearSaveAndRestart(), true));
        }

        private void PlayCashFly(double amount, Vector2 originLocal, bool fromPopup = false)
        {
            if (!Application.isPlaying || _designRoot == null || _gameScreen == null || _session == null)
            {
                return;
            }

            if (_cashFly == null)
            {
                _cashFly = CashFlyEffect.Attach(_designRoot, _gameScreen, () => _session.Wallet.Balance,
                    () => _session != null && _session.Settings != null && _session.Settings.Sound);
            }

            _cashFly.PopupBlocked = HasOpenRewardPopup;
            _cashFly.Play(amount, originLocal, fromPopup);
        }

        private bool HasOpenRewardPopup()
        {
            if (_popups == null) return false;
            foreach (RewardPopup popup in _popups.GetComponentsInChildren<RewardPopup>(false))
            {
                if (popup != null && popup.IsOpen) return true;
            }
            return false;
        }

        /// <summary>UICanvas 为 ScreenSpace-Overlay 时事件相机应为 null；世界坐标转屏幕坐标时才用主相机。</summary>
        private Camera UiEventCamera
        {
            get
            {
                Canvas canvas = _designRoot != null ? _designRoot.GetComponentInParent<Canvas>() : null;
                if (canvas != null) canvas = canvas.rootCanvas;
                return canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            }
        }

        private Vector2 WorldToDesignLocal(Vector2 worldPosition)
        {
            if (_designRoot == null)
            {
                return Vector2.zero;
            }

            Camera cam = _boot != null ? _boot.Camera : null;
            Vector2 screenPos = RectTransformUtility.WorldToScreenPoint(cam, worldPosition);
            return RectTransformUtility.ScreenPointToLocalPointInRectangle(_designRoot, screenPos, UiEventCamera, out Vector2 local)
                ? local
                : Vector2.zero;
        }

        private void CaptureRewardClaimOrigin()
        {
            if (_designRoot == null || _popups == null || _popups.Top == null)
            {
                _rewardClaimOriginLocal = new Vector2(0f, 80f);
                return;
            }

            Transform originNode = _popups.Top.transform.Find("Frame/Money") ?? _popups.Top.transform.Find("Frame") ?? _popups.Top.transform;
            Vector2 screenPos = RectTransformUtility.WorldToScreenPoint(UiEventCamera, originNode.position);
            _rewardClaimOriginLocal = RectTransformUtility.ScreenPointToLocalPointInRectangle(_designRoot, screenPos, UiEventCamera, out Vector2 local)
                ? local
                : Vector2.zero;
        }

        /// <param name="onTop">Opens it above the popup that is open; that one comes back when this closes.</param>
        private void ShowInfo(string title, string body, string yesLabel, Action yes, bool onTop = false)
        {
            InfoPopup popup = onTop ? _popups.Push<InfoPopup>() : _popups.Replace<InfoPopup>();
            popup?.Bind(title, body, yesLabel, yes);
        }
    }
}
