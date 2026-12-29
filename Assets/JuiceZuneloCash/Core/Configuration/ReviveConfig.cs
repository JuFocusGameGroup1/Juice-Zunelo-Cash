using System;

namespace JuiceZuneloCash.Core.Configuration
{
    /// <summary>复活 (doc §三（六）).</summary>
    [Serializable]
    public sealed class ReviveConfig
    {
        /// <summary>直接消失 10 个 5 级及以下的合成元素.</summary>
        public int RemoveCount;

        public int MaxTier;
    }
}
