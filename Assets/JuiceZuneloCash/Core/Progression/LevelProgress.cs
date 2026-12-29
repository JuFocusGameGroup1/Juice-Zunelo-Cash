using System;
using System.Collections.Generic;
using JuiceZuneloCash.Core.Configuration;

namespace JuiceZuneloCash.Core.Progression
{
    /// <summary>
    /// 玩家等级按照累计合成次数提升 (doc 表3). Levels are open-ended past the last documented row.
    /// </summary>
    public sealed class LevelProgress
    {
        private readonly LevelConfig _config;
        private readonly List<LevelThresholdRow> _thresholds;

        public int MergeCount { get; private set; }

        public int Level { get; private set; } = 1;

        public event Action<int> LevelChanged;

        public LevelProgress(LevelConfig config, int mergeCount = 0)
        {
            _config = config;
            _thresholds = new List<LevelThresholdRow>(config.Thresholds);
            _thresholds.Sort((a, b) => a.MergesRequired.CompareTo(b.MergesRequired));
            MergeCount = mergeCount;
            Level = GetLevelForMerges(mergeCount);
        }

        /// <summary>Merges still needed before the next level-up.</summary>
        public int MergesToNextLevel => Math.Max(0, GetMergesForLevel(Level + 1) - MergeCount);

        /// <summary>
        /// 0..1 progress inside the current level. Levels whose threshold equals the next level's
        /// threshold (6/7 and 8/9 in the doc) have no width and report 1.
        /// </summary>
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

        public int GetMergesForLevel(int level)
        {
            if (level <= 1 || _thresholds.Count == 0)
            {
                return 0;
            }

            LevelThresholdRow last = _thresholds[_thresholds.Count - 1];
            if (level > last.Level)
            {
                return last.MergesRequired + (level - last.Level) * Math.Max(0, _config.MergesPerLevelBeyondLast);
            }

            int required = 0;
            for (int i = 0; i < _thresholds.Count; i++)
            {
                if (_thresholds[i].Level <= level)
                {
                    required = Math.Max(required, _thresholds[i].MergesRequired);
                }
            }

            return required;
        }

        public int GetLevelForMerges(int merges)
        {
            int level = 1;
            LevelThresholdRow last = null;
            for (int i = 0; i < _thresholds.Count; i++)
            {
                LevelThresholdRow row = _thresholds[i];
                if (merges >= row.MergesRequired && row.Level > level)
                {
                    level = row.Level;
                }

                last = row;
            }

            if (last != null && _config.MergesPerLevelBeyondLast > 0 && merges > last.MergesRequired)
            {
                int extra = (merges - last.MergesRequired) / _config.MergesPerLevelBeyondLast;
                level = Math.Max(level, last.Level + extra);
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
