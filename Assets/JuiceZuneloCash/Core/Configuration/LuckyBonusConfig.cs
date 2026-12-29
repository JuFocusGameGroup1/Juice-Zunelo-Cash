using System;

namespace JuiceZuneloCash.Core.Configuration
{
    /// <summary>幸运加成 (doc §三（三）).</summary>
    [Serializable]
    public sealed class LuckyBonusConfig
    {
        /// <summary>首次触发在玩家 6 级.</summary>
        public int FirstTriggerLevel;

        /// <summary>此后每隔 15 次合成触发一次（可跨等级计数）.</summary>
        public int IntervalMerges;

        /// <summary>
        /// The doc also says "升级会重置计数" right after "可跨等级计数", which contradicts it.
        /// The explicit parenthetical wins: the counter spans levels by default.
        /// </summary>
        public bool ResetCounterOnLevelUp;

        /// <summary>看激励: 10～30, 均值 23, 标准差 2. Without the ad the reward is 1/10 of this.</summary>
        public NormalRange Reward = new NormalRange();
    }
}
