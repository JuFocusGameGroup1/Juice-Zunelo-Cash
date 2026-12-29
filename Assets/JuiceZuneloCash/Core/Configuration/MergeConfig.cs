using System;

namespace JuiceZuneloCash.Core.Configuration
{
    /// <summary>合成元素 (doc §三（一）, 表2).</summary>
    [Serializable]
    public sealed class MergeConfig
    {
        /// <summary>最高 16 级. Two max-tier elements merge into nothing (vanish).</summary>
        public int MaxTier;

        /// <summary>前 4 级初始解锁; the rest unlock on first merge.</summary>
        public int InitiallyUnlockedTiers;

        /// <summary>9～16 级每次合成额外获得金额.</summary>
        public int FirstRewardedTier;

        /// <summary>Index = resulting tier, index 0 unused. Tiers below FirstRewardedTier are 0.</summary>
        public double[] TierRewards = new double[0];

        public double GetTierReward(int tier)
        {
            if (tier < 0 || tier >= TierRewards.Length)
            {
                return 0;
            }

            return TierRewards[tier];
        }
    }
}
