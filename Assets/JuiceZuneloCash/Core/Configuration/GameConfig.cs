using System;
using System.Collections.Generic;

namespace JuiceZuneloCash.Core.Configuration
{
    /// <summary>
    /// Root of every tunable number. All values come from
    /// Docs/Juice-Zunelo-Cash-需求文档总结.docx unless a comment says otherwise.
    /// Plain serializable fields so the same tree can later be loaded from JSON.
    /// </summary>
    [Serializable]
    public sealed class GameConfig
    {
        public MergeConfig Merge = new MergeConfig();
        public LevelConfig Level = new LevelConfig();
        public LuckyBonusConfig LuckyBonus = new LuckyBonusConfig();
        public DispenserConfig Dispenser = new DispenserConfig();
        public ItemConfig Items = new ItemConfig();
        public ReviveConfig Revive = new ReviveConfig();
        public WithdrawConfig Withdraw = new WithdrawConfig();
        public AdConfig Ads = new AdConfig();
        public EconomyConfig Economy = new EconomyConfig();

        public static GameConfig CreateDefault()
        {
            var config = new GameConfig();

            // §三（一）合成元素
            config.Merge.MaxTier = 16;
            config.Merge.InitiallyUnlockedTiers = 4;
            config.Merge.FirstRewardedTier = 9;
            config.Merge.TierRewards = new double[]
            {
                0,
                0, 0, 0, 0, 0, 0, 0, 0,
                20, 25, 30, 40, 50, 60, 80, 100,
            };

            // §三（二）表3 升级合成次数要求
            config.Level.Thresholds = new List<LevelThresholdRow>
            {
                new LevelThresholdRow(1, 0),
                new LevelThresholdRow(2, 5),
                new LevelThresholdRow(3, 10),
                new LevelThresholdRow(4, 15),
                new LevelThresholdRow(5, 20),
                new LevelThresholdRow(6, 25),
                new LevelThresholdRow(7, 25),
                new LevelThresholdRow(8, 30),
                new LevelThresholdRow(9, 30),
                new LevelThresholdRow(10, 40),
            };
            // "10及以上" — see LevelConfig.MergesPerLevelBeyondLast.
            config.Level.MergesPerLevelBeyondLast = 40;

            // §三（二）表4 升级奖励规则
            config.Level.RewardRules = new List<LevelRewardRule>
            {
                new LevelRewardRule(1, new NormalRange(10, 30, 17, 2)),
                // TODO(requirements): the doc leaves the level-2 reward blank. It currently falls back to
                // the level-1 rule; replace with the real numbers once the doc is updated.
                new LevelRewardRule(2, new NormalRange(0, 0, 0, 0) { Configured = false }),
                new LevelRewardRule(3, new NormalRange(10, 30, 16, 2)),
            };

            // §三（三）幸运加成
            config.LuckyBonus.FirstTriggerLevel = 6;
            config.LuckyBonus.IntervalMerges = 15;
            config.LuckyBonus.ResetCounterOnLevelUp = false;
            config.LuckyBonus.Reward = new NormalRange(10, 30, 23, 2);

            // §三（四）表5 发放概率
            config.Dispenser.MaxDispensableTier = 4;
            config.Dispenser.AntiStreakLength = 3;
            config.Dispenser.HighTierThreshold = 10;
            config.Dispenser.NoHighTierOnBoard.Weights = new double[] { 30, 25, 25, 20 };
            config.Dispenser.HighTierOnBoard.Weights = new double[] { 20, 25, 25, 30 };

            // §三（五）道具
            config.Items.InitialCount = 2;
            config.Items.RefillPerAd = 1;

            // §三（六）失败、复活
            config.Revive.RemoveCount = 10;
            config.Revive.MaxTier = 5;

            // §四 提现
            config.Withdraw.LevelRequirement.RequireWithdrawMethod = true;
            config.Withdraw.LevelRequirement.FirstWithdrawalTable = BuildFirstWithdrawalTable();
            config.Withdraw.LevelRequirement.SubsequentWithdrawalTable = BuildSubsequentWithdrawalTable();
            config.Withdraw.LevelRequirement.FirstWithdrawalTargetLevel = 8;
            config.Withdraw.LevelRequirement.AdditionalLevelsPerWithdrawal = 50;

            config.Withdraw.Eligibility.TargetMinutes = 60;
            config.Withdraw.Eligibility.Bands = new List<TimeBand>
            {
                new TimeBand(0.0, 1),
                new TimeBand(0.6, 2),
                new TimeBand(0.8, 4),
                new TimeBand(0.9, 5),
            };
            config.Withdraw.Eligibility.RewardedAdReductionMinutes = 5;

            config.Withdraw.Identity.TargetAmount = 1000;
            config.Withdraw.Identity.Bands = new List<IdentityBand>
            {
                new IdentityBand(0.0, new NormalRange(40, 60, 45, 2)),
                new IdentityBand(0.7, new NormalRange(15, 40, 25, 2)),
                new IdentityBand(0.9, new NormalRange(10, 15, 12, 2)),
            };

            config.Withdraw.Review.CountdownDays = 7;
            config.Withdraw.Review.AlwaysFails = true;

            // §三（七）广告
            config.Ads.InterstitialCooldownSeconds = 60;

            config.Economy.NoAdRewardMultiplier = 0.1;
            config.Economy.CashDecimals = 2;

            return config;
        }

        /// <summary>表1 首次提现等级要求 (doc 表6).</summary>
        private static List<WithdrawLevelRow> BuildFirstWithdrawalTable()
        {
            return new List<WithdrawLevelRow>
            {
                new WithdrawLevelRow(1, 1, 1),
                new WithdrawLevelRow(2, 1, 2),
                new WithdrawLevelRow(3, 1, 3),
                new WithdrawLevelRow(4, 1, 4),
                new WithdrawLevelRow(5, 2, 6),
                new WithdrawLevelRow(6, 4, 10),
                new WithdrawLevelRow(7, 8, 18),
                new WithdrawLevelRow(8, 12, 30),
            };
        }

        /// <summary>
        /// 表2 非首次提现等级映射 (doc 表7). The summary only lists every fifth row; the missing rows
        /// follow from the one invariant the full table obeys — 实际等级 is the running sum of 小等级 —
        /// which gives one sub-level for levels 1–10 and then one more every five levels (11: 2, 16: 3,
        /// 21: 4, 26: 5, 31: 6, 36: 7). LevelDisplayMapperTests pins the documented rows.
        /// </summary>
        private static List<WithdrawLevelRow> BuildSubsequentWithdrawalTable()
        {
            var rows = new List<WithdrawLevelRow>();
            int actual = 0;
            for (int level = 1; level <= 40; level++)
            {
                int subLevels = level <= 10 ? 1 : 2 + (level - 11) / 5;
                actual += subLevels;
                rows.Add(new WithdrawLevelRow(level, subLevels, actual));
            }

            return rows;
        }
    }
}
