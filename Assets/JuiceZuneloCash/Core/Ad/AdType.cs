namespace JuiceZuneloCash.Core.Ad
{
    public enum AdType
    {
        /// <summary>插屏.</summary>
        Interstitial = 0,

        /// <summary>激励视频.</summary>
        Rewarded = 1,
    }

    /// <summary>The three interstitial scenarios of doc §三（七）.</summary>
    public enum InterstitialTrigger
    {
        /// <summary>通关结算/幸运加成界面时点击领取普通奖励（非激励视频）.</summary>
        RewardClaimedWithoutAd = 0,

        /// <summary>失败后重新开始.</summary>
        RestartAfterFail = 1,

        /// <summary>主动点击重新开始.</summary>
        ManualRestart = 2,
    }
}
