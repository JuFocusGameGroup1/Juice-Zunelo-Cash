using System;
using JuiceZuneloCash.Core.Ad;

namespace JuiceZuneloCash.Core.Services
{
    /// <summary>
    /// Ad network boundary. The core only decides *when* an ad should be offered; the runtime
    /// implementation talks to the real SDK (mock for now).
    /// </summary>
    public interface IAdService
    {
        bool IsRewardedReady { get; }

        bool IsInterstitialReady { get; }

        /// <summary>Shows a rewarded video; the callback receives true when it was watched to the end.</summary>
        void ShowRewarded(Action<bool> onCompleted);

        /// <summary>Shows an interstitial; the callback fires once it has been closed.</summary>
        void ShowInterstitial(Action onClosed);
    }
}
