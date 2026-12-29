using System;
using System.Collections.Generic;

namespace JuiceZuneloCash.Core.Session
{
    /// <summary>Outcome of one successful merge, for the board and the UI to react to.</summary>
    public sealed class MergeReport
    {
        public int MergeCount { get; }

        public int PlayerLevel { get; }

        /// <summary>Tier of the element created by the merge (both inputs' tier + 1).</summary>
        public int ResultingTier { get; }

        /// <summary>Two max-tier elements merged: nothing is created, they just disappear.</summary>
        public bool Vanished { get; }

        /// <summary>额外金额 for tiers 9–16 (表2), 0 for lower tiers.</summary>
        public double CashReward { get; }

        /// <summary>Tier unlocked by this merge, 0 when none.</summary>
        public int UnlockedTier { get; }

        /// <summary>Every player level gained, in order (can be two at once because of the duplicated thresholds).</summary>
        public IReadOnlyList<int> LevelsGained { get; }

        public bool LuckyBonusTriggered { get; }

        public MergeReport(
            int mergeCount,
            int playerLevel,
            int resultingTier,
            bool vanished,
            double cashReward,
            int unlockedTier,
            IReadOnlyList<int> levelsGained,
            bool luckyBonusTriggered)
        {
            MergeCount = mergeCount;
            PlayerLevel = playerLevel;
            ResultingTier = resultingTier;
            Vanished = vanished;
            CashReward = cashReward;
            UnlockedTier = unlockedTier;
            LevelsGained = levelsGained;
            LuckyBonusTriggered = luckyBonusTriggered;
        }
    }
}
