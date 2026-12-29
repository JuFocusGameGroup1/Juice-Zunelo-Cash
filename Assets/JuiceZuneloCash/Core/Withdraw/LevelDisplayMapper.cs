using System;
using System.Collections.Generic;
using JuiceZuneloCash.Core.Configuration;
using JuiceZuneloCash.Core.Progression;

namespace JuiceZuneloCash.Core.Withdraw
{
    /// <summary>
    /// How the player's progress is presented on the withdraw UI: 玩家等级要求 / 小等级要求 / 实际等级
    /// (doc 表6, 表7). The in-game player level is the gate; sub-levels and 实际等级 only exist
    /// to make the progress look finer.
    /// </summary>
    public struct LevelDisplayInfo
    {
        public int PlayerLevel;

        /// <summary>0..1 progress towards the next player level.</summary>
        public double ProgressToNextLevel;

        /// <summary>Merges still needed for the next player level.</summary>
        public int MergesToNextLevel;

        /// <summary>Requirement level of the current withdrawal cycle (8 for the first one).</summary>
        public int TargetLevel;

        /// <summary>Player levels still needed (玩家等级要求 - 玩家等级).</summary>
        public int LevelsLeft;

        /// <summary>小等级要求 of the player's current level.</summary>
        public int SubLevelCount;

        /// <summary>Sub-levels of the current level already passed.</summary>
        public int SubLevelIndex;

        /// <summary>Fractional running total of sub-levels (实际等级), e.g. 4.5 while halfway through level 5.</summary>
        public double ActualLevel;

        /// <summary>实际等级 the player reaches at the target level (30 for the first withdrawal).</summary>
        public double TargetActualLevel;

        public bool IsTargetReached => LevelsLeft <= 0;
    }

    public static class LevelDisplayMapper
    {
        public static LevelDisplayInfo Compute(
            WithdrawConfig config,
            bool firstWithdrawal,
            LevelProgress levels,
            int targetLevel)
        {
            IReadOnlyList<WithdrawLevelRow> table = firstWithdrawal
                ? config.LevelRequirement.FirstWithdrawalTable
                : config.LevelRequirement.SubsequentWithdrawalTable;

            int playerLevel = Math.Max(1, levels.Level);
            double progress = Math.Clamp(levels.ProgressToNextLevel, 0, 1);
            int subLevels = GetSubLevels(table, playerLevel);
            double actual = GetCumulativeActual(table, playerLevel - 1) + progress * subLevels;

            return new LevelDisplayInfo
            {
                PlayerLevel = playerLevel,
                ProgressToNextLevel = progress,
                MergesToNextLevel = levels.MergesToNextLevel,
                TargetLevel = targetLevel,
                LevelsLeft = Math.Max(0, targetLevel - playerLevel),
                SubLevelCount = subLevels,
                SubLevelIndex = Math.Min(subLevels, (int)Math.Floor(progress * subLevels + 1e-9)),
                ActualLevel = actual,
                TargetActualLevel = GetCumulativeActual(table, targetLevel),
            };
        }

        /// <summary>
        /// 小等级要求 for a requirement level. Levels past the table repeat the last row, so the
        /// non-first table (documented up to 40) keeps growing by 7 sub-levels per level.
        /// </summary>
        public static int GetSubLevels(IReadOnlyList<WithdrawLevelRow> table, int level)
        {
            if (table == null || table.Count == 0)
            {
                return 1;
            }

            WithdrawLevelRow best = null;
            for (int i = 0; i < table.Count; i++)
            {
                if (table[i].RequirementLevel <= level && (best == null || table[i].RequirementLevel > best.RequirementLevel))
                {
                    best = table[i];
                }
            }

            if (best == null)
            {
                best = table[0];
                for (int i = 1; i < table.Count; i++)
                {
                    if (table[i].RequirementLevel < best.RequirementLevel)
                    {
                        best = table[i];
                    }
                }
            }

            return Math.Max(1, best.SubLevels);
        }

        /// <summary>实际等级: running sum of 小等级要求 from level 1 up to <paramref name="level"/>.</summary>
        public static double GetCumulativeActual(IReadOnlyList<WithdrawLevelRow> table, int level)
        {
            double total = 0;
            for (int l = 1; l <= level; l++)
            {
                total += GetSubLevels(table, l);
            }

            return total;
        }
    }
}
