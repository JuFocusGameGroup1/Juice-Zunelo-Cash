using System;
using System.Collections.Generic;
using JuiceZuneloCash.Core.Configuration;

namespace JuiceZuneloCash.Core.Progression
{
    /// <summary>
    /// 玩家等级按照累计合成次数提升，表3每行是从上一级升到本级所需的合成次数 (doc 表3).
    /// The last row ("10及以上") sets the step for every level past the documented table.
    /// </summary>
    public sealed class LevelProgress
    {
        private readonly int[] _cumulativeForLevel;
        private readonly int _maxConfiguredLevel;
        private readonly int _stepBeyondLast;

        public LevelProgress(LevelConfig config, int mergeCount = 0)
        {
            var rows = new List<LevelThresholdRow>(config.Thresholds);
            rows.Sort((a, b) => a.Level.CompareTo(b.Level));

            int maxLevel = 1;
            LevelThresholdRow lastRow = null;
            for (int i = 0; i < rows.Count; i++)
            {
                if (rows[i].Level > maxLevel)
                {
                    maxLevel = rows[i].Level;
                }

                if (rows[i].Level >= 1 && (lastRow == null || rows[i].Level >= lastRow.Level))
                {
                    lastRow = rows[i];
                }
            }

            _maxConfiguredLevel = maxLevel;
            _stepBeyondLast = lastRow != null ? Math.Max(0, lastRow.MergesFromPreviousLevel) : 0;
            _cumulativeForLevel = new int[maxLevel + 1];
            for (int level = 2; level <= maxLevel; level++)
            {
                int step = 0;
                for (int i = 0; i < rows.Count; i++)
                {
                    if (rows[i].Level == level)
                    {
                        step = Math.Max(0, rows[i].MergesFromPreviousLevel);
                        break;
                    }
                }

                _cumulativeForLevel[level] = _cumulativeForLevel[level - 1] + step;
            }

            MergeCount = mergeCount;
            Level = GetLevelForMerges(mergeCount);
        }

        public int MergeCount { get; private set; }

        public int Level { get; private set; } = 1;

        public event Action<int> LevelChanged;

        /// <summary>Merges still needed before the next level-up.</summary>
        public int MergesToNextLevel => Math.Max(0, GetMergesForLevel(Level + 1) - MergeCount);

        /// <summary>0..1 progress inside the current level.</summary>
        public double ProgressToNextLevel
        {
            get
            {
                int current = GetMergesForLevel(Level);
                int next = GetMergesForLevel(Level + 1);
                if (next <= current)
                {
                    return 1;
                }

                return Math.Clamp((double)(MergeCount - current) / (next - current), 0, 1);
            }
        }

        /// <summary>Cumulative merges required to reach <paramref name="level"/>.</summary>
        public int GetMergesForLevel(int level)
        {
            if (level <= 1)
            {
                return 0;
            }

            if (level <= _maxConfiguredLevel)
            {
                return _cumulativeForLevel[level];
            }

            return _cumulativeForLevel[_maxConfiguredLevel] + (level - _maxConfiguredLevel) * _stepBeyondLast;
        }

        public int GetLevelForMerges(int merges)
        {
            int level = 1;
            for (int candidate = 2; candidate <= _maxConfiguredLevel; candidate++)
            {
                if (merges >= _cumulativeForLevel[candidate])
                {
                    level = candidate;
                }
            }

            int lastCumulative = _cumulativeForLevel[_maxConfiguredLevel];
            if (_stepBeyondLast > 0 && merges >= lastCumulative)
            {
                int extra = (merges - lastCumulative) / _stepBeyondLast;
                level = Math.Max(level, _maxConfiguredLevel + extra);
            }

            return level;
        }

        /// <summary>Records merges and returns every level gained, in order.</summary>
        public IReadOnlyList<int> AddMerges(int count)
        {
            var gained = new List<int>();
            if (count <= 0)
            {
                return gained;
            }

            int before = Level;
            MergeCount += count;
            int after = GetLevelForMerges(MergeCount);
            for (int level = before + 1; level <= after; level++)
            {
                gained.Add(level);
            }

            if (after != before)
            {
                Level = after;
                LevelChanged?.Invoke(after);
            }

            return gained;
        }

        public void SetState(int mergeCount)
        {
            MergeCount = mergeCount;
            Level = GetLevelForMerges(mergeCount);
        }
    }
}
