using JuiceZuneloCash.Core.Configuration;
using NUnit.Framework;

namespace JuiceZuneloCash.Tests
{
    /// <summary>Pins every number of the default config to the requirements doc.</summary>
    [TestFixture]
    public class GameConfigTests
    {
        private GameConfig _config;

        [OneTimeSetUp]
        public void SetUp()
        {
            _config = GameConfig.CreateDefault();
        }

        [Test]
        public void MergeElementsFollowTheDoc()
        {
            Assert.AreEqual(16, _config.Merge.MaxTier);
            Assert.AreEqual(4, _config.Merge.InitiallyUnlockedTiers);
            Assert.AreEqual(9, _config.Merge.FirstRewardedTier);

            // 表2: 9～16级合成额外金额
            double[] expected = { 20, 25, 30, 40, 50, 60, 80, 100 };
            for (int tier = 9; tier <= 16; tier++)
            {
                Assert.AreEqual(expected[tier - 9], _config.Merge.GetTierReward(tier), "tier " + tier);
            }

            Assert.AreEqual(0, _config.Merge.GetTierReward(8));
            Assert.AreEqual(0, _config.Merge.GetTierReward(0));
            Assert.AreEqual(0, _config.Merge.GetTierReward(17));
        }

        [Test]
        public void LevelThresholdsFollowTable3()
        {
            int[] expected = { 0, 5, 10, 15, 20, 25, 25, 30, 30, 40 };
            Assert.AreEqual(10, _config.Level.Thresholds.Count);
            for (int i = 0; i < expected.Length; i++)
            {
                Assert.AreEqual(i + 1, _config.Level.Thresholds[i].Level);
                Assert.AreEqual(expected[i], _config.Level.Thresholds[i].MergesRequired, "level " + (i + 1));
            }
        }

        [Test]
        public void LevelRewardRulesFollowTable4()
        {
            Assert.AreEqual(3, _config.Level.RewardRules.Count);
            Assert.AreEqual(1, _config.Level.RewardRules[0].MinLevel);
            AssertRange(10, 30, 17, 2, _config.Level.RewardRules[0].Range);
            Assert.AreEqual(2, _config.Level.RewardRules[1].MinLevel);
            Assert.IsFalse(_config.Level.RewardRules[1].Range.Configured, "level 2 is blank in the doc");
            Assert.AreEqual(3, _config.Level.RewardRules[2].MinLevel);
            AssertRange(10, 30, 16, 2, _config.Level.RewardRules[2].Range);
        }

        [Test]
        public void LuckyBonusFollowsTheDoc()
        {
            Assert.AreEqual(6, _config.LuckyBonus.FirstTriggerLevel);
            Assert.AreEqual(15, _config.LuckyBonus.IntervalMerges);
            Assert.IsFalse(_config.LuckyBonus.ResetCounterOnLevelUp);
            AssertRange(10, 30, 23, 2, _config.LuckyBonus.Reward);
        }

        [Test]
        public void DispenserProbabilitiesFollowTable5()
        {
            Assert.AreEqual(4, _config.Dispenser.MaxDispensableTier);
            Assert.AreEqual(3, _config.Dispenser.AntiStreakLength);
            Assert.AreEqual(10, _config.Dispenser.HighTierThreshold);
            CollectionAssert.AreEqual(new double[] { 30, 25, 25, 20 }, _config.Dispenser.NoHighTierOnBoard.Weights);
            CollectionAssert.AreEqual(new double[] { 20, 25, 25, 30 }, _config.Dispenser.HighTierOnBoard.Weights);
        }

        [Test]
        public void ItemsReviveAndAdsFollowTheDoc()
        {
            Assert.AreEqual(2, _config.Items.InitialCount);
            Assert.AreEqual(1, _config.Items.RefillPerAd);
            Assert.AreEqual(10, _config.Revive.RemoveCount);
            Assert.AreEqual(5, _config.Revive.MaxTier);
            Assert.Greater(_config.Ads.InterstitialCooldownSeconds, 0, "placeholder interval");
        }

        [Test]
        public void FirstWithdrawalTableFollowsTable6()
        {
            int[] subLevels = { 1, 1, 1, 1, 2, 4, 8, 12 };
            int[] actual = { 1, 2, 3, 4, 6, 10, 18, 30 };
            var table = _config.Withdraw.LevelRequirement.FirstWithdrawalTable;
            Assert.AreEqual(8, table.Count);
            for (int i = 0; i < table.Count; i++)
            {
                Assert.AreEqual(i + 1, table[i].RequirementLevel);
                Assert.AreEqual(subLevels[i], table[i].SubLevels, "level " + (i + 1));
                Assert.AreEqual(actual[i], table[i].ActualLevel, "level " + (i + 1));
            }

            Assert.AreEqual(8, _config.Withdraw.LevelRequirement.FirstWithdrawalTargetLevel);
            Assert.AreEqual(50, _config.Withdraw.LevelRequirement.AdditionalLevelsPerWithdrawal);
        }

        [Test]
        public void SubsequentWithdrawalTableMatchesTheDocumentedRowsOfTable7()
        {
            var table = _config.Withdraw.LevelRequirement.SubsequentWithdrawalTable;
            Assert.AreEqual(40, table.Count);

            // (requirement level, 小等级要求, 实际等级) exactly as in the doc
            int[,] documented =
            {
                { 1, 1, 1 }, { 5, 1, 5 }, { 10, 1, 10 }, { 11, 2, 12 }, { 16, 3, 23 },
                { 21, 4, 39 }, { 26, 5, 60 }, { 31, 6, 86 }, { 36, 7, 117 }, { 40, 7, 145 },
            };
            for (int i = 0; i < documented.GetLength(0); i++)
            {
                WithdrawLevelRow row = table[documented[i, 0] - 1];
                Assert.AreEqual(documented[i, 0], row.RequirementLevel);
                Assert.AreEqual(documented[i, 1], row.SubLevels, "level " + documented[i, 0]);
                Assert.AreEqual(documented[i, 2], row.ActualLevel, "level " + documented[i, 0]);
            }
        }

        [Test]
        public void EligibilityBandsFollowTable8()
        {
            var eligibility = _config.Withdraw.Eligibility;
            Assert.AreEqual(60, eligibility.TargetMinutes);
            Assert.AreEqual(5, eligibility.RewardedAdReductionMinutes);
            Assert.AreEqual(4, eligibility.Bands.Count);
            double[] from = { 0, 0.6, 0.8, 0.9 };
            double[] ratio = { 1, 2, 4, 5 };
            for (int i = 0; i < eligibility.Bands.Count; i++)
            {
                Assert.AreEqual(from[i], eligibility.Bands[i].ProgressFrom);
                Assert.AreEqual(ratio[i], eligibility.Bands[i].RealPerDisplayed);
            }
        }

        [Test]
        public void IdentityBandsFollowTable9()
        {
            var identity = _config.Withdraw.Identity;
            Assert.AreEqual(1000, identity.TargetAmount);
            Assert.AreEqual(3, identity.Bands.Count);
            Assert.AreEqual(0, identity.Bands[0].ProgressFrom);
            AssertRange(40, 60, 45, 2, identity.Bands[0].Amount);
            Assert.AreEqual(0.7, identity.Bands[1].ProgressFrom);
            AssertRange(15, 40, 25, 2, identity.Bands[1].Amount);
            Assert.AreEqual(0.9, identity.Bands[2].ProgressFrom);
            AssertRange(10, 15, 12, 2, identity.Bands[2].Amount);
        }

        [Test]
        public void ReviewAndEconomyFollowTheDoc()
        {
            Assert.AreEqual(7, _config.Withdraw.Review.CountdownDays);
            Assert.IsTrue(_config.Withdraw.Review.AlwaysFails);
            Assert.AreEqual(0.1, _config.Economy.NoAdRewardMultiplier);
            Assert.AreEqual(2, _config.Economy.CashDecimals);
        }

        private static void AssertRange(int min, int max, double mean, double stdDev, NormalRange range)
        {
            Assert.IsTrue(range.Configured);
            Assert.AreEqual(min, range.Min);
            Assert.AreEqual(max, range.Max);
            Assert.AreEqual(mean, range.Mean);
            Assert.AreEqual(stdDev, range.StdDev);
        }
    }
}
