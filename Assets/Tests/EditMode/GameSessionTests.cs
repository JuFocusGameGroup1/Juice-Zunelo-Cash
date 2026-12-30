using System;
using System.Collections.Generic;
using JuiceZuneloCash.Core.Ad;
using JuiceZuneloCash.Core.Items;
using JuiceZuneloCash.Core.Session;
using JuiceZuneloCash.Core.Withdraw;
using NUnit.Framework;

namespace JuiceZuneloCash.Tests
{
    /// <summary>Whole-flow checks through the GameSession facade.</summary>
    [TestFixture]
    public class GameSessionTests
    {
        // ---- Fresh session ---------------------------------------------------

        [Test]
        public void FreshSessionStartsAtTheDocumentedState()
        {
            var session = TestSessions.Create(out _, out _, out var repository, out var analytics);

            Assert.IsTrue(session.IsFresh);
            Assert.AreEqual(0, session.Wallet.Balance);
            Assert.AreEqual(0, session.Levels.MergeCount);
            Assert.AreEqual(1, session.Levels.Level);
            Assert.AreEqual(0, session.PendingRewardCount);
            Assert.IsFalse(session.TutorialShown);
            Assert.AreEqual(WithdrawStage.LevelRequirement, session.Withdraw.Stage);
            Assert.IsFalse(session.Chain.IsUnlocked(5));
            foreach (ItemType type in ItemTypes.All)
            {
                Assert.AreEqual(2, session.Inventory.GetCount(type));
            }

            Assert.IsTrue(session.Dispenser.CurrentTier >= 1 && session.Dispenser.CurrentTier <= 4);
            Assert.IsTrue(session.Dispenser.NextTier >= 1 && session.Dispenser.NextTier <= 4);
            Assert.IsNull(repository.Data, "nothing saved before the first change");
            Assert.AreEqual(1, analytics.Count("game_start"));
        }

        // ---- Merges ------------------------------------------------------------

        [Test]
        public void MergesUnlockTiersAndPayHighTierRewards()
        {
            var session = TestSessions.Create();

            MergeReport report = session.OnMerge(5);
            Assert.AreEqual(5, report.ResultingTier);
            Assert.AreEqual(5, report.UnlockedTier);
            Assert.AreEqual(0, report.CashReward, 1e-9);
            Assert.AreEqual(0, report.LevelsGained.Count);
            Assert.AreEqual(1, report.MergeCount);
            Assert.IsTrue(session.Chain.IsUnlocked(5));

            report = session.OnMerge(9);
            Assert.AreEqual(20, report.CashReward, 1e-9, "9 级 = 20");
            Assert.AreEqual(20, session.Wallet.Balance, 1e-9);

            report = session.OnMerge(16);
            Assert.AreEqual(100, report.CashReward, 1e-9, "16 级 = 100");
            Assert.AreEqual(120, session.Wallet.Balance, 1e-9);
            Assert.AreEqual(16, report.UnlockedTier);

            report = session.OnMerge(17);
            Assert.IsTrue(report.Vanished, "两个 16 级合成直接消失");
            Assert.AreEqual(100, report.CashReward, 1e-9, "the vanishing merge still pays the 16 级 amount");
            Assert.AreEqual(0, report.UnlockedTier);
            Assert.AreEqual(220, session.Wallet.Balance, 1e-9);
        }

        [Test]
        public void LevelUpCreatesAPendingRewardWithAdAndNoAdAmounts()
        {
            var session = TestSessions.Create(out var random, out _, out _, out var analytics);
            random.EnqueueNormal(17);

            TestSessions.MergeUpTo(session, 4);
            Assert.AreEqual(0, session.PendingRewardCount);

            MergeReport report = session.OnMerge(5);
            CollectionAssert.AreEqual(new[] { 2 }, report.LevelsGained);
            Assert.AreEqual(1, session.PendingRewardCount);
            Assert.AreEqual(1, analytics.Count("level_up"));

            PendingReward pending = session.PeekPendingReward();
            Assert.IsNotNull(pending);
            Assert.AreEqual(PendingRewardKind.LevelUp, pending.Kind);
            Assert.AreEqual(2, pending.Level);
            Assert.AreEqual(17, pending.AdAmount, 1e-9);
            Assert.AreEqual(1.7, pending.NoAdAmount, 1e-9, "不看激励 = 十分之一");
            Assert.AreEqual(1, random.Requests.Count, "amounts are rolled once");
            session.PeekPendingReward();
            Assert.AreEqual(1, random.Requests.Count, "peeking again does not re-roll");
        }

        [Test]
        public void ClaimingWithoutAdRaisesTheInterstitialTrigger()
        {
            var session = TestSessions.Create(out var random, out _, out _, out _);
            var triggers = new List<InterstitialTrigger>();
            var claims = new List<ClaimResult>();
            session.InterstitialTriggered += triggers.Add;
            session.RewardClaimed += claims.Add;
            random.EnqueueNormal(17, 16);

            TestSessions.MergeUpTo(session, 15); // levels 2 (at 5) and 3 (at 15) reached
            Assert.AreEqual(2, session.PendingRewardCount);

            ClaimResult noAd = session.ClaimPendingReward(false);
            Assert.IsFalse(noAd.AdWatched);
            Assert.AreEqual(1.7, noAd.Amount, 1e-9);
            Assert.AreEqual(1.7, session.Wallet.Balance, 1e-9);
            CollectionAssert.AreEqual(new[] { InterstitialTrigger.RewardClaimedWithoutAd }, triggers);

            ClaimResult withAd = session.ClaimPendingReward(true);
            Assert.IsTrue(withAd.AdWatched);
            Assert.AreEqual(16, withAd.Amount, 1e-9);
            Assert.AreEqual(17.7, session.Wallet.Balance, 1e-9);
            Assert.AreEqual(1, triggers.Count, "watching the ad shows no interstitial");
            Assert.AreEqual(2, claims.Count);
            Assert.AreEqual(0, session.PendingRewardCount);

            Assert.IsNull(session.ClaimPendingReward(true), "nothing left to claim");
            Assert.IsNull(session.PeekPendingReward());
        }

        [Test]
        public void LuckyBonusFiresFirstAtLevelSixAndQueuesBeforeTheLevelUp()
        {
            var session = TestSessions.Create(out var random, out _, out _, out var analytics);
            TestSessions.MergeUpTo(session, 74); // levels 2–5 reached along the way (level 6 at 75 merges)
            TestSessions.DrainPending(session);
            Assert.IsFalse(session.Lucky.HasTriggered);
            Assert.AreEqual(0, session.PendingRewardCount);
            random.Requests.Clear();
            random.EnqueueNormal(23, 16);

            MergeReport report = session.OnMerge(5); // merge 75 reaches level 6
            Assert.IsTrue(report.LuckyBonusTriggered, "首次触发在玩家 6 级");
            Assert.IsTrue(session.Lucky.HasTriggered);
            CollectionAssert.AreEqual(new[] { 6 }, report.LevelsGained);
            Assert.AreEqual(2, session.PendingRewardCount);

            PendingReward first = session.PeekPendingReward();
            Assert.AreEqual(PendingRewardKind.LuckyBonus, first.Kind, "先弹幸运加成弹窗，再弹升级结算界面");
            Assert.AreEqual(23, first.AdAmount, 1e-9);
            Assert.AreEqual(10, random.Requests[0].Min, "lucky range 10～30");
            Assert.AreEqual(23, random.Requests[0].Mean, 1e-9);
            ClaimResult lucky = session.ClaimPendingReward(true);
            Assert.AreEqual(PendingRewardKind.LuckyBonus, lucky.Reward.Kind);
            Assert.AreEqual(1, analytics.Count("lucky_bonus"));

            PendingReward second = session.PeekPendingReward();
            Assert.AreEqual(PendingRewardKind.LevelUp, second.Kind);
            Assert.AreEqual(6, second.Level);
            session.ClaimPendingReward(true);
            Assert.IsNull(session.PeekPendingReward());
        }

        [Test]
        public void LuckyBonusRepeatsEveryFifteenMergesAcrossLevels()
        {
            var session = TestSessions.Create(out _, out _, out _, out _);

            TestSessions.MergeUpTo(session, 75); // first lucky bonus on reaching level 6
            TestSessions.DrainPending(session);
            Assert.AreEqual(0, session.Lucky.MergesSinceLastTrigger, "the first bonus resets the counter");

            TestSessions.MergeUpTo(session, 89); // still level 6, 14 merges after the first bonus
            Assert.AreEqual(0, session.PendingRewardCount);
            Assert.AreEqual(14, session.Lucky.MergesSinceLastTrigger);
            Assert.AreEqual(1, session.Lucky.MergesToNextTrigger);

            session.OnMerge(5); // merge 90 → second lucky bonus, counter resets
            Assert.AreEqual(1, session.PendingRewardCount);
            Assert.AreEqual(PendingRewardKind.LuckyBonus, session.PeekPendingReward().Kind);
            Assert.AreEqual(0, session.Lucky.MergesSinceLastTrigger);
            TestSessions.DrainPending(session);

            // Next 15 merges span level 7 at merge 100 without resetting the lucky counter.
            TestSessions.MergeUpTo(session, 104);
            Assert.AreEqual(1, session.PendingRewardCount, "only level 7 so far; lucky 15 is one merge away");
            Assert.AreEqual(PendingRewardKind.LevelUp, session.PeekPendingReward().Kind);
            Assert.AreEqual(14, session.Lucky.MergesSinceLastTrigger);
            TestSessions.DrainPending(session);

            session.OnMerge(5); // merge 105 → lucky across the level-7 boundary
            Assert.AreEqual(1, session.PendingRewardCount);
            Assert.AreEqual(PendingRewardKind.LuckyBonus, session.PeekPendingReward().Kind);
            Assert.AreEqual(0, session.Lucky.MergesSinceLastTrigger);
        }

        // ---- Items ------------------------------------------------------------

        [Test]
        public void ItemsAreConsumedAndRefilled()
        {
            var session = TestSessions.Create(out _, out _, out var repository, out var analytics);
            var used = new List<ItemType>();
            session.ItemUsed += used.Add;

            Assert.IsTrue(session.TryUseItem(ItemType.Hammer));
            Assert.IsTrue(session.TryUseItem(ItemType.Hammer));
            Assert.IsFalse(session.TryUseItem(ItemType.Hammer), "用完后需要看激励视频");
            CollectionAssert.AreEqual(new[] { ItemType.Hammer, ItemType.Hammer }, used);
            Assert.AreEqual(2, repository.SaveCount, "item use saves immediately");

            session.GrantItem(ItemType.Hammer);
            Assert.AreEqual(1, session.Inventory.GetCount(ItemType.Hammer));
            Assert.AreEqual(1, analytics.Count("item_refill"));
            Assert.IsTrue(session.TryUseItem(ItemType.Hammer));
        }

        [Test]
        public void UpgradeItemRaisesTheTierWithoutCountingAMerge()
        {
            var session = TestSessions.Create();
            int upgraded = 0;
            session.UpgradedByItem += tier => upgraded++;

            Assert.IsTrue(session.OnUpgradeItem(4, out int newTier));
            Assert.AreEqual(5, newTier);
            Assert.IsTrue(session.Chain.IsUnlocked(5));
            Assert.AreEqual(0, session.Levels.MergeCount, "升级道具 is not a merge");
            Assert.AreEqual(0, session.Wallet.Balance, 1e-9);
            Assert.AreEqual(1, upgraded);

            Assert.IsFalse(session.OnUpgradeItem(16, out _), "max tier cannot go higher");
            Assert.IsFalse(session.OnUpgradeItem(0, out _));
        }

        // ---- Restart ----------------------------------------------------------

        [Test]
        public void RestartResetsTheDispenserAndRaisesTheRightTrigger()
        {
            var session = TestSessions.Create(out _, out _, out _, out var analytics);
            var triggers = new List<InterstitialTrigger>();
            var restarted = new List<bool>();
            session.InterstitialTriggered += triggers.Add;
            session.Restarted += restarted.Add;
            session.Dispenser.Pop(false);

            session.NotifyRestart(true);
            Assert.IsTrue(session.Dispenser.CurrentTier >= 1 && session.Dispenser.CurrentTier <= 4, "refilled for the new board");
            Assert.IsTrue(session.Dispenser.NextTier >= 1 && session.Dispenser.NextTier <= 4);
            CollectionAssert.AreEqual(new[] { InterstitialTrigger.RestartAfterFail }, triggers);
            CollectionAssert.AreEqual(new[] { true }, restarted);
            Assert.AreEqual(1, analytics.Count("level_restart"));
            Assert.AreEqual(1, session.Levels.Level, "restart keeps the player level");

            session.NotifyRestart(false);
            Assert.AreEqual(InterstitialTrigger.ManualRestart, triggers[1]);
        }

        // ---- Withdrawal flow ----------------------------------------------

        [Test]
        public void WithdrawNowNeedsTheMethodAndTheRequirement()
        {
            var session = TestSessions.Create();
            TestSessions.MergeUpTo(session, TestSessions.MergesForLevel(30)); // 表1要求实际等级 30

            Assert.IsFalse(session.AdvanceWithdrawStage(out string reason));
            Assert.AreEqual("withdraw method required", reason);

            session.SetWithdrawMethod("PayPal", "Tester", "tester@example.com");
            Assert.IsTrue(session.AdvanceWithdrawStage(out _));
            Assert.AreEqual(WithdrawStage.Eligibility, session.Withdraw.Stage);

            Assert.IsFalse(session.AdvanceWithdrawStage(out reason), "time requirement not met yet");
            Assert.AreEqual("stage requirement not met", reason);
        }

        [Test]
        public void PlayTimeAndRewardedVideoDriveEligibility()
        {
            var session = TestSessions.Create();
            TestSessions.ReachEligibility(session);

            session.AddPlaySeconds(2160);
            Assert.AreEqual(36, session.Withdraw.DisplayMinutesElapsed, 1e-9);

            double removed = session.ReduceEligibilityByAd();
            Assert.AreEqual(300, removed, 1e-9, "看激励视频缩短 5 分钟实际时间");
            Assert.AreEqual(1860, session.Withdraw.RealSecondsAccumulated, 1e-9);

            session.AddPlaySeconds(6840);
            Assert.IsTrue(session.AdvanceWithdrawStage(out _));
            Assert.AreEqual(WithdrawStage.IdentityVerification, session.Withdraw.Stage);
            Assert.AreEqual(0, session.ReduceEligibilityByAd(), 1e-9, "no time to skip outside 阶段二");
        }

        [Test]
        public void RewardsUseIdentityBandsWhileVerifying()
        {
            var session = TestSessions.Create(out var random, out _, out _, out _);
            TestSessions.ReachIdentity(session); // ends at merge 1000 (actual level 30), last lucky at 990, counter = 10
            Assert.AreEqual(0, session.PendingRewardCount);
            double before = session.Wallet.Balance;
            random.Requests.Clear();

            // Lucky bonus at merge 1005 (counter 10 → 15), inside the 0～70% band.
            TestSessions.MergeUpTo(session, 1005);
            PendingReward pending = session.PeekPendingReward();
            Assert.AreEqual(PendingRewardKind.LuckyBonus, pending.Kind);
            Assert.AreEqual(40, random.Requests[0].Min, "0～70% band: 40～60");
            Assert.AreEqual(45, random.Requests[0].Mean, 1e-9);
            Assert.AreEqual(45, pending.AdAmount, 1e-9);
            Assert.AreEqual(4.5, pending.NoAdAmount, 1e-9, "1/10 rule still applies");

            ClaimResult claim = session.ClaimPendingReward(true);
            Assert.AreEqual(45, claim.IdentityProgressCounted, 1e-9);
            Assert.AreEqual(955, session.Withdraw.RemainingIdentityAmount, 1e-9);
            Assert.AreEqual(0.045, session.Withdraw.IdentityProgress, 1e-9);
            Assert.AreEqual(before + 45, session.Wallet.Balance, 1e-9);

            // Level 31 arrives at merge 1040 (lucky bonuses also land at 1020 and 1035, all band 1).
            TestSessions.MergeUpTo(session, 1040);
            Assert.AreEqual(3, session.PendingRewardCount);
            ClaimResult lucky1020 = session.ClaimPendingReward(true); // 45 → remaining 910
            ClaimResult lucky1035 = session.ClaimPendingReward(true); // 45 → remaining 865
            Assert.AreEqual(45, lucky1020.Amount, 1e-9);
            Assert.AreEqual(45, lucky1035.Amount, 1e-9);

            pending = session.PeekPendingReward();
            Assert.AreEqual(PendingRewardKind.LevelUp, pending.Kind);
            Assert.AreEqual(45, random.Requests[3].Mean, 1e-9, "progress 13.5% is still the first band");
            claim = session.ClaimPendingReward(false);
            Assert.AreEqual(4.5, claim.Amount, 1e-9);
            Assert.AreEqual(860.5, session.Withdraw.RemainingIdentityAmount, 1e-9);

            // Past 70% the second band applies, past 90% the third.
            session.Withdraw.RegisterIdentityProgress(860.5 - 250); // remaining 250 → 75% progress
            TestSessions.MergeUpTo(session, 1050); // lucky at 1050
            session.PeekPendingReward();
            Assert.AreEqual(15, random.Requests[4].Min, "70～90% band: 15～40");
            Assert.AreEqual(25, random.Requests[4].Mean, 1e-9);
            session.ClaimPendingReward(true); // +25 → remaining 225 (77.5%)

            session.Withdraw.RegisterIdentityProgress(150); // remaining 75 → 92.5%
            TestSessions.MergeUpTo(session, 1065); // lucky at 1065
            session.PeekPendingReward();
            Assert.AreEqual(10, random.Requests[5].Min, "90～100% band: 10～15");
            Assert.AreEqual(12, random.Requests[5].Mean, 1e-9);
            session.ClaimPendingReward(true);

            // Once the requirement is met rewards go back to the normal rules.
            session.Withdraw.RegisterIdentityProgress(1000);
            Assert.IsTrue(session.Withdraw.IsIdentityMet);
            TestSessions.MergeUpTo(session, 1080); // level 32 at 1080 coincides with lucky(1080); lucky queued first
            while (session.PendingRewardCount > 1)
            {
                session.ClaimPendingReward(true);
            }

            random.Requests.Clear();
            PendingReward normalLevelUp = session.PeekPendingReward();
            Assert.AreEqual(PendingRewardKind.LevelUp, normalLevelUp.Kind);
            Assert.AreEqual(1, random.Requests.Count);
            Assert.AreEqual(10, random.Requests[0].Min);
            Assert.AreEqual(16, random.Requests[0].Mean, 1e-9, "normal level-up rule (均值 16)");
        }

        [Test]
        public void SubmittingForReviewLocksCashRestartsTableTwoAndLoopsSevenDayReviews()
        {
            var session = TestSessions.Create(out _, out var clock, out _, out var analytics);
            TestSessions.ReachIdentity(session);
            TestSessions.MergeUpTo(session, 1005); // lucky bonus rolled in band 1 → +45
            TestSessions.DrainPending(session);
            session.Withdraw.RegisterIdentityProgress(1000);
            double available = session.Wallet.Available;
            Assert.Greater(available, 0);
            double lifetimeBefore = session.Wallet.LifetimeEarned;

            Assert.IsTrue(session.AdvanceWithdrawStage(out string reason), reason);
            Assert.AreEqual(WithdrawStage.LevelRequirement, session.Withdraw.Stage, "提审后主线立即重开等级要求（表2）");
            Assert.IsFalse(session.Withdraw.IsFirstWithdrawal);
            Assert.AreEqual(8, session.Withdraw.LevelStageStartBigLevel);
            Assert.AreEqual(48, session.Withdraw.TargetLevel);
            Assert.IsFalse(session.Withdraw.IsLevelRequirementMet);

            ReviewEntry first = session.Withdraw.History[0];
            Assert.AreEqual(available, first.Amount, 1e-9, "the whole available balance is submitted");
            Assert.AreEqual(available, session.Wallet.Extracting, 1e-9);
            Assert.AreEqual(0, session.Wallet.Available, 1e-9, "可用金额扣除提取中");
            Assert.AreEqual(1, analytics.Count("review_submit"));

            clock.AdvanceDays(6);
            Assert.IsFalse(session.Tick());
            Assert.AreEqual(ReviewStatus.Extracting, first.Status);

            clock.AdvanceDays(1.5);
            Assert.IsTrue(session.Tick(), "7 天倒计时结束 → 提取失败");
            Assert.AreEqual(ReviewStatus.Failed, first.Status);
            Assert.AreEqual(0, session.Wallet.Extracting, 1e-9);
            Assert.AreEqual(available, session.Wallet.Available, 1e-9, "failed review releases the cash");
            Assert.AreEqual(1, analytics.Count("review_failed"));
            Assert.IsFalse(session.Tick(), "reported once");
            Assert.AreEqual(WithdrawStage.LevelRequirement, session.Withdraw.Stage, "后台审核失败不影响主线阶段");

            // 表2 非首次等级要求：从进入时的实际 30 级再升 145 级到 175 级。
            TestSessions.MergeUpTo(session, TestSessions.MergesForLevel(174));
            Assert.IsFalse(session.Withdraw.IsLevelRequirementMet);
            Assert.AreEqual(47, session.GetLevelDisplay().Level);
            TestSessions.MergeUpTo(session, TestSessions.MergesForLevel(175));
            Assert.IsTrue(session.Withdraw.IsLevelRequirementMet);
            Assert.AreEqual(48, session.GetLevelDisplay().Level);
            Assert.AreEqual(lifetimeBefore, session.Wallet.LifetimeEarned, 1e-9, "5 级合成本身不产生直接金额");

            // 失败记录可在任何阶段重提，开启下一轮 7 天审核。
            Assert.IsTrue(session.ResubmitReview(first.Id));
            Assert.AreEqual(2, session.Withdraw.History.Count, "每次新的提取审核都在历史记录中单独新增一条");
            ReviewEntry second = session.Withdraw.History[1];
            Assert.AreEqual(available, second.Amount, 1e-9);
            Assert.AreEqual(available, session.Wallet.Extracting, 1e-9, "locked again");
            Assert.IsFalse(session.ResubmitReview(first.Id), "one review at a time");

            // Future server path: a completed review pays out the locked cash without disturbing the current cycle.
            Assert.IsTrue(session.CompleteReview(second.Id));
            Assert.AreEqual(ReviewStatus.Success, second.Status);
            Assert.AreEqual(0, session.Wallet.Extracting, 1e-9);
            Assert.AreEqual(0, session.Wallet.Balance, 1e-9, "paid out");
            Assert.AreEqual(48, session.Withdraw.TargetLevel);
            Assert.AreEqual(1, analytics.Count("review_success"));
            Assert.IsFalse(session.CompleteReview(second.Id));
        }

        // ---- Persistence ----------------------------------------------------

        [Test]
        public void SaveRoundTripRestoresEveryPieceOfState()
        {
            var session = TestSessions.Create(out var random, out var clock, out var repository, out _);
            random.EnqueueNormal(17, 16);
            TestSessions.MergeUpTo(session, TestSessions.MergesForLevel(30)); // 实际 30 级，表1等级要求达成
            Assert.AreEqual(1.7, session.ClaimPendingReward(false).Amount, 1e-9, "claim the level-2 reward without the ad");
            session.PeekPendingReward(); // materialises the next head (level 3 → 16)
            session.TryUseItem(ItemType.Bomb);
            session.SetWithdrawMethod("PayPal", "Tester", "tester@example.com");
            Assert.IsTrue(session.AdvanceWithdrawStage(out _));
            session.AddPlaySeconds(1234);
            session.ReduceEligibilityByAd();
            session.MarkCompleteTutorial();
            session.Ads.NotifyAdShown(AdType.Rewarded);
            session.UpdateSettings(new SessionSettings { Music = false, Sound = true, Vibration = true });
            session.Dispenser.Pop(false);
            int expectedPending = session.PendingRewardCount;
            session.Save();
            Assert.IsNotNull(repository.Data);

            var restored = GameSession.Start(TestSessions.DefaultConfig(), new FakeRandom(), clock, repository, new RecordingAnalytics());

            Assert.IsFalse(restored.IsFresh);
            Assert.AreEqual(TestSessions.MergesForLevel(30), restored.Levels.MergeCount);
            Assert.AreEqual(30, restored.Levels.Level);
            Assert.AreEqual(session.Lucky.HasTriggered, restored.Lucky.HasTriggered);
            Assert.AreEqual(session.Lucky.MergesSinceLastTrigger, restored.Lucky.MergesSinceLastTrigger);
            CollectionAssert.AreEqual(session.Chain.GetState(), restored.Chain.GetState());
            Assert.AreEqual(expectedPending, restored.PendingRewardCount);
            PendingReward head = restored.PeekPendingReward();
            Assert.AreEqual(PendingRewardKind.LevelUp, head.Kind);
            Assert.AreEqual(3, head.Level, "the claimed level-2 reward is gone");
            Assert.AreEqual(16, head.AdAmount, 1e-9, "rolled amounts survive the reload");
            Assert.AreEqual(1.6, head.NoAdAmount, 1e-9);
            Assert.AreEqual(1.7, restored.Wallet.Balance, 1e-9);
            Assert.AreEqual(1.7, restored.Wallet.LifetimeEarned, 1e-9);
            CollectionAssert.AreEqual(session.Inventory.GetCounts(), restored.Inventory.GetCounts());
            CollectionAssert.AreEqual(session.Dispenser.GetQueue(), restored.Dispenser.GetQueue());
            Assert.AreEqual(WithdrawStage.Eligibility, restored.Withdraw.Stage);
            Assert.AreEqual(934, restored.Withdraw.RealSecondsAccumulated, 1e-9);
            Assert.AreEqual(8, restored.Withdraw.TargetLevel);
            Assert.IsTrue(restored.Withdraw.IsFirstWithdrawal);
            Assert.AreEqual("PayPal", restored.Withdraw.Method.MethodType);
            Assert.IsTrue(restored.TutorialShown);
            Assert.IsFalse(restored.Settings.Music);
            Assert.IsTrue(restored.Settings.Sound);
            Assert.AreEqual(session.Ads.LastAdShownUtcTicks, restored.Ads.LastAdShownUtcTicks);
        }

        [Test]
        public void ReviewHistorySurvivesAReload()
        {
            var session = TestSessions.Create(out _, out var clock, out var repository, out _);
            TestSessions.ReachIdentity(session);
            session.Withdraw.RegisterIdentityProgress(1000);
            double available = session.Wallet.Available;
            Assert.Greater(available, 0, "the drained popups from the helper are in the balance");
            Assert.IsTrue(session.AdvanceWithdrawStage(out _));
            string entryId = session.Withdraw.History[0].Id;

            var restored = GameSession.Start(TestSessions.DefaultConfig(), new FakeRandom(), clock, repository, new RecordingAnalytics());
            Assert.AreEqual(WithdrawStage.LevelRequirement, restored.Withdraw.Stage, "提审后主线重开表2并随存档恢复");
            Assert.IsFalse(restored.Withdraw.IsFirstWithdrawal);
            Assert.AreEqual(48, restored.Withdraw.TargetLevel);
            Assert.AreEqual(30, restored.Withdraw.LevelStageStartActualLevel);
            Assert.AreEqual(1, restored.Withdraw.History.Count);
            Assert.AreEqual(entryId, restored.Withdraw.History[0].Id);
            Assert.AreEqual(available, restored.Wallet.Extracting, 1e-9);
            Assert.AreEqual(0, restored.Wallet.Available, 1e-9);

            clock.AdvanceDays(8);
            Assert.IsTrue(restored.Tick());
            Assert.AreEqual(ReviewStatus.Failed, restored.Withdraw.History[0].Status);
            Assert.AreEqual(available, restored.Wallet.Available, 1e-9);
        }

        [Test]
        public void IgnoreSaveStartsOverAndDeletesTheOldSave()
        {
            var session = TestSessions.Create(out _, out var clock, out var repository, out _);
            TestSessions.MergeUpTo(session, 10);
            session.Save();

            var fresh = GameSession.Start(TestSessions.DefaultConfig(), new FakeRandom(), clock, repository, new RecordingAnalytics(), ignoreSave: true);
            Assert.IsTrue(fresh.IsFresh);
            Assert.IsNull(repository.Data);
            Assert.AreEqual(0, fresh.Levels.MergeCount);
            Assert.AreEqual(1, fresh.Levels.Level);
        }
    }
}
