using System.Collections.Generic;
using JuiceZuneloCash.Core.Configuration;

namespace JuiceZuneloCash.Core.Random
{
    /// <summary>All randomness goes through this so tests and replays can pin the seed.</summary>
    public interface IRandom
    {
        /// <summary>Uniform integer in [minInclusive, maxInclusive].</summary>
        int NextInt(int minInclusive, int maxInclusive);

        /// <summary>Uniform double in [0, 1).</summary>
        double NextDouble();

        /// <summary>Normal sample around the range mean, rounded and clamped to [Min, Max].</summary>
        int NextNormalInt(NormalRange range);

        /// <summary>
        /// Index into <paramref name="weights"/>, picked with probability proportional to the weight.
        /// Zero weights are never picked; an all-zero list falls back to a uniform pick.
        /// </summary>
        int PickWeightedIndex(IReadOnlyList<double> weights);
    }
}
