using System;
using System.Collections.Generic;

namespace JuiceZuneloCash.Core.Configuration
{
    /// <summary>
    /// One row of a withdrawal level table: the requirement level shown on the withdraw button,
    /// how many sub-levels it contains, and the cumulative "实际等级".
    /// </summary>
    [Serializable]
    public sealed class WithdrawLevelRow
    {
        public int RequirementLevel;
        public int SubLevels;
        public int ActualLevel;

        public WithdrawLevelRow()
        {
        }

        public WithdrawLevelRow(int requirementLevel, int subLevels, int actualLevel)
        {
            RequirementLevel = requirementLevel;
            SubLevels = subLevels;
            ActualLevel = actualLevel;
        }
    }

    /// <summary>
    /// Piecewise linear mapping between real time and the time shown to the player (doc 表8).
    /// A band covers display progress from <see cref="ProgressFrom"/> up to the next band.
    /// </summary>
    [Serializable]
    public sealed class TimeBand
    {
        /// <summary>Display progress (0..1) where the band starts.</summary>
        public double ProgressFrom;

        /// <summary>实际:显示, e.g. 2 means two real minutes per displayed minute.</summary>
        public double RealPerDisplayed;

        public TimeBand()
        {
        }

        public TimeBand(double progressFrom, double realPerDisplayed)
        {
            ProgressFrom = progressFrom;
            RealPerDisplayed = realPerDisplayed;
        }
    }

    [Serializable]
    public sealed class IdentityBand
    {
        /// <summary>Progress (0..1) where the band starts.</summary>
        public double ProgressFrom;

        /// <summary>Single reward amount (rewarded-video value) inside the band.</summary>
        public NormalRange Amount = new NormalRange();

        public IdentityBand()
        {
        }

        public IdentityBand(double progressFrom, NormalRange amount)
        {
            ProgressFrom = progressFrom;
            Amount = amount;
        }
    }

    /// <summary>阶段一: 等级要求 (doc §四（一）, 表6/表7).</summary>
    [Serializable]
    public sealed class LevelRequirementStageConfig
    {
        public bool RequireWithdrawMethod = true;

        /// <summary>首次提现使用表1.</summary>
        public List<WithdrawLevelRow> FirstWithdrawalTable = new List<WithdrawLevelRow>();

        /// <summary>非首次提现使用表2.</summary>
        public List<WithdrawLevelRow> SubsequentWithdrawalTable = new List<WithdrawLevelRow>();

        /// <summary>首次提现: 达到 8 级即可提现.</summary>
        public int FirstWithdrawalTargetLevel;

        /// <summary>
        /// "非首次提现…每次需再提升 50 级". How this combines with 表2 is left open by the doc;
        /// implemented as: each completed withdrawal raises the target player level by this amount.
        /// </summary>
        public int AdditionalLevelsPerWithdrawal;
    }

    /// <summary>阶段二: 获取资格 (doc §四（二）, 表8).</summary>
    [Serializable]
    public sealed class EligibilityStageConfig
    {
        /// <summary>累计在线游玩 60 分钟 (shown as remaining minutes).</summary>
        public double TargetMinutes;

        public List<TimeBand> Bands = new List<TimeBand>();

        /// <summary>成功看完任意激励视频可以每次缩短 5 分钟实际时间.</summary>
        public double RewardedAdReductionMinutes;
    }

    /// <summary>阶段三: 身份验证 (doc §四（三）, 表9).</summary>
    [Serializable]
    public sealed class IdentityStageConfig
    {
        /// <summary>额外获得 1000 美元金额.</summary>
        public double TargetAmount;

        public List<IdentityBand> Bands = new List<IdentityBand>();
    }

    /// <summary>阶段四: 提取审核 (doc §四（四）).</summary>
    [Serializable]
    public sealed class ReviewStageConfig
    {
        /// <summary>等待 7 天倒计时.</summary>
        public double CountdownDays;

        /// <summary>
        /// The doc describes the review as "提审 --- 7天倒计时 --- 失败" looping forever, so the
        /// countdown always ends in failure. A future server can still call
        /// <see cref="Withdraw.WithdrawController.CompleteReview"/> to break the loop.
        /// </summary>
        public bool AlwaysFails;
    }

    /// <summary>提现规则 (doc §四).</summary>
    [Serializable]
    public sealed class WithdrawConfig
    {
        public LevelRequirementStageConfig LevelRequirement = new LevelRequirementStageConfig();

        public EligibilityStageConfig Eligibility = new EligibilityStageConfig();

        public IdentityStageConfig Identity = new IdentityStageConfig();

        public ReviewStageConfig Review = new ReviewStageConfig();
    }
}
