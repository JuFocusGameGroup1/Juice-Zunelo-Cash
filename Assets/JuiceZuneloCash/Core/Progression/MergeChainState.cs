using System;
using System.Collections.Generic;
using JuiceZuneloCash.Core.Configuration;

namespace JuiceZuneloCash.Core.Progression
{
    /// <summary>
    /// 合成链解锁: tiers 1–4 are open from the start, every other tier opens the first time it
    /// is created (doc §三（一）).
    /// </summary>
    public sealed class MergeChainState
    {
        private readonly bool[] _unlocked;

        public MergeChainState(MergeConfig config)
        {
            MaxTier = config.MaxTier;
            _unlocked = new bool[config.MaxTier + 1];
            for (int tier = 1; tier <= Math.Min(config.InitiallyUnlockedTiers, config.MaxTier); tier++)
            {
                _unlocked[tier] = true;
            }
        }

        public int MaxTier { get; }

        public event Action<int> TierUnlocked;

        public bool IsUnlocked(int tier)
        {
            return tier >= 1 && tier < _unlocked.Length && _unlocked[tier];
        }

        /// <summary>Unlocks the tier; true when it was locked before.</summary>
        public bool Unlock(int tier)
        {
            if (tier < 1 || tier >= _unlocked.Length || _unlocked[tier])
            {
                return false;
            }

            _unlocked[tier] = true;
            TierUnlocked?.Invoke(tier);
            return true;
        }

        public bool[] GetState()
        {
            return (bool[])_unlocked.Clone();
        }

        public void SetState(bool[] state)
        {
            if (state == null)
            {
                return;
            }

            for (int tier = 1; tier < _unlocked.Length; tier++)
            {
                _unlocked[tier] = tier < state.Length && state[tier];
            }
        }
    }
}
