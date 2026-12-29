using System;

namespace JuiceZuneloCash.Core.Configuration
{
    [Serializable]
    public sealed class EconomyConfig
    {
        /// <summary>
        /// "不看激励: 为激励奖励的十分之一". Applies to level-up, lucky bonus and
        /// identity-verification rewards when the player skips the rewarded video.
        /// </summary>
        public double NoAdRewardMultiplier;

        public int CashDecimals;
    }
}
