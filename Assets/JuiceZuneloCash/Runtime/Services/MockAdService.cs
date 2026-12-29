using System;
using JuiceZuneloCash.Core.Services;
using UnityEngine;

namespace JuiceZuneloCash.Runtime.Services
{
    /// <summary>
    /// Stand-in for the ad SDK: every ad succeeds instantly. <see cref="RewardedFailChance"/>
    /// lets the debug panel exercise the "ad skipped" path. Callbacks are invoked synchronously.
    /// </summary>
    public sealed class MockAdService : IAdService
    {
        private readonly System.Random _random = new System.Random();

        public float RewardedFailChance { get; set; }

        public int RewardedShown { get; private set; }

        public int InterstitialShown { get; private set; }

        public bool IsRewardedReady => true;

        public bool IsInterstitialReady => true;

        public void ShowRewarded(Action<bool> onCompleted)
        {
            RewardedShown++;
            bool completed = _random.NextDouble() >= RewardedFailChance;
            Debug.Log("[MockAd] rewarded video finished, completed=" + completed);
            onCompleted?.Invoke(completed);
        }

        public void ShowInterstitial(Action onClosed)
        {
            InterstitialShown++;
            Debug.Log("[MockAd] interstitial closed");
            onClosed?.Invoke();
        }
    }
}
