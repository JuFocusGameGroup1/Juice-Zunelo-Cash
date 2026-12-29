using System;
using JuiceZuneloCash.Core.Ad;
using JuiceZuneloCash.Core.Items;
using JuiceZuneloCash.Core.Session;
using JuiceZuneloCash.Core.Services;
using JuiceZuneloCash.Core.Withdraw;
using JuiceZuneloCash.Runtime.Art;
using JuiceZuneloCash.Runtime.Board;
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
        private float _liveRefreshTimer;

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
            || (_debug != null && _debug.IsOpen);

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

            if (_transition != null)
            {
                Destroy(_transition.gameObject);
                _transition = null;
            }

            if (_withdraw.IsOpen)
            {
                _withdraw.Close();
            }

            if (_debug.IsOpen)
            {
                _debug.Close();
            }

            _gameScreen.Bind(this);
            _withdraw.Bind(this);
            _debug.Bind(this);
            _targetBubble.Bind(OnTargetConfirmed);
            _targetBubble.Hide();
            _gameScreen.ShowTargetingHint(null);
            _gameScreen.SetTargetingOverlay(false);
            _gameScreen.RefreshAll(_session, _board);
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

            _liveRefreshTimer += Time.unscaledDeltaTime;
            if (_liveRefreshTimer >= 1f)
            {
                _liveRefreshTimer = 0f;
                _gameScreen.RefreshWithdraw(_session);
                _gameScreen.RefreshCash(_session);
                _withdraw.RefreshLive(_session);
            }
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
            // The queue order in GameSession already puts 幸运加成 before the 升级结算 it coincides with.
            EnqueuePopup(ShowRewardPopup);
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
            _gameScreen.RefreshCash(_session);
            _gameScreen.RefreshLevel(_session);
            _gameScreen.RefreshWithdraw(_session);
            _gameScreen.RefreshChain(_session);
            if (_withdraw.IsOpen)
            {
                _withdraw.Refresh(_session);
            }
        }

        private void OnRewardClaimed(ClaimResult result)
        {
            OnSessionChanged();
        }

        private void OnInventoryChanged(ItemType item)
        {
            _gameScreen.RefreshItems(_session, _board);
        }

        private void OnBoardMerged(MergeReport report)
        {
            _gameScreen.RefreshCash(_session);
            _gameScreen.RefreshLevel(_session);
            _gameScreen.RefreshChain(_session);
        }

        private void OnDispenserChanged()
        {
            _gameScreen.RefreshNext(_session);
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
                Toast("Bomb armed: flick to launch it.");
            }
        }

        private void OnTargetingChanged(ItemType? item)
        {
            _gameScreen.SetTargetingOverlay(item.HasValue);
            if (!item.HasValue)
            {
                _gameScreen.ShowTargetingHint(null);
                _targetBubble.Hide();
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

        public void OnCashClicked()
        {
            OpenWithdrawScreen();
        }

        public void OnWithdrawClicked()
        {
            OpenWithdrawScreen();
        }

        private void OpenWithdrawScreen()
        {
            if (IsModalOpen && !_withdraw.IsOpen)
            {
                return;
            }

            if (!_withdraw.IsOpen)
            {
                _board.CancelTargeting();
                _withdraw.Show();
                UpdateModalState();
            }
            else
            {
                _withdraw.Refresh(_session);
            }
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

            if (type == ItemType.Bomb)
            {
                if (_board.IsBombArmed)
                {
                    _board.DisarmBomb();
                    Toast("Bomb cancelled.");
                    return;
                }

                if (!_session.Inventory.HasAny(ItemType.Bomb))
                {
                    ShowItemRefillOffer(ItemType.Bomb);
                    return;
                }

                _board.ArmBomb();
                return;
            }

            if (!_session.Inventory.HasAny(type))
            {
                ShowItemRefillOffer(type);
                return;
            }

            if (_board.TargetingItem == type)
            {
                _board.CancelTargeting();
                return;
            }

            _board.BeginTargeting(type);
        }

        /// <summary>The "+" badge of an empty item slot: offers a refill through a rewarded video.</summary>
        public void OnAddItemClicked(ItemType type)
        {
            if (IsModalOpen)
            {
                return;
            }

            ShowItemRefillOffer(type);
        }

        private void ShowItemRefillOffer(ItemType item)
        {
            EnqueuePopup(() =>
            {
                Sprite icon = _art != null ? _art.ItemIcon((int)item) : null;
                _popups.Replace(_popups.LevelUpPrefab)?.BindItemRefill(icon, "+1 " + item, "Watch Video",
                    () => WatchRewarded(completed =>
                    {
                        if (completed)
                        {
                            _session.GrantItem(item);
                            Toast("+1 " + item);
                        }
                        else
                        {
                            Toast("Video not completed.");
                        }
                    }));
            });
        }

        /// <summary>The player taps a cup: "This one?" + Yes appear at the cup (教程2).</summary>
        private void OnElementSelected(MergeElement element, ItemType item)
        {
            if (item == ItemType.Upgrade && element.Tier >= _session.Chain.MaxTier)
            {
                _targetBubble.Hide();
                Toast("This cup is already at the highest level.");
                return;
            }

            Vector3 top = new Vector3(element.transform.position.x, element.Top, 0f);
            _targetBubble.Show(element, item, UiKit.WorldToDesign(_canvas, _designRoot, _boot.Camera, top));
        }

        private void OnTargetConfirmed(MergeElement element, ItemType item)
        {
            if (_session.TryUseItem(item))
            {
                _board.ApplyTargetedItem(element, item);
            }

            _board.CancelTargeting();
        }

        public void OnWithdrawNowClicked()
        {
            WithdrawStage before = _session.Withdraw.Stage;
            if (!_session.AdvanceWithdrawStage(out string reason))
            {
                Toast(reason == "withdraw method required" ? "Fill in your withdraw method first." : "Keep playing to finish this step.");
                _withdraw.Refresh(_session);
                return;
            }

            // 过渡界面: the first visit stops at "Application accepted" and asks the player to
            // complete the stage; coming back finished plays the rest of the checklist.
            switch (_session.Withdraw.Stage)
            {
                case WithdrawStage.Eligibility:
                    _withdraw.Close();
                    ShowTransition(
                        new[] { "Checking environment", "Secure environment", "Checking eligibility", "Application accepted" },
                        WithdrawCopy.GetEligibilityTransitionText(_session.Withdraw.TargetMinutes) + ".",
                        "Continue",
                        () => EnqueuePopup(ShowLevelStartHint));
                    break;

                case WithdrawStage.IdentityVerification:
                    _withdraw.Close();
                    ShowTransition(
                        new[] { "Checking eligibility", "Eligibility approved", "Verifying identity", "Application accepted" },
                        WithdrawCopy.GetIdentityTransitionText(_session.Withdraw.RemainingIdentityAmount),
                        "Earn Now",
                        () => EnqueuePopup(ShowLevelStartHint));
                    break;

                default:
                    if (before == WithdrawStage.IdentityVerification)
                    {
                        ShowTransition(
                            new[] { "Identity verified", "Finalizing transfer", "Withdrawal submitted" },
                            string.Empty,
                            "OK",
                            () => _withdraw.Refresh(_session));
                    }

                    break;
            }
        }

        private void ShowTransition(string[] steps, string finalText, string buttonLabel, Action onDone)
        {
            _transition = TransitionScreen.Show(_transitionScreen, _designRoot, steps, finalText, buttonLabel, () =>
            {
                _transition = null;
                onDone?.Invoke();
                UpdateModalState();
            });
            UpdateModalState();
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
            _boot.Ads.ShowRewarded(completed =>
            {
                _session.Ads.NotifyAdShown(AdType.Rewarded);
                onCompleted(completed);
            });
        }

        // ---- Popups ---------------------------------------------------------------------

        private void ShowTutorial()
        {
            _popups.Replace<TutorialPopup>()?.Bind(() => _session.MarkCompleteTutorial());
        }

        private void ShowLevelStartHint()
        {
            // 标题标注现有金额; 内容随阶段 (画板 1: "Win 96 more levels\nto withdraw $ 7.55 instantly!")
            WithdrawController withdraw = _session.Withdraw;
            LevelDisplayInfo display = _session.GetLevelDisplay();
            string balance = WithdrawCopy.FormatCash(_session.Wallet.Balance);
            _popups.Replace<LevelStartHintPopup>()?.Bind(balance, StageHintText(withdraw, display, balance));
        }

        private static string StageHintText(WithdrawController withdraw, in LevelDisplayInfo display, string balance)
        {
            const string Green = "<color=#5CC21F>";
            const string Orange = "<color=#F08A1E>";
            string tail = "withdraw " + Orange + balance + "</color> instantly!";
            switch (withdraw.Stage)
            {
                case WithdrawStage.LevelRequirement when !withdraw.IsLevelRequirementMet:
                    int levels = display.LevelsLeft;
                    return "Win " + Green + levels + (levels == 1 ? " more level</color>\nto " : " more levels</color>\nto ") + tail;

                case WithdrawStage.Eligibility when !withdraw.IsEligibilityMet:
                    int minutes = (int)Math.Ceiling(withdraw.DisplayMinutesRemaining);
                    return "Play " + Green + minutes + (minutes == 1 ? " more minute</color>\nto " : " more minutes</color>\nto ") + tail;

                case WithdrawStage.IdentityVerification when !withdraw.IsIdentityMet:
                    return "Win " + Green + WithdrawCopy.FormatCash(withdraw.RemainingIdentityAmount) + "</color> more to\nwithdraw all instantly!";

                case WithdrawStage.Review:
                    return "Your withdrawal is\nbeing processed...";

                default:
                    return "You can now withdraw\n" + Orange + balance + "</color> instantly!";
            }
        }

        private void ShowRewardPopup()
        {
            PendingReward pending = _session.PeekPendingReward();
            if (pending == null)
            {
                return;
            }

            void ClaimAd(bool completed)
            {
                if (completed)
                {
                    _session.ClaimPendingReward(true);
                }
                else
                {
                    Toast("Video not completed, reward still waiting.");
                    EnqueuePopup(ShowRewardPopup);
                }
            }

            // 不显示进度条，金额为看激励获得的值
            _popups.Replace(pending.Kind == PendingRewardKind.LuckyBonus ? _popups.LuckyBonusPrefab : _popups.LevelUpPrefab)
                ?.Bind("$+" + WithdrawCopy.FormatAmount(pending.AdAmount), "Only Claim +" + WithdrawCopy.FormatCash(pending.NoAdAmount),
                    () => WatchRewarded(ClaimAd), () => _session.ClaimPendingReward(false));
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
        }

        private void ShowSettingsPopup()
        {
            // The popup stays while a toggle flips, and underneath the policy / terms until they close.
            _popups.Replace<SettingsPopup>()?.Bind(
                () => _session.Settings,
                index =>
                {
                    SessionSettings settings = _session.Settings.Clone();
                    if (index == 0)
                    {
                        settings.Music = !settings.Music;
                    }
                    else if (index == 1)
                    {
                        settings.Sound = !settings.Sound;
                    }
                    else
                    {
                        settings.Vibration = !settings.Vibration;
                    }

                    _session.UpdateSettings(settings);
                },
                () => ShowInfo("Privacy Policy", "Not part of this build yet.", "OK", null, true),
                () => ShowInfo("User Terms", "Not part of this build yet.", "OK", null, true));
        }

        /// <param name="onTop">Opens it above the popup that is open; that one comes back when this closes.</param>
        private void ShowInfo(string title, string body, string yesLabel, Action yes, bool onTop = false)
        {
            InfoPopup popup = onTop ? _popups.Push<InfoPopup>() : _popups.Replace<InfoPopup>();
            popup?.Bind(title, body, yesLabel, yes);
        }
    }
}
