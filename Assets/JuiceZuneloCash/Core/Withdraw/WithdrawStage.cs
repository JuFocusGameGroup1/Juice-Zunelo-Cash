namespace JuiceZuneloCash.Core.Withdraw
{
    /// <summary>提现流程由四个顺序阶段组成 (doc §四).</summary>
    public enum WithdrawStage
    {
        /// <summary>阶段一: 等级要求.</summary>
        LevelRequirement = 0,

        /// <summary>阶段二: 获取资格 (累计在线 60 分钟).</summary>
        Eligibility = 1,

        /// <summary>阶段三: 身份验证 (额外获得 1000 美元).</summary>
        IdentityVerification = 2,

        /// <summary>阶段四: 提取审核 (7 天倒计时).</summary>
        Review = 3,
    }
}
