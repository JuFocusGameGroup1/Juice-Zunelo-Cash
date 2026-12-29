using System;
using JuiceZuneloCash.Core.Configuration;
using JuiceZuneloCash.Core.Services;

namespace JuiceZuneloCash.Core.Ad
{
    /// <summary>
    /// Cooldown between interstitials. 每次播放插屏或者激励视频都会刷新间隔时间，重新开始计时.
    /// </summary>
    public sealed class AdPolicy
    {
        private readonly AdConfig _config;
        private readonly IClock _clock;

        public AdPolicy(AdConfig config, IClock clock)
        {
            _config = config;
            _clock = clock;
        }

        /// <summary>UTC ticks of the last ad shown, 0 when none was shown yet.</summary>
        public long LastAdShownUtcTicks { get; private set; }

        public double CooldownSeconds => Math.Max(0, _config.InterstitialCooldownSeconds);

        public double CooldownRemainingSeconds
        {
            get
            {
                if (LastAdShownUtcTicks == 0)
                {
                    return 0;
                }

                double elapsed = (_clock.UtcNow - new DateTime(LastAdShownUtcTicks, DateTimeKind.Utc)).TotalSeconds;
                return Math.Max(0, CooldownSeconds - elapsed);
            }
        }

        /// <summary>True when an interstitial may be shown (the cooldown has run out).</summary>
        public bool ShouldShowInterstitial()
        {
            return CooldownRemainingSeconds <= 0;
        }

        public void NotifyAdShown(AdType type)
        {
            LastAdShownUtcTicks = _clock.UtcNow.Ticks;
        }

        public void SetState(long lastAdShownUtcTicks)
        {
            LastAdShownUtcTicks = lastAdShownUtcTicks;
        }
    }
}
