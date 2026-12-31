using System;
using System.Collections.Generic;
using JuiceZuneloCash.Core.Configuration;
using JuiceZuneloCash.Core.Progression;

namespace JuiceZuneloCash.Core.Withdraw
{
    /// <summary>
    /// 提现等级要求的显示映射：表里的「玩家等级要求」是提现等级档位，不直接等于玩家真实等级。
    /// LevelBadge 显示换算后的大等级（小进度 = 当前大等级内已完成的小等级数）。
    /// </summary>
    public struct LevelDisplayInfo
    {
        /// <summary>真实实际等级 A（按合成次数升级的等级）。</summary>
        public int ActualPlayerLevel;

        /// <summary>换算后显示的大等级（8.1 的 LevelBadge 上的数字；LevelBar/LevelText 显示真实实际等级）。</summary>
        public int Level;

        /// <summary>当前显示大等级的整体进度 0..1（含小进度与小等级内部进度）。</summary>
        public double BigLevelProgress;

        /// <summary>当前这个小等级内部的进度 0..1（即当前真实等级的升级进度）。</summary>
        public double SubLevelFill;

        /// <summary>距离下一真实等级还差几次合成。</summary>
        public int MergesToNextLevel;

        /// <summary>目标显示大等级（首次 8，非首次为当前大等级累加 40 档，如 48）。</summary>
        public int TargetLevel;

        /// <summary>距离目标还差多少个显示大等级。</summary>
        public int LevelsLeft;

        /// <summary>当前显示大等级的小等级要求（小进度分母）。</summary>
        public int SubLevelCount;

        /// <summary>当前大等级已完成的小进度数（0..SubLevelCount）。</summary>
        public int SubLevelIndex;

        /// <summary>表内连续小等级进度坐标（用于调试与进度展示）。</summary>
        public double ActualLevel;

        /// <summary>目标累计小等级坐标（表1为 30，非首次表2为本轮累计 145）。</summary>
        public double TargetActualLevel;

        public bool IsTargetReached;
    }

    public static class LevelDisplayMapper
    {
        public static LevelDisplayInfo Compute(
            WithdrawConfig config,
            WithdrawController withdraw,
            LevelProgress levels)
        {
            int actualLevel = Math.Max(1, levels.Level);
            double levelProgress = Math.Clamp(levels.ProgressToNextLevel, 0, 1);
            int mergesToNext = levels.MergesToNextLevel;

            if (withdraw.IsFirstWithdrawal)
            {
                IReadOnlyList<WithdrawLevelRow> table = config.LevelRequirement.FirstWithdrawalTable;
                double s = (actualLevel - 1) + levelProgress;
                int targetActual = table.Count > 0 ? GetCumulativeActualInt(table, table.Count) : 0;
                bool met = withdraw.IsLevelRequirementMet;

                int rowIndex = FindRowIndex(table, s);
                int cumPrev = rowIndex > 0 ? GetCumulativeActualInt(table, rowIndex) : 0;
                int subCount = GetRowSubLevels(table, rowIndex);
                double inRow = Math.Clamp(s - cumPrev, 0, subCount);
                int subIndex = Math.Min(subCount, (int)Math.Floor(inRow + 1e-9));
                int bigLevel = table.Count > 0 ? table[rowIndex].RequirementLevel : actualLevel;

                return new LevelDisplayInfo
                {
                    ActualPlayerLevel = actualLevel,
                    Level = bigLevel,
                    BigLevelProgress = met ? 1 : (subCount > 0 ? Math.Clamp(inRow / subCount, 0, 1) : 1),
                    SubLevelFill = met ? 1 : levelProgress,
                    MergesToNextLevel = mergesToNext,
                    TargetLevel = withdraw.TargetLevel,
                    // 对齐 Casual：当前所在大等级尚未走完不计入已完成，已完成档数为 bigLevel - 1（剩余含当前档本身）。
                    LevelsLeft = met ? 0 : Math.Max(0, withdraw.TargetLevel - Math.Max(0, bigLevel - 1)),
                    SubLevelCount = subCount,
                    SubLevelIndex = subIndex,
                    ActualLevel = s,
                    TargetActualLevel = targetActual,
                    IsTargetReached = met,
                };
            }

            IReadOnlyList<WithdrawLevelRow> subsequent = config.LevelRequirement.SubsequentWithdrawalTable;
            double p = Math.Max(0, (actualLevel - withdraw.LevelStageStartActualLevel) + levelProgress);
            int totalTargetActual = subsequent.Count > 0 ? GetCumulativeActualInt(subsequent, subsequent.Count) : 0;
            bool subsequentMet = withdraw.IsLevelRequirementMet;

            int index = subsequentMet ? subsequent.Count - 1 : FindRowIndex(subsequent, p);
            int cumulativeBefore = index > 0 ? GetCumulativeActualInt(subsequent, index) : 0;
            int subLevels = GetRowSubLevels(subsequent, index);
            double withinRow = subsequentMet ? subLevels : Math.Clamp(p - cumulativeBefore, 0, subLevels);
            int completedSubLevels = subsequentMet ? subLevels : Math.Min(subLevels, (int)Math.Floor(withinRow + 1e-9));
            int startBig = withdraw.LevelStageStartBigLevel;
            int displayBig = subsequentMet ? withdraw.TargetLevel : startBig + index;

            return new LevelDisplayInfo
            {
                ActualPlayerLevel = actualLevel,
                Level = displayBig,
                BigLevelProgress = subsequentMet || subLevels <= 0 ? 1 : Math.Clamp(withinRow / subLevels, 0, 1),
                SubLevelFill = subsequentMet ? 1 : levelProgress,
                MergesToNextLevel = mergesToNext,
                TargetLevel = withdraw.TargetLevel,
                LevelsLeft = subsequentMet ? 0 : Math.Max(0, withdraw.TargetLevel - displayBig),
                SubLevelCount = subLevels,
                SubLevelIndex = completedSubLevels,
                ActualLevel = p,
                TargetActualLevel = totalTargetActual,
                IsTargetReached = subsequentMet,
            };
        }

        private static int FindRowIndex(IReadOnlyList<WithdrawLevelRow> table, double progressUnits)
        {
            if (table == null || table.Count == 0)
            {
                return 0;
            }

            double cumulative = 0;
            for (int i = 0; i < table.Count; i++)
            {
                cumulative += Math.Max(0, table[i].SubLevels);
                if (progressUnits < cumulative - 1e-9)
                {
                    return i;
                }
            }

            return table.Count - 1;
        }

        private static int GetRowSubLevels(IReadOnlyList<WithdrawLevelRow> table, int index)
        {
            if (table == null || table.Count == 0)
            {
                return 1;
            }

            return Math.Max(1, table[Math.Clamp(index, 0, table.Count - 1)].SubLevels);
        }

        private static int GetCumulativeActualInt(IReadOnlyList<WithdrawLevelRow> table, int rowCount)
        {
            int total = 0;
            for (int i = 0; i < rowCount && i < table.Count; i++)
            {
                total += GetRowSubLevels(table, i);
            }

            return total;
        }

        /// <summary>小等级要求 for a requirement level. Levels past the table repeat the last row.</summary>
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
