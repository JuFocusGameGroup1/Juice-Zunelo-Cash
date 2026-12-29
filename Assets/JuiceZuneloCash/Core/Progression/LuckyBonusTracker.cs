using JuiceZuneloCash.Core.Configuration;

namespace JuiceZuneloCash.Core.Progression
{
    /// <summary>
    /// 幸运加成 (doc §三（三）): first triggers at level 6, then every 15 merges.
    /// The counter spans levels by default (可跨等级计数).
    /// </summary>
    public sealed class LuckyBonusTracker
    {
        private readonly LuckyBonusConfig _config;

        public LuckyBonusTracker(LuckyBonusConfig config)
        {
            _config = config;
        }

        public int MergesSinceLastTrigger { get; private set; }

        /// <summary>False until the first lucky bonus fired (the level-6 one).</summary>
        public bool HasTriggered { get; private set; }

        /// <summary>Merges left before the next bonus, or -1 before the first trigger.</summary>
        public int MergesToNextTrigger
        {
            get
            {
                if (!HasTriggered)
                {
                    return -1;
                }

                return System.Math.Max(0, _config.IntervalMerges - MergesSinceLastTrigger);
            }
        }

        /// <summary>Records one merge made at <paramref name="playerLevel"/>; true when a bonus fires.</summary>
        public bool RegisterMerge(int playerLevel)
        {
            MergesSinceLastTrigger++;

            bool trigger;
            if (!HasTriggered)
            {
                trigger = playerLevel >= _config.FirstTriggerLevel;
            }
            else
            {
                trigger = MergesSinceLastTrigger >= _config.IntervalMerges;
            }

            if (trigger)
            {
                MergesSinceLastTrigger = 0;
                HasTriggered = true;
            }

            return trigger;
        }

        public void RegisterLevelUp()
        {
            if (_config.ResetCounterOnLevelUp)
            {
                MergesSinceLastTrigger = 0;
            }
        }

        public void SetState(int mergesSinceTrigger, bool hasTriggered)
        {
            MergesSinceLastTrigger = mergesSinceTrigger;
            HasTriggered = hasTriggered;
        }
    }
}
