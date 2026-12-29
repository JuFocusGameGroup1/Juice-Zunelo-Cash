using System;
using System.Collections.Generic;
using JuiceZuneloCash.Core.Configuration;

namespace JuiceZuneloCash.Core.Items
{
    public sealed class Inventory
    {
        private readonly ItemConfig _config;
        private readonly int[] _counts;

        public Inventory(ItemConfig config)
        {
            _config = config;
            _counts = new int[ItemTypes.Count];
            Reset();
        }

        public event Action<ItemType> Changed;

        public int GetCount(ItemType type)
        {
            return _counts[(int)type];
        }

        public bool HasAny(ItemType type)
        {
            return GetCount(type) > 0;
        }

        public bool TryUse(ItemType type)
        {
            if (_counts[(int)type] <= 0)
            {
                return false;
            }

            _counts[(int)type]--;
            Changed?.Invoke(type);
            return true;
        }

        public void Add(ItemType type, int amount)
        {
            if (amount <= 0)
            {
                return;
            }

            _counts[(int)type] += amount;
            Changed?.Invoke(type);
        }

        /// <summary>初始三个道具各 2 个.</summary>
        public void Reset()
        {
            for (int i = 0; i < _counts.Length; i++)
            {
                _counts[i] = Math.Max(0, _config.InitialCount);
            }
        }

        public int[] GetCounts()
        {
            return (int[])_counts.Clone();
        }

        public void SetCounts(IList<int> counts)
        {
            for (int i = 0; i < _counts.Length; i++)
            {
                _counts[i] = counts != null && i < counts.Count ? Math.Max(0, counts[i]) : 0;
            }

            for (int i = 0; i < ItemTypes.All.Length; i++)
            {
                Changed?.Invoke(ItemTypes.All[i]);
            }
        }
    }
}
