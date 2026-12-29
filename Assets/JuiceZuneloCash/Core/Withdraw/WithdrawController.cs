using System;
using System.Collections.Generic;
using JuiceZuneloCash.Core.Configuration;
using JuiceZuneloCash.Core.Services;

namespace JuiceZuneloCash.Core.Withdraw
{
    /// <summary>
    /// The four-stage withdrawal state machine (doc §四). It owns stage progress and the review
    /// history; the wallet is updated by <see cref="Session.GameSession"/> in reaction to its events.
    /// </summary>
    public sealed class WithdrawController
    {
        private readonly WithdrawConfig _config;
        private readonly IClock _clock;
        private readonly List<TimeBand> _bands;
        private readonly List<ReviewEntry> _history = new List<ReviewEntry>();
        private int _playerLevel = 1;

        public WithdrawController(WithdrawConfig config, IClock clock)
        {
            _config = config;
            _clock = clock;
            _bands = new List<TimeBand>(config.Eligibility.Bands);
            _bands.Sort((a, b) => a.ProgressFrom.CompareTo(b.ProgressFrom));
            TargetLevel = config.LevelRequirement.FirstWithdrawalTargetLevel;
            RemainingIdentityAmount = config.Identity.TargetAmount;
        }

        public WithdrawStage Stage { get; private set; } = WithdrawStage.LevelRequirement;

        /// <summary>首次提现使用表1，非首次使用表2.</summary>
        public bool IsFirstWithdrawal { get; private set; } = true;

        public int CompletedWithdrawals { get; private set; }

        /// <summary>Player level the current withdrawal cycle is waiting for.</summary>
        public int TargetLevel { get; private set; }

        /// <summary>Real seconds of online play banked during 阶段二.</summary>
        public double RealSecondsAccumulated { get; private set; }

        /// <summary>Cash still to earn during 阶段三.</summary>
        public double RemainingIdentityAmount { get; private set; }

        public WithdrawMethod Method { get; private set; } = new WithdrawMethod();

        public bool HasWithdrawMethod => Method != null && Method.IsFilled;

        /// <summary>Entries in submission order; use <see cref="GetSortedHistory"/> for the UI.</summary>
        public IReadOnlyList<ReviewEntry> History => _history;

        public event Action<WithdrawStage, WithdrawStage> StageChanged;

        public event Action ProgressChanged;

        public event Action MethodChanged;

        public event Action<ReviewEntry> ReviewSubmitted;

        public event Action<ReviewEntry> ReviewFailed;

        public event Action<ReviewEntry> ReviewCompleted;

        // ---- 阶段一: 等级要求 ------------------------------------------------

        public bool IsLevelRequirementMet => _playerLevel >= TargetLevel;

        public void NotifyPlayerLevel(int level)
        {
            if (level == _playerLevel)
            {
                return;
            }

            _playerLevel = level;
            ProgressChanged?.Invoke();
        }

        // ---- 阶段二: 获取资格 ------------------------------------------------

        public double TargetMinutes => _config.Eligibility.TargetMinutes;

        /// <summary>Real seconds the player must actually play for the 60 displayed minutes (114 with the doc's bands).</summary>
        public double RequiredRealSeconds => DisplayMinutesToRealSeconds(TargetMinutes);

        public double DisplayMinutesElapsed => RealSecondsToDisplayMinutes(RealSecondsAccumulated);

        public double DisplayMinutesRemaining => Math.Max(0, TargetMinutes - DisplayMinutesElapsed);

        public double EligibilityProgress => TargetMinutes <= 0 ? 1 : Math.Clamp(DisplayMinutesElapsed / TargetMinutes, 0, 1);

        public bool IsEligibilityMet => RealSecondsAccumulated + 1e-6 >= RequiredRealSeconds;

        public void AddPlaySeconds(double realSeconds)
        {
            if (Stage != WithdrawStage.Eligibility || IsEligibilityMet || realSeconds <= 0)
            {
                return;
            }

            RealSecondsAccumulated = Math.Min(RequiredRealSeconds, RealSecondsAccumulated + realSeconds);
            ProgressChanged?.Invoke();
        }

        /// <summary>
        /// 看激励视频每次缩短 5 分钟实际时间. Returns the number of real seconds removed
        /// (0 when there is nothing left to skip).
        /// </summary>
        public double ApplyRewardedTimeReduction()
        {
            if (Stage != WithdrawStage.Eligibility || IsEligibilityMet)
            {
                return 0;
            }

            double before = RealSecondsAccumulated;
            RealSecondsAccumulated = Math.Max(0, RealSecondsAccumulated - _config.Eligibility.RewardedAdReductionMinutes * 60.0);
            if (before != RealSecondsAccumulated)
            {
                ProgressChanged?.Invoke();
            }

            return before - RealSecondsAccumulated;
        }

        /// <summary>表8: piecewise-linear real→display mapping.</summary>
        public double RealSecondsToDisplayMinutes(double realSeconds)
        {
            double realMinutes = Math.Max(0, realSeconds) / 60.0;
            double displayed = 0;
            for (int i = 0; i < _bands.Count; i++)
            {
                double from = _bands[i].ProgressFrom * TargetMinutes;
                double to = (i + 1 < _bands.Count ? _bands[i + 1].ProgressFrom : 1) * TargetMinutes;
                double bandDisplay = Math.Max(0, to - from);
                double ratio = Math.Max(1e-6, _bands[i].RealPerDisplayed);
                double bandReal = bandDisplay * ratio;
                if (realMinutes >= bandReal)
                {
                    displayed += bandDisplay;
                    realMinutes -= bandReal;
                }
                else
                {
                    displayed += realMinutes / ratio;
                    realMinutes = 0;
                    break;
                }
            }

            return Math.Min(TargetMinutes, displayed);
        }

        public double DisplayMinutesToRealSeconds(double displayMinutes)
        {
            double remainingDisplay = Math.Clamp(displayMinutes, 0, TargetMinutes);
            double realMinutes = 0;
            for (int i = 0; i < _bands.Count && remainingDisplay > 0; i++)
            {
                double from = _bands[i].ProgressFrom * TargetMinutes;
                double to = (i + 1 < _bands.Count ? _bands[i + 1].ProgressFrom : 1) * TargetMinutes;
                double bandDisplay = Math.Max(0, to - from);
                double inBand = Math.Min(bandDisplay, remainingDisplay);
                realMinutes += inBand * Math.Max(1e-6, _bands[i].RealPerDisplayed);
                remainingDisplay -= inBand;
            }

            return realMinutes * 60.0;
        }

        // ---- 阶段三: 身份验证 ------------------------------------------------

        public double IdentityTarget => _config.Identity.TargetAmount;

        public bool IsIdentityMet => RemainingIdentityAmount <= 1e-9;

        public double IdentityProgress => IdentityTarget <= 0
            ? 1
            : Math.Clamp(1 - RemainingIdentityAmount / IdentityTarget, 0, 1);

        /// <summary>
        /// Counts a reward towards the $1000 and returns how much of it was actually needed.
        /// Rewards earned after the requirement is met no longer count.
        /// </summary>
        public double RegisterIdentityProgress(double amount)
        {
            if (Stage != WithdrawStage.IdentityVerification || amount <= 0 || IsIdentityMet)
            {
                return 0;
            }

            double counted = Math.Min(amount, RemainingIdentityAmount);
            RemainingIdentityAmount -= counted;
            if (IsIdentityMet)
            {
                RemainingIdentityAmount = 0;
            }

            ProgressChanged?.Invoke();
            return counted;
        }

        // ---- Stage flow ------------------------------------------------------

        public bool IsStageRequirementMet
        {
            get
            {
                switch (Stage)
                {
                    case WithdrawStage.LevelRequirement: return IsLevelRequirementMet;
                    case WithdrawStage.Eligibility: return IsEligibilityMet;
                    case WithdrawStage.IdentityVerification: return IsIdentityMet;
                    default: return false;
                }
            }
        }

        /// <summary>
        /// Withdraw Now: moves from 阶段一 to 阶段二 or from 阶段二 to 阶段三. Leaving 阶段三
        /// is a submission, see <see cref="SubmitForReview"/>.
        /// </summary>
        public bool CanAdvance
        {
            get
            {
                if (Stage != WithdrawStage.LevelRequirement && Stage != WithdrawStage.Eligibility)
                {
                    return false;
                }

                return IsStageRequirementMet;
            }
        }

        public bool Advance()
        {
            if (!CanAdvance)
            {
                return false;
            }

            WithdrawStage from = Stage;
            if (Stage == WithdrawStage.LevelRequirement)
            {
                Stage = WithdrawStage.Eligibility;
                RealSecondsAccumulated = 0;
            }
            else
            {
                EnterIdentityVerification();
            }

            RaiseStageChanged(from);
            return true;
        }

        private void EnterIdentityVerification()
        {
            Stage = WithdrawStage.IdentityVerification;
            RemainingIdentityAmount = IdentityTarget;
        }

        // ---- 阶段四: 提取审核 ------------------------------------------------

        /// <summary>Submits the withdrawal once identity is verified and locks the stage to Review.</summary>
        public ReviewEntry SubmitForReview(double amount)
        {
            if (Stage != WithdrawStage.IdentityVerification || !IsIdentityMet || amount <= 0)
            {
                return null;
            }

            WithdrawStage from = Stage;
            Stage = WithdrawStage.Review;
            ReviewEntry entry = AddEntry(amount);
            RaiseStageChanged(from);
            ReviewSubmitted?.Invoke(entry);
            return entry;
        }

        public TimeSpan ReviewCountdown => TimeSpan.FromDays(_config.Review.CountdownDays);

        /// <summary>Ends every extracting review whose 7-day countdown has run out (always as failed).</summary>
        public void Tick(DateTime utcNow)
        {
            List<ReviewEntry> expired = null;
            for (int i = 0; i < _history.Count; i++)
            {
                ReviewEntry entry = _history[i];
                if (entry.Status != ReviewStatus.Extracting)
                {
                    continue;
                }

                if (utcNow - entry.SubmittedUtc >= ReviewCountdown)
                {
                    entry.Fail(utcNow);
                    (expired ?? (expired = new List<ReviewEntry>())).Add(entry);
                }
            }

            if (expired == null)
            {
                return;
            }

            for (int i = 0; i < expired.Count; i++)
            {
                ReviewFailed?.Invoke(expired[i]);
            }

            ProgressChanged?.Invoke();
        }

        public bool TryGetEntry(string id, out ReviewEntry entry)
        {
            entry = _history.Find(e => e.Id == id);
            return entry != null;
        }

        /// <summary>
        /// A failed record can be resubmitted to start another 7-day countdown. Only one review may
        /// be extracting at a time, so a failed entry cannot be resubmitted while another one runs.
        /// </summary>
        public bool CanResubmit(string entryId)
        {
            return Stage == WithdrawStage.Review
                   && TryGetEntry(entryId, out ReviewEntry entry)
                   && entry.Status == ReviewStatus.Failed
                   && !HasExtractingEntry();
        }

        /// <summary>每次新的提取审核都在历史记录中单独新增一条.</summary>
        public ReviewEntry Resubmit(string entryId)
        {
            if (!CanResubmit(entryId))
            {
                return null;
            }

            TryGetEntry(entryId, out ReviewEntry previous);
            ReviewEntry entry = AddEntry(previous.Amount);
            ReviewSubmitted?.Invoke(entry);
            return entry;
        }

        public bool HasExtractingEntry()
        {
            for (int i = 0; i < _history.Count; i++)
            {
                if (_history[i].Status == ReviewStatus.Extracting)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Marks a review as paid out and restarts the flow from 阶段一 with the non-first
        /// requirement (+50 levels). The documented flow never reaches this on its own.
        /// </summary>
        public bool CompleteReview(string entryId)
        {
            if (Stage != WithdrawStage.Review
                || !TryGetEntry(entryId, out ReviewEntry entry)
                || entry.Status != ReviewStatus.Extracting)
            {
                return false;
            }

            entry.Complete(_clock.UtcNow);
            CompletedWithdrawals++;
            IsFirstWithdrawal = false;
            TargetLevel += _config.LevelRequirement.AdditionalLevelsPerWithdrawal;

            WithdrawStage from = Stage;
            Stage = WithdrawStage.LevelRequirement;
            RealSecondsAccumulated = 0;
            RemainingIdentityAmount = IdentityTarget;
            RaiseStageChanged(from);
            ReviewCompleted?.Invoke(entry);
            return true;
        }

        private ReviewEntry AddEntry(double amount)
        {
            var entry = new ReviewEntry(Guid.NewGuid().ToString("N"), _clock.UtcNow, amount, _history.Count + 1);
            _history.Add(entry);
            return entry;
        }

        /// <summary>提取记录界面排序: 提取中高于失败，最新状态变更的在上.</summary>
        public List<ReviewEntry> GetSortedHistory()
        {
            var sorted = new List<ReviewEntry>(_history);
            sorted.Sort((a, b) =>
            {
                int rankA = StatusRank(a.Status);
                int rankB = StatusRank(b.Status);
                if (rankA != rankB)
                {
                    return rankB.CompareTo(rankA);
                }

                return b.StatusChangedUtcTicks.CompareTo(a.StatusChangedUtcTicks);
            });
            return sorted;
        }

        private static int StatusRank(ReviewStatus status)
        {
            switch (status)
            {
                case ReviewStatus.Extracting: return 2;
                case ReviewStatus.Success: return 1;
                default: return 0;
            }
        }

        // ---- 提现方式 --------------------------------------------------------

        public void SetMethod(WithdrawMethod method)
        {
            Method = (method ?? new WithdrawMethod()).Clone();
            MethodChanged?.Invoke();
        }

        private void RaiseStageChanged(WithdrawStage from)
        {
            StageChanged?.Invoke(from, Stage);
            ProgressChanged?.Invoke();
        }

        // ---- Save support ----------------------------------------------------

        public void SetState(
            WithdrawStage stage,
            bool isFirstWithdrawal,
            int completedWithdrawals,
            int targetLevel,
            double realSecondsAccumulated,
            double remainingIdentityAmount,
            WithdrawMethod method,
            IEnumerable<ReviewEntry> history)
        {
            Stage = stage;
            IsFirstWithdrawal = isFirstWithdrawal;
            CompletedWithdrawals = completedWithdrawals;
            TargetLevel = targetLevel;
            RealSecondsAccumulated = realSecondsAccumulated;
            RemainingIdentityAmount = remainingIdentityAmount;
            Method = (method ?? new WithdrawMethod()).Clone();
            _playerLevel = 1;
            _history.Clear();
            if (history != null)
            {
                _history.AddRange(history);
            }
        }
    }
}
