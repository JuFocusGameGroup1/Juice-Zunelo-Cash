using System;

namespace JuiceZuneloCash.Core.Session
{
    public enum PendingRewardKind
    {
        /// <summary>升级结算界面 (CONGRATULATIONS!).</summary>
        LevelUp = 0,

        /// <summary>幸运加成界面 (Lucky Bonus).</summary>
        LuckyBonus = 1,
    }

    /// <summary>
    /// A popup reward waiting for the player to pick Claim All (看激励) or Only Claim (不看).
    /// Amounts are rolled when the popup is first shown, so the buttons can display them.
    /// </summary>
    [Serializable]
    public sealed class PendingReward
    {
        public PendingRewardKind Kind;

        /// <summary>Player level reached; only meaningful for <see cref="PendingRewardKind.LevelUp"/>.</summary>
        public int Level;

        /// <summary>Claim All value (看激励).</summary>
        public double AdAmount;

        /// <summary>Only Claim value (不看激励): 1/10 of AdAmount.</summary>
        public double NoAdAmount;

        public bool Materialized;

        public static PendingReward ForLevelUp(int level)
        {
            return new PendingReward { Kind = PendingRewardKind.LevelUp, Level = level };
        }

        public static PendingReward ForLuckyBonus()
        {
            return new PendingReward { Kind = PendingRewardKind.LuckyBonus };
        }
    }

    public sealed class ClaimResult
    {
        public PendingReward Reward { get; }

        /// <summary>True when the rewarded video was watched (Claim All).</summary>
        public bool AdWatched { get; }

        /// <summary>Cash credited to the wallet.</summary>
        public double Amount { get; }

        /// <summary>Part of <see cref="Amount"/> that counted towards identity verification.</summary>
        public double IdentityProgressCounted { get; }

        public ClaimResult(PendingReward reward, bool adWatched, double amount, double identityProgressCounted)
        {
            Reward = reward;
            AdWatched = adWatched;
            Amount = amount;
            IdentityProgressCounted = identityProgressCounted;
        }
    }
}
