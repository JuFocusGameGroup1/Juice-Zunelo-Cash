using System;
using System.Collections.Generic;
using JuiceZuneloCash.Core.Configuration;
using JuiceZuneloCash.Core.Random;

namespace JuiceZuneloCash.Core.Dispenser
{
    /// <summary>
    /// 元素发放规则 (doc §三（四）, 表5). Holds the element to launch now plus the previewed next
    /// one; the preview is pre-rolled so the anti-streak rule can look at it and the player can
    /// rely on it.
    /// </summary>
    public sealed class ElementDispenser
    {
        private readonly DispenserConfig _config;
        private readonly IRandom _random;
        private readonly List<int> _queue = new List<int>(2);
        private readonly List<int> _recent = new List<int>();

        public ElementDispenser(DispenserConfig config, IRandom random)
        {
            _config = config;
            _random = random;
        }

        /// <summary>Tier to launch now, 0 before the first refill.</summary>
        public int CurrentTier => _queue.Count > 0 ? _queue[0] : 0;

        /// <summary>下次发放元素预览.</summary>
        public int NextTier => _queue.Count > 1 ? _queue[1] : 0;

        public event Action Changed;

        /// <summary>Makes sure both the current and the previewed element exist.</summary>
        public void Refill(bool boardHasHighTier)
        {
            while (_queue.Count < 2)
            {
                _queue.Add(Roll(boardHasHighTier));
            }

            Changed?.Invoke();
        }

        /// <summary>Hands out the current element and rolls a fresh preview.</summary>
        public int Pop(bool boardHasHighTier)
        {
            if (_queue.Count == 0)
            {
                Refill(boardHasHighTier);
            }

            int current = _queue[0];
            _queue.RemoveAt(0);
            while (_queue.Count < 2)
            {
                _queue.Add(Roll(boardHasHighTier));
            }

            Changed?.Invoke();
            return current;
        }

        public void Reset()
        {
            _queue.Clear();
            _recent.Clear();
            Changed?.Invoke();
        }

        private int Roll(bool boardHasHighTier)
        {
            double[] weights = boardHasHighTier
                ? _config.HighTierOnBoard.Weights
                : _config.NoHighTierOnBoard.Weights;
            int tierCount = Math.Max(1, _config.MaxDispensableTier);

            var adjusted = new double[tierCount];
            for (int i = 0; i < tierCount; i++)
            {
                adjusted[i] = i < weights.Length ? Math.Max(0, weights[i]) : 0;
            }

            // 避免连续出现三个相同等级: once the last N-1 rolls are the same tier, the next
            // roll cannot be that tier.
            int streakLength = Math.Max(1, _config.AntiStreakLength);
            if (streakLength > 1 && _recent.Count >= streakLength - 1)
            {
                int tail = _recent[_recent.Count - 1];
                bool allSame = true;
                for (int i = _recent.Count - 2; i >= _recent.Count - (streakLength - 1); i--)
                {
                    if (_recent[i] != tail)
                    {
                        allSame = false;
                        break;
                    }
                }

                if (allSame && tail >= 1 && tail <= tierCount)
                {
                    adjusted[tail - 1] = 0;
                }
            }

            int tier = _random.PickWeightedIndex(adjusted) + 1;

            _recent.Add(tier);
            while (_recent.Count > Math.Max(1, streakLength - 1))
            {
                _recent.RemoveAt(0);
            }

            return tier;
        }

        public void SetState(IList<int> queue, IList<int> recent)
        {
            _queue.Clear();
            _recent.Clear();
            if (queue != null)
            {
                _queue.AddRange(queue);
            }

            if (recent != null)
            {
                _recent.AddRange(recent);
            }

            Changed?.Invoke();
        }

        public List<int> GetQueue()
        {
            return new List<int>(_queue);
        }

        public List<int> GetRecentTiers()
        {
            return new List<int>(_recent);
        }
    }
}
