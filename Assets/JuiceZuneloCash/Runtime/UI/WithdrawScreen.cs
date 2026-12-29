using System;
using System.Collections.Generic;
using System.Text;
using JuiceZuneloCash.Core.Session;
using JuiceZuneloCash.Core.Withdraw;
using UnityEngine;
using UnityEngine.UI;

namespace JuiceZuneloCash.Runtime.UI
{
    /// <summary>
    /// 提现界面 (WithdrawScreen.prefab) on the beach background: balance, stage title, goal
    /// description, progress bar, the stage's action (Withdraw Now / 激励视频), the 提现方式 form
    /// and the 提取记录 list. Everything but the record rows is part of the prefab; rows are
    /// instances of HistoryRow.prefab.
    /// </summary>
    public sealed class WithdrawScreen : UiView
    {
        private const int MaxRows = 4;

        [Header("头部")]
        [SerializeField] private Button _close;
        [SerializeField] private Text _balanceText;
        [SerializeField] private Text _titleText;
        [SerializeField] private Text _descriptionText;
        [SerializeField] private Image _barFill;
        [SerializeField] private Text _barText;
        [SerializeField] private Text _detailText;

        [Header("阶段操作")]
        [SerializeField] private Text _formHint;
        [SerializeField] private Button _withdrawNow;
        [SerializeField] private Button _watchAd;
        [SerializeField] private Text _watchAdLabel;

        [Header("提现方式")]
        [SerializeField] private RectTransform _methodForm;
        [SerializeField] private InputField _methodTypeInput;
        [SerializeField] private InputField _accountNameInput;
        [SerializeField] private InputField _accountNumberInput;
        [SerializeField] private Button _saveMethod;

        [Header("提取记录")]
        [SerializeField] private RectTransform _history;
        [SerializeField] private Text _historyEmpty;
        [SerializeField] private HistoryRow _historyRowPrefab;

        [SerializeField] private Text _hintText;

        private readonly List<HistoryRow> _rows = new List<HistoryRow>();
        private GameUI _ui;

        public bool IsOpen { get; private set; }

        protected override void Collect()
        {
            _close = Find<Button>("Close");
            _balanceText = Find<Text>("Balance");
            _titleText = Find<Text>("Title");
            _descriptionText = Find<Text>("Description");
            _barFill = Find<Image>("BarFill");
            _barText = Find<Text>("BarText");
            _detailText = Find<Text>("Detail");
            _formHint = Find<Text>("Actions/FormHint");
            _withdrawNow = Find<Button>("Actions/WithdrawNow");
            _watchAd = Find<Button>("Actions/WatchAd");
            _watchAdLabel = Find<Text>("Actions/WatchAd/Label");
            _methodForm = Find<RectTransform>("MethodForm");
            _methodTypeInput = Find<InputField>("MethodForm/MethodType");
            _accountNameInput = Find<InputField>("MethodForm/AccountName");
            _accountNumberInput = Find<InputField>("MethodForm/AccountNumber");
            _saveMethod = Find<Button>("MethodForm/Save");
            _history = Find<RectTransform>("History");
            _historyEmpty = Find<Text>("History/Empty");
            _hintText = Find<Text>("Hint");
        }

        /// <summary>Wires the buttons to the controller; safe to call again after a session restart.</summary>
        public void Bind(GameUI ui)
        {
            EnsureCollected();
            _ui = ui;
            _close.onClick.RemoveAllListeners();
            _close.onClick.AddListener(Close);
            _saveMethod.onClick.RemoveAllListeners();
            _saveMethod.onClick.AddListener(SaveMethod);
            _withdrawNow.onClick.RemoveAllListeners();
            _withdrawNow.onClick.AddListener(_ui.OnWithdrawNowClicked);
            _watchAd.onClick.RemoveAllListeners();
            _watchAd.onClick.AddListener(_ui.OnWatchTimeAdClicked);
        }

        public void Show()
        {
            gameObject.SetActive(true);
            IsOpen = true;
            Refresh(_ui.Session);
        }

        public void Close()
        {
            if (!IsOpen)
            {
                return;
            }

            IsOpen = false;
            gameObject.SetActive(false);
            _ui.OnWithdrawScreenClosed();
        }

        private void SaveMethod()
        {
            _ui.Session.SetWithdrawMethod(_methodTypeInput.text, _accountNameInput.text, _accountNumberInput.text);
            if (_ui.Session.Withdraw.HasWithdrawMethod)
            {
                _ui.Toast("Withdraw method saved.");
            }
            else
            {
                _ui.Toast("Please fill in every field.");
            }

            Refresh(_ui.Session);
        }

        // ---- Refresh -----------------------------------------------------------------

        public void Refresh(GameSession session)
        {
            if (!IsOpen)
            {
                return;
            }

            WithdrawController withdraw = session.Withdraw;
            LevelDisplayInfo display = session.GetLevelDisplay();
            _balanceText.text = WithdrawCopy.FormatCash(session.Wallet.Balance);
            _titleText.text = WithdrawCopy.GetStageTitle(withdraw.Stage);

            var detail = new StringBuilder(160);
            double progress;
            switch (withdraw.Stage)
            {
                case WithdrawStage.LevelRequirement:
                    _descriptionText.text = "Reach Level " + display.TargetLevel + " to withdraw all your cash.";
                    progress = display.TargetLevel <= 1 ? 1 : (display.PlayerLevel + display.ProgressToNextLevel - 1) / (display.TargetLevel - 1);
                    detail.Append("You are Lv ").Append(display.PlayerLevel)
                        .Append(display.MergesToNextLevel > 0 ? "  ·  " + display.MergesToNextLevel + " merges to Lv " + (display.PlayerLevel + 1) : string.Empty)
                        .Append("\nSub-level ").Append(display.SubLevelIndex).Append('/').Append(display.SubLevelCount)
                        .Append("  ·  Level ").Append(display.ActualLevel.ToString("F1")).Append(" / ").Append(display.TargetActualLevel.ToString("F0"));
                    break;

                case WithdrawStage.Eligibility:
                    _descriptionText.text = Math.Ceiling(withdraw.DisplayMinutesRemaining) + " min to withdraw all.\nPlay online to unlock early eligibility.";
                    progress = withdraw.EligibilityProgress;
                    detail.Append("Real play time ").Append(FormatTime(withdraw.RealSecondsAccumulated))
                        .Append(" / ").Append(FormatTime(withdraw.RequiredRealSeconds))
                        .Append("  ·  each video -").Append(session.Config.Withdraw.Eligibility.RewardedAdReductionMinutes.ToString("F0")).Append(" min");
                    break;

                case WithdrawStage.IdentityVerification:
                    _descriptionText.text = WithdrawCopy.GetIdentityTransitionText(withdraw.RemainingIdentityAmount)
                        + "\nEvery level-up and lucky bonus counts while verifying.";
                    progress = withdraw.IdentityProgress;
                    detail.Append("Remaining ").Append(WithdrawCopy.FormatCash(withdraw.RemainingIdentityAmount))
                        .Append("  ·  ").Append((withdraw.IdentityProgress * 100).ToString("F0")).Append("% verified");
                    break;

                default:
                    ReviewEntry active = FindExtracting(withdraw);
                    _descriptionText.text = active != null
                        ? "Withdrawal of " + WithdrawCopy.FormatCash(active.Amount) + " submitted.\nReview ends " + active.SubmittedUtc.Add(withdraw.ReviewCountdown).ToLocalTime().ToString("MM-dd HH:mm") + "."
                        : "Your last review failed. Resubmit from the records below.";
                    progress = 1;
                    detail.Append("Balance ").Append(WithdrawCopy.FormatCash(session.Wallet.Balance))
                        .Append("  ·  available ").Append(WithdrawCopy.FormatCash(session.Wallet.Available))
                        .Append("  ·  extracting ").Append(WithdrawCopy.FormatCash(session.Wallet.Extracting));
                    break;
            }

            _barFill.fillAmount = Mathf.Clamp01((float)progress);
            _barText.text = (progress * 100).ToString("F0") + "%";
            _detailText.text = detail.ToString();
            _hintText.text = withdraw.IsStageRequirementMet && withdraw.Stage != WithdrawStage.Review ? WithdrawCopy.LevelComplete : string.Empty;

            bool hasMethod = withdraw.HasWithdrawMethod;
            bool review = hasMethod && withdraw.Stage == WithdrawStage.Review;
            _methodForm.gameObject.SetActive(!hasMethod);
            _formHint.gameObject.SetActive(!hasMethod);
            if (!hasMethod)
            {
                _methodTypeInput.text = withdraw.Method.MethodType;
                _accountNameInput.text = withdraw.Method.AccountName;
                _accountNumberInput.text = withdraw.Method.AccountNumber;
            }

            // 提取界面按钮: 获取资格阶段未完成时为看激励视频, 其余阶段为 Withdraw Now.
            bool watchAd = hasMethod && withdraw.Stage == WithdrawStage.Eligibility && !withdraw.IsEligibilityMet;
            bool withdrawNow = hasMethod && !review && !watchAd;
            _withdrawNow.gameObject.SetActive(withdrawNow);
            _watchAd.gameObject.SetActive(watchAd);
            if (withdrawNow)
            {
                UiKit.SetEnabled(_withdrawNow, withdraw.IsStageRequirementMet);
            }

            if (watchAd)
            {
                _watchAdLabel.text = "Video  -" + session.Config.Withdraw.Eligibility.RewardedAdReductionMinutes.ToString("F0") + " min";
            }

            _history.gameObject.SetActive(review);
            if (review)
            {
                ShowHistory(withdraw);
            }
        }

        /// <summary>Countdown texts only; cheap enough to call a few times per second.</summary>
        public void RefreshLive(GameSession session)
        {
            if (!IsOpen || session.Withdraw.Stage != WithdrawStage.Review)
            {
                return;
            }

            ShowHistory(session.Withdraw);
        }

        private void ShowHistory(WithdrawController withdraw)
        {
            // 提取记录界面: 时间 + 本次提取金额 + 状态, 提取中 above 失败, newest change on top.
            List<ReviewEntry> sorted = withdraw.GetSortedHistory();
            int shown = 0;
            for (int i = 0; i < sorted.Count && shown < MaxRows; i++)
            {
                ReviewEntry entry = sorted[i];
                if (shown >= _rows.Count)
                {
                    _rows.Add(Instantiate(_historyRowPrefab, _history, false));
                }

                HistoryRow row = _rows[shown];
                row.gameObject.SetActive(true);
                ((RectTransform)row.transform).anchoredPosition = new Vector2(38f, -(526f + shown * 100f));
                string id = entry.Id;
                row.Bind(
                    entry.SubmittedUtc.ToLocalTime().ToString("MM-dd HH:mm"),
                    WithdrawCopy.FormatCash(entry.Amount),
                    DescribeStatus(entry, withdraw),
                    entry.Status == ReviewStatus.Failed && withdraw.CanResubmit(entry.Id),
                    () => _ui.OnResubmitClicked(id));
                shown++;
            }

            for (int i = shown; i < _rows.Count; i++)
            {
                _rows[i].gameObject.SetActive(false);
            }

            _historyEmpty.gameObject.SetActive(shown == 0);
        }

        private string DescribeStatus(ReviewEntry entry, WithdrawController withdraw)
        {
            switch (entry.Status)
            {
                case ReviewStatus.Extracting:
                    return "Extracting...  " + FormatCountdown(entry.SubmittedUtc.Add(withdraw.ReviewCountdown) - _ui.Clock.UtcNow);
                case ReviewStatus.Success:
                    return "Success";
                default:
                    // The Resubmit button beside the text says the rest.
                    return "Failed";
            }
        }

        private static ReviewEntry FindExtracting(WithdrawController withdraw)
        {
            for (int i = 0; i < withdraw.History.Count; i++)
            {
                if (withdraw.History[i].Status == ReviewStatus.Extracting)
                {
                    return withdraw.History[i];
                }
            }

            return null;
        }

        private static string FormatCountdown(TimeSpan span)
        {
            if (span <= TimeSpan.Zero)
            {
                return "finishing...";
            }

            return (int)span.TotalDays + "d " + span.Hours + "h " + span.Minutes + "m left";
        }

        private static string FormatTime(double seconds)
        {
            var span = TimeSpan.FromSeconds(seconds);
            return (int)span.TotalMinutes + " min " + span.Seconds + " s";
        }
    }
}
