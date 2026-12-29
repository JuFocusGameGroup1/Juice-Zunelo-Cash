using System;
using System.Collections.Generic;
using JuiceZuneloCash.Core.Configuration;

namespace JuiceZuneloCash.Core.Random
{
    public sealed class SystemRandom : IRandom
    {
        private readonly System.Random _random;

        public SystemRandom(int? seed = null)
        {
            _random = seed.HasValue ? new System.Random(seed.Value) : new System.Random();
        }

        public int NextInt(int minInclusive, int maxInclusive)
        {
            return _random.Next(minInclusive, maxInclusive + 1);
        }

        public double NextDouble()
        {
            return _random.NextDouble();
        }

        public int NextNormalInt(NormalRange range)
        {
            double value = SampleNormal(range.Mean, range.StdDev);
            return (int)Math.Round(Math.Clamp(value, range.Min, range.Max));
        }

        /// <summary>Box–Muller transform.</summary>
        public double SampleNormal(double mean, double stdDev)
        {
            if (stdDev <= 0)
            {
                return mean;
            }

            // NextDouble never returns 1, so 1 - u1 is never 0 and the log stays finite.
            double u1 = 1.0 - _random.NextDouble();
            double u2 = _random.NextDouble();
            return mean + stdDev * Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2);
        }

        public int PickWeightedIndex(IReadOnlyList<double> weights)
        {
            if (weights == null || weights.Count == 0)
            {
                return -1;
            }

            double total = 0;
            for (int i = 0; i < weights.Count; i++)
            {
                total += Math.Max(0, weights[i]);
            }

            if (total <= 0)
            {
                return _random.Next(0, weights.Count);
            }

            double roll = _random.NextDouble() * total;
            for (int i = 0; i < weights.Count; i++)
            {
                roll -= Math.Max(0, weights[i]);
                if (roll < 0)
                {
                    return i;
                }
            }

            return weights.Count - 1;
        }
    }
}
