using System;
using System.Collections.Generic;

namespace JuiceZuneloCash.Core.Configuration
{
    [Serializable]
    public sealed class LevelThresholdRow
    {
        /// <summary>Reached level this row describes (合成次数要求是升到该级所需的次数).</summary>
        public int Level;

        /// <summary>Merges required to go from Level - 1 to Level (从上一级升到本级所需次数).</summary>
        public int MergesFromPreviousLevel;

        public LevelThresholdRow()
        {
        }

        public LevelThresholdRow(int level, int mergesFromPreviousLevel)
        {
            Level = level;
            MergesFromPreviousLevel = mergesFromPreviousLevel;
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
        /// 升级门槛, one row per documented level. Values are merges from the previous level to this
        /// level (e.g. 25 for level 6 and 25 for level 7 means 25 merges each step). The last row
        /// ("10及以上: 40") also supplies the per-level cost for every level past it; cumulative
        /// thresholds are summed by <see cref="Progression.LevelProgress"/>.
        /// </summary>
        public List<LevelThresholdRow> Thresholds = new List<LevelThresholdRow>();

        /// <summary>升级奖励规则, sorted by MinLevel.</summary>
        public List<LevelRewardRule> RewardRules = new List<LevelRewardRule>();
    }
}
