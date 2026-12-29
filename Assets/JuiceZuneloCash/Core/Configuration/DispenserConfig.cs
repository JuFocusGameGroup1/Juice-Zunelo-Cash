using System;

namespace JuiceZuneloCash.Core.Configuration
{
    [Serializable]
    public sealed class DispenserScenario
    {
        /// <summary>Percentage for each dispensable tier, index 0 = tier 1. Normalised at roll time.</summary>
        public double[] Weights = new double[0];
    }

    /// <summary>元素发放规则 (doc §三（四）, 表5).</summary>
    [Serializable]
    public sealed class DispenserConfig
    {
        /// <summary>只发前 4 级合成物.</summary>
        public int MaxDispensableTier;

        /// <summary>避免连续出现三个相同等级: the third roll excludes that tier.</summary>
        public int AntiStreakLength;

        /// <summary>Scenario switch: the board holds a tier &gt;= 10.</summary>
        public int HighTierThreshold;

        public DispenserScenario NoHighTierOnBoard = new DispenserScenario();

        public DispenserScenario HighTierOnBoard = new DispenserScenario();
    }
}
