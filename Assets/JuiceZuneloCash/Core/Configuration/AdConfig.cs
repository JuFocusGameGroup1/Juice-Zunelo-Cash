using System;

namespace JuiceZuneloCash.Core.Configuration
{
    [Serializable]
    public sealed class AdConfig
    {
        /// <summary>
        /// Every interstitial or rewarded video "都会刷新间隔时间，重新开始计时".
        /// The doc never states the interval length, so this is a placeholder.
        /// </summary>
        public double InterstitialCooldownSeconds;
    }
}
