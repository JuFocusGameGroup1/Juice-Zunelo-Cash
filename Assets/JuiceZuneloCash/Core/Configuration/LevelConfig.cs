using System;
using System.Collections.Generic;

namespace JuiceZuneloCash.Core.Configuration
{
    [Serializable]
    public sealed class LevelThresholdRow
    {
        public int Level;
        public int MergesRequired;

        public LevelThresholdRow()
        {
        }

        public LevelThresholdRow(int level, int mergesRequired)
        {
            Level = level;
            MergesRequired = mergesRequired;
        }
    }

    [Serializable]
    public sealed class LevelRewardRule
    {
        /// <summary>The rule applies to every level &gt;= MinLevel up to the next rule's MinLevel.</summary>
        public int MinLevel;

        /// <summary>Reward when the player watches the rewarded video ("看激励").</summary>
        public NormalRange Range = new NormalRange();

        public LevelRewardRule()
        {
        }

        public LevelRewardRule(int minLevel, NormalRange range)
        {
            MinLevel = minLevel;
            Range = range;
        }
    }

    /// <summary>玩家等级 (doc §三（二）, 表3 + 表4).</summary>
    [Serializable]
    public sealed class LevelConfig
    {
        /// <summary>
        /// 升级门槛, one row per documented level. The doc repeats 25 for levels 6 and 7 and 30 for
        /// levels 8 and 9, so a single merge can grant two levels; <see cref="Progression.LevelProgress"/>
        /// reports every level gained in order.
        /// </summary>
        public List<LevelThresholdRow> Thresholds = new List<LevelThresholdRow>();

        /// <summary>
        /// Merges needed for each level past the last row ("10及以上: 40"). Not spelled out in the doc;
        /// later withdrawals need player levels above 10, so the curve has to continue somehow.
        /// </summary>
        public int MergesPerLevelBeyondLast;

        /// <summary>升级奖励规则, sorted by MinLevel.</summary>
        public List<LevelRewardRule> RewardRules = new List<LevelRewardRule>();
    }
}
