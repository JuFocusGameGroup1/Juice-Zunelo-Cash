using System;

namespace JuiceZuneloCash.Core.Configuration
{
    /// <summary>道具 (doc §三（五）).</summary>
    [Serializable]
    public sealed class ItemConfig
    {
        /// <summary>初始三个道具各 2 个. Granted on a new save only; restart does not refill.</summary>
        public int InitialCount;

        /// <summary>用完后可看激励视频获取，每次获取一个.</summary>
        public int RefillPerAd;
    }
}
