using System;

namespace JuiceZuneloCash.Core.Configuration
{
    /// <summary>
    /// An integer value drawn from a normal distribution and clamped to [Min, Max].
    /// The doc specifies every random amount this way ("范围10～30，正态分布，均值17，标准差2").
    /// </summary>
    [Serializable]
    public sealed class NormalRange
    {
        public int Min;
        public int Max;
        public double Mean;
        public double StdDev;

        /// <summary>
        /// False when the doc leaves the cell blank (level-2 upgrade reward).
        /// Unconfigured ranges fall back to the next lower rule, see <see cref="RewardCalculator"/>.
        /// </summary>
        public bool Configured = true;

        public NormalRange()
        {
        }

        public NormalRange(int min, int max, double mean, double stdDev)
        {
            Min = min;
            Max = max;
            Mean = mean;
            StdDev = stdDev;
            Configured = true;
        }
    }
}
