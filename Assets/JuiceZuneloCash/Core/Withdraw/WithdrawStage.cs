namespace JuiceZuneloCash.Core.Withdraw
{
    /// <summary>
    /// 提现阶段编号与原生提现 SDK 对齐（Casual WithdrawalStage：1=Levels, 2=Qualification, 3=Identity）。
    /// 阶段四审核由 Android 原生层处理，本地不再进入审核阶段；Review 仅保留给旧存档/旧接口兼容。
    /// </summary>
    public enum WithdrawStage
    {
        /// <summary>阶段一（原生 stage=1）: 等级要求.</summary>
        LevelRequirement = 1,

        /// <summary>阶段二（原生 stage=2）: 获取资格 (累计在线 60 分钟).</summary>
        Eligibility = 2,

        /// <summary>阶段三（原生 stage=3）: 身份验证 (额外获得 1000 美元).</summary>
        IdentityVerification = 3,

        /// <summary>旧本地审核阶段（原生流程不使用，由 Android SDK 处理）。</summary>
        Review = 4,
    }
}
