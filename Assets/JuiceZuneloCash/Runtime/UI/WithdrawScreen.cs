using System;
using System.Collections.Generic;
using JuiceZuneloCash.Core.Session;
using JuiceZuneloCash.Core.Withdraw;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace JuiceZuneloCash.Runtime.UI
{
    /// <summary>
    /// 本地提现界面 (WithdrawScreen.prefab)：界面与交互对齐 Casual 提现页与需求优化说明。
    /// 固定节点均在 prefab 内，本脚本只刷新业务数据、文案与可见状态。
    /// </summary>
    public sealed class WithdrawScreen : UiView
    {
        private const int MaxRows = 5;
        private const float BubbleSeconds = 2.8f;

        [Header("头部与余额")]
        [SerializeField] private Button _close;
        [SerializeField] private Text _balanceText;
        [SerializeField] private Text _titleText;

        [Header("进度卡")]
        [SerializeField] private Text _descriptionText;
        [SerializeField] private Image _barFill;
        [SerializeField] private Text _barText;
        [SerializeField] private Text _detailText;

        [Header("阶段操作与提示气泡")]
        [SerializeField] private Text _formHint;
        private GameObject _goalBubbleRoot;
        [SerializeField] private Button _withdrawNow;
        [SerializeField] private Button _watchAd;
        [SerializeField] private Text _watchAdLabel;

        [Header("提现账户")]
        [SerializeField] private RectTransform _methodForm;
        [SerializeField] private InputField _methodTypeInput;
        [SerializeField] private InputField _accountNameInput;
        [SerializeField] private InputField _accountNumberInput;
        [SerializeField] private Button _saveMethod;

        [Header("提取记录面板")]
        [SerializeField] private RectTransform _history;
        [SerializeField] private Text _historyEmpty;
        [SerializeField] private HistoryRow _historyRowPrefab;

        [SerializeField] private Text _hintText;

        [Header("Casual 对齐新增节点（prefab 中固化）")]
        [SerializeField] private Button _recordsButton;
        [SerializeField] private Button _infoButton;
        [SerializeField] private Button _closeHistoryButton;
        [SerializeField] private RectTransform _statsPanel;
        [SerializeField] private Text _statsTitle;
        [SerializeField] private Text _todayCountText;
        [SerializeField] private Text _avgAmountText;

        private readonly List<HistoryRow> _rows = new List<HistoryRow>();
        private GameUI _ui;
        private float _bubbleHideAt = -1f;
        private bool _showHistory;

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
            _goalBubbleRoot = FindOptional<RectTransform>("Actions/GoalBubble")?.gameObject;
            _formHint = _goalBubbleRoot != null ? _goalBubbleRoot.GetComponentInChildren<Text>(true) : Find<Text>("Actions/FormHint");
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

            _recordsButton = FindOptional<Button>("RecordsButton");
            _infoButton = FindOptional<Button>("InfoButton");
            _closeHistoryButton = FindOptional<Button>("History/CloseHistoryButton");
            _statsPanel = FindOptional<RectTransform>("StatsPanel");
            _statsTitle = FindOptional<Text>("StatsPanel/StatsTitle");
            _todayCountText = FindOptional<Text>("StatsPanel/BlueCard/Value");
            _avgAmountText = FindOptional<Text>("StatsPanel/GreenCard/Value");
        }

        public void Bind(GameUI ui)
        {
            EnsureCollected();
            _ui = ui;
            BindClick(_close, Close);
            BindClick(_withdrawNow, ShowGoalBubble);
            BindClick(_watchAd, () => _ui.OnWatchTimeAdClicked());
            BindClick(_recordsButton, ToggleHistory);
            BindClick(_closeHistoryButton, HideHistory);
            BindClick(_infoButton, ShowGoalBubble);
            BindClick(_saveMethod, CommitAccountInput);

            if (_accountNumberInput != null)
            {
                _accountNumberInput.onEndEdit.RemoveListener(OnAccountEndEdit);
                _accountNumberInput.onEndEdit.AddListener(OnAccountEndEdit);
            }
        }

        private static void BindClick(Button button, UnityEngine.Events.UnityAction action)
        {
            if (button == null) return;
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(action);
        }

        public void Show()
        {
            gameObject.SetActive(true);
            IsOpen = true;
            _showHistory = false;
            _bubbleHideAt = -1f;
            if (_goalBubbleRoot != null) _goalBubbleRoot.SetActive(false);
            else if (_formHint != null) _formHint.gameObject.SetActive(false);
            if (_ui != null && _ui.Session != null)
            {
                _ui.Session.Withdraw.RequestNativeStage();
                Refresh(_ui.Session);
            }
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            _bubbleHideAt = -1f;
            gameObject.SetActive(false);
            if (_ui != null) _ui.OnWithdrawScreenClosed();
        }

        public void ToggleHistory()
        {
            _showHistory = !_showHistory;
            if (_ui != null && _ui.Session != null) Refresh(_ui.Session);
        }

        public void OpenHistoryView()
        {
            _showHistory = true;
            if (_ui != null && _ui.Session != null) Refresh(_ui.Session);
        }

        public void HideHistory()
        {
            _showHistory = false;
            if (_ui != null && _ui.Session != null) Refresh(_ui.Session);
        }

        public void CommitAccountInput()
        {
            if (_ui == null || _ui.Session == null || _accountNumberInput == null) return;
            string account = (_accountNumberInput.text ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(account)) return;

            _ui.Session.SetWithdrawMethod("Account", account, account);
        }

        public void FocusAccountInput()
        {
            if (_accountNumberInput == null || EventSystem.current == null) return;
            EventSystem.current.SetSelectedGameObject(_accountNumberInput.gameObject);
            _accountNumberInput.ActivateInputField();
        }

        private void OnAccountEndEdit(string value)
        {
            CommitAccountInput();
            if (_ui != null && _ui.Session != null) Refresh(_ui.Session);
        }

        private void Update()
        {
            if (!IsOpen) return;
            if (_bubbleHideAt > 0f && Time.unscaledTime >= _bubbleHideAt)
            {
                _bubbleHideAt = -1f;
                if (_goalBubbleRoot != null) _goalBubbleRoot.SetActive(false);
                else if (_formHint != null) _formHint.gameObject.SetActive(false);
            }
        }

        public void ShowGoalBubble()
        {
            if (_ui == null || _ui.Session == null) return;
            ShowGoalBubble(BuildGoalRemainingText(_ui.Session.Withdraw, _ui.Session.GetLevelDisplay()));
        }

        public void ShowGoalBubble(string message)
        {
            if (_formHint == null) return;
            _formHint.text = message ?? string.Empty;
            if (_goalBubbleRoot != null) _goalBubbleRoot.SetActive(true);
            else _formHint.gameObject.SetActive(true);
            _bubbleHideAt = Time.unscaledTime + BubbleSeconds;
        }

        public void Refresh(GameSession session)
        {
            if (!IsOpen) return;

            WithdrawController withdraw = session.Withdraw;
            LevelDisplayInfo display = session.GetLevelDisplay();

            _balanceText.text = WithdrawCopy.FormatCash(session.Wallet.Balance);
            _titleText.text = WithdrawCopy.GetStageTitle(withdraw.Stage);
            if (_descriptionText != null) _descriptionText.text = "Reach 100% progress to withdraw all";

            double progress;
            switch (withdraw.Stage)
            {
                case WithdrawStage.LevelRequirement:
                    progress = display.BigLevelProgress;
                    _barText.text = display.LevelsLeft + "/" + display.TargetLevel;
                    break;

                case WithdrawStage.Eligibility:
                    progress = withdraw.EligibilityProgress;
                    int playedMinutes = Mathf.Max(0, Mathf.FloorToInt((float)withdraw.DisplayMinutesElapsed));
                    int targetMinutes = Mathf.Max(1, Mathf.RoundToInt((float)withdraw.TargetMinutes));
                    _barText.text = playedMinutes + "/" + targetMinutes;
                    break;

                case WithdrawStage.IdentityVerification:
                    progress = withdraw.IdentityProgress;
                    double earned = Math.Max(0d, withdraw.IdentityTarget - withdraw.RemainingIdentityAmount);
                    _barText.text = WithdrawCopy.FormatCash(earned) + "/" + WithdrawCopy.FormatCash(withdraw.IdentityTarget);
                    break;

                default:
                    progress = 1d;
                    _barText.text = "100%";
                    break;
            }

            _barFill.fillAmount = Mathf.Clamp01((float)progress);
            bool stageReady = withdraw.IsStageRequirementMet && withdraw.Stage != WithdrawStage.Review;
            _detailText.text = stageReady ? WithdrawCopy.LevelComplete : BuildGoalRemainingText(withdraw, display);

            // 提现账户输入行常显（对齐参考图 Enter your account），输入框未聚焦时同步已保存账号
            bool hasMethod = withdraw.HasWithdrawMethod;
            _methodForm.gameObject.SetActive(true);
            if (_methodTypeInput != null) _methodTypeInput.gameObject.SetActive(false);
            if (_accountNameInput != null) _accountNameInput.gameObject.SetActive(false);
            if (_saveMethod != null) _saveMethod.gameObject.SetActive(false);
            if (_accountNumberInput != null)
            {
                bool editing = EventSystem.current != null && EventSystem.current.currentSelectedGameObject == _accountNumberInput.gameObject;
                if (!editing) _accountNumberInput.text = hasMethod ? withdraw.Method.AccountNumber : string.Empty;
            }

            // 主按钮统一显示 Withdraw（绿色不带 RV），未达标不禁用（点击弹气泡）
            GameButton mainButton = _withdrawNow.GetComponent<GameButton>();
            if (mainButton != null) mainButton.Configure(GameButtonTexture.Green, false);
            _withdrawNow.gameObject.SetActive(true);
            UiKit.SetEnabled(_withdrawNow, true);
            Text mainLabel = _withdrawNow.transform.Find("Label")?.GetComponent<Text>();
            if (mainLabel != null) mainLabel.text = "Withdraw";

            // 主界面布局照搬参考提现页，不额外放置看视频减时按钮（激励视频减时逻辑仍由 GameUI / NativeBridge 提供）
            _watchAd.gameObject.SetActive(false);

            if (_hintText != null) _hintText.gameObject.SetActive(false);

            // 主内容统计区与提取记录面板切换
            if (_statsPanel != null) _statsPanel.gameObject.SetActive(!_showHistory);
            _history.gameObject.SetActive(_showHistory);
            if (_showHistory)
            {
                ShowHistory(session, withdraw);
            }
            else
            {
                RefreshStats(session, withdraw);
            }
        }

        private void RefreshStats(GameSession session, WithdrawController withdraw)
        {
            if (_statsTitle != null)
            {
                _statsTitle.text = "Withdrawal statistics (" + DateTime.Now.ToString("yyyy/M/d") + ")";
            }

            int localToday = 0;
            double sumToday = 0d;
            DateTime todayLocal = DateTime.Now.Date;
            for (int i = 0; i < withdraw.History.Count; i++)
            {
                DateTime localDate = withdraw.History[i].SubmittedUtc.ToLocalTime().Date;
                if (localDate == todayLocal)
                {
                    localToday++;
                    sumToday += withdraw.History[i].Amount;
                }
            }

            // 与竞品提现页一致的社会证明统计（本地基准值 + 当日真实本地记录合并）
            int baseCount = 19458 + (int)(DateTime.Now.DayOfYear % 37);
            if (_todayCountText != null) _todayCountText.text = (baseCount + localToday).ToString();
            double avg = localToday > 0 ? (470.37 + sumToday / localToday * 0.05d) : 470.37;
            if (_avgAmountText != null) _avgAmountText.text = WithdrawCopy.FormatCash(avg);
        }

        public void RefreshLive(GameSession session)
        {
            if (!IsOpen) return;
            if (_showHistory)
            {
                ShowHistory(session, session.Withdraw);
            }
            else
            {
                Refresh(session);
            }
        }

        private void ShowHistory(GameSession session, WithdrawController withdraw)
        {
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
                ((RectTransform)row.transform).anchoredPosition = new Vector2(38f, -(230f + shown * 96f));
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

            if (_historyEmpty != null)
            {
                _historyEmpty.gameObject.SetActive(shown == 0);
            }
        }

        private static string BuildGoalRemainingText(WithdrawController withdraw, in LevelDisplayInfo display)
        {
            switch (withdraw.Stage)
            {
                case WithdrawStage.LevelRequirement:
                    return Mathf.Max(0, display.LevelsLeft) + " left to withdraw instantly";

                case WithdrawStage.Eligibility:
                    int minutes = Mathf.Max(0, Mathf.CeilToInt((float)(withdraw.DisplayMinutesRemaining - 1e-6)));
                    return minutes + " min left to withdraw instantly";

                case WithdrawStage.IdentityVerification:
                    return WithdrawCopy.FormatCash(Math.Max(0d, withdraw.RemainingIdentityAmount)) + " left to withdraw instantly";

                default:
                    return WithdrawCopy.LevelComplete;
            }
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
                    return "Failed";
            }
        }

        private static string FormatCountdown(TimeSpan span)
        {
            if (span <= TimeSpan.Zero) return "finishing...";
            return (int)span.TotalDays + "d " + span.Hours + "h " + span.Minutes + "m";
        }
    }
}
