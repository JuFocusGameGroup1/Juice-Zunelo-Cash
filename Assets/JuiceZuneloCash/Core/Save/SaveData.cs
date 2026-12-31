using System;
using System.Collections.Generic;
using JuiceZuneloCash.Core.Analytics;
using JuiceZuneloCash.Core.Session;
using JuiceZuneloCash.Core.Withdraw;

namespace JuiceZuneloCash.Core.Save
{
    /// <summary>
    /// Everything persisted between runs. Public fields only, no DateTime / Dictionary /
    /// nullable types, so JsonUtility (or any other serialiser) can round-trip it.
    /// </summary>
    [Serializable]
    public sealed class SaveData
    {
        public const int CurrentVersion = 1;

        public int Version = CurrentVersion;
        public long SavedUtcTicks;

        // Wallet
        public double Balance;
        public double Extracting;
        public double LifetimeEarned;

        // Progression
        public int MergeCount;
        public int LuckyMergesSinceTrigger;
        public bool LuckyHasTriggered;
        public bool[] UnlockedTiers = new bool[0];
        public List<PendingReward> PendingRewards = new List<PendingReward>();

        // Items
        public int[] ItemCounts = new int[0];

        // Dispenser (current + previewed element, recent rolls for the anti-streak rule)
        public List<int> DispenserQueue = new List<int>();
        public List<int> DispenserRecent = new List<int>();

        // Withdrawal
        public int WithdrawStage;
        public int WithdrawNativeModelVersion;
        public int CompletedWithdrawCycles;
        public bool IsFirstWithdrawal = true;
        public int CompletedWithdrawals;
        public int TargetLevel;
        public int LevelStageStartActualLevel;
        public int LevelStageStartBigLevel;
        public double RealSecondsAccumulated;
        public double RemainingIdentityAmount;
        public WithdrawMethod WithdrawMethod = new WithdrawMethod();
        public List<ReviewEntry> ReviewHistory = new List<ReviewEntry>();
        public WithdrawAnalyticsState WithdrawAnalytics = new WithdrawAnalyticsState();

        // Ads
        public long LastAdShownUtcTicks;

        // Misc
        public bool TutorialShown;
        public SessionSettings Settings = new SessionSettings();
    }
}
