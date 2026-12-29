using System;
using System.Collections.Generic;
using JuiceZuneloCash.Core.Configuration;
using JuiceZuneloCash.Core.Progression;
using JuiceZuneloCash.Core.Services;
using JuiceZuneloCash.Core.Withdraw;
using NUnit.Framework;

namespace JuiceZuneloCash.Tests
{
    [TestFixture]
    public class WithdrawControllerTests
    {
        private WithdrawConfig _config;
        private FakeClock _clock;
        private WithdrawController _withdraw;

        [OneTimeSetUp]
        public void ConfigSetUp()
        {
            _config = GameConfig.CreateDefault().Withdraw;
        }

        [SetUp]
        public void SetUp()
        {
            _clock = new FakeClock();
            _withdraw = new WithdrawController(_config, _clock);
        }

        private WithdrawMethod FilledMethod()
        {
            return new WithdrawMethod { MethodType = "PayPal", AccountName = "Tester", AccountNumber = "tester@example.com" };
        }

        // ---- 阶段一 ----------------------------------------------------------

        [Test]
        public void FreshFlowWaitsForLevelEight()
        {
            Assert.AreEqual(WithdrawStage.LevelRequirement, _withdraw.Stage);
            Assert.IsTrue(_withdraw.IsFirstWithdrawal);
            Assert.AreEqual(8, _withdraw.TargetLevel);
            Assert.IsFalse(_withdraw.IsLevelRequirementMet);
            Assert.IsFalse(_withdraw.CanAdvance);
            Assert.IsFalse(_withdraw.Advance());
            Assert.AreEqual(WithdrawStage.LevelRequirement, _withdraw.Stage, "cannot skip the level requirement");
        }

        [Test]
        public void ReachingTheTargetLevelUnlocksTheNextStage()
        {
            int progressEvents = 0;
            _withdraw.ProgressChanged += () => progressEvents++;

            _withdraw.NotifyPlayerLevel(7);
            Assert.IsFalse(_withdraw.IsLevelRequirementMet);
            Assert.AreEqual(1, progressEvents);

            _withdraw.NotifyPlayerLevel(7);
            Assert.AreEqual(1, progressEvents, "same level is ignored");

            _withdraw.NotifyPlayerLevel(8);
            Assert.IsTrue(_withdraw.IsLevelRequirementMet);
            Assert.IsTrue(_withdraw.IsStageRequirementMet);
            Assert.IsTrue(_withdraw.CanAdvance);

            Assert.IsTrue(_withdraw.Advance());
            Assert.AreEqual(WithdrawStage.Eligibility, _withdraw.Stage);
            Assert.AreEqual(0, _withdraw.RealSecondsAccumulated);
        }

        [Test]
        public void StageChangedCarriesFromAndTo()
        {
            var changes = new List<string>();
            _withdraw.StageChanged += (from, to) => changes.Add(from + "->" + to);
            _withdraw.NotifyPlayerLevel(8);
            _withdraw.Advance();
            CollectionAssert.AreEqual(new[] { "LevelRequirement->Eligibility" }, changes);
        }

        // ---- 阶段二 ----------------------------------------------------------

        [Test]
        public void RealAndDisplayedTimeFollowTable8()
        {
            Assert.AreEqual(6840, _withdraw.RequiredRealSeconds, 1e-6, "36 + 24 + 24 + 30 real minutes");

            Assert.AreEqual(0, _withdraw.RealSecondsToDisplayMinutes(0), 1e-9);
            Assert.AreEqual(36, _withdraw.RealSecondsToDisplayMinutes(36 * 60), 1e-9, "0～60% is 1:1");
            Assert.AreEqual(48, _withdraw.RealSecondsToDisplayMinutes(60 * 60), 1e-9, "60～80% is 2:1");
            Assert.AreEqual(54, _withdraw.RealSecondsToDisplayMinutes(84 * 60), 1e-9, "80～90% is 4:1");
            Assert.AreEqual(60, _withdraw.RealSecondsToDisplayMinutes(114 * 60), 1e-9, "90～100% is 5:1");
            Assert.AreEqual(60, _withdraw.RealSecondsToDisplayMinutes(999 * 60), 1e-9, "clamped");

            Assert.AreEqual(1800, _withdraw.DisplayMinutesToRealSeconds(30), 1e-6);
            Assert.AreEqual(2160, _withdraw.DisplayMinutesToRealSeconds(36), 1e-6);
            Assert.AreEqual(3600, _withdraw.DisplayMinutesToRealSeconds(48), 1e-6);
            Assert.AreEqual(5040, _withdraw.DisplayMinutesToRealSeconds(54), 1e-6);
            Assert.AreEqual(6840, _withdraw.DisplayMinutesToRealSeconds(60), 1e-6);

            Assert.AreEqual(37.5, _withdraw.RealSecondsToDisplayMinutes(_withdraw.DisplayMinutesToRealSeconds(37.5)), 1e-9, "round trip");
        }

        [Test]
        public void PlayTimeOnlyCountsInEligibility()
        {
            _withdraw.AddPlaySeconds(500);
            Assert.AreEqual(0, _withdraw.RealSecondsAccumulated, "not in 阶段二 yet");

            _withdraw.NotifyPlayerLevel(8);
            _withdraw.Advance();
            _withdraw.AddPlaySeconds(2160);
            Assert.AreEqual(36, _withdraw.DisplayMinutesElapsed, 1e-9);
            Assert.AreEqual(24, _withdraw.DisplayMinutesRemaining, 1e-9);
            Assert.AreEqual(0.6, _withdraw.EligibilityProgress, 1e-9);
            Assert.IsFalse(_withdraw.IsEligibilityMet);

            _withdraw.AddPlaySeconds(-100);
            Assert.AreEqual(2160, _withdraw.RealSecondsAccumulated, "negative delta ignored");
        }

        [Test]
        public void SixtyDisplayedMinutesTake114RealMinutes()
        {
            _withdraw.NotifyPlayerLevel(8);
            _withdraw.Advance();
            _withdraw.AddPlaySeconds(6840 - 1);
            Assert.IsFalse(_withdraw.IsEligibilityMet);
            _withdraw.AddPlaySeconds(1);
            Assert.IsTrue(_withdraw.IsEligibilityMet);
            Assert.AreEqual(0, _withdraw.DisplayMinutesRemaining, 1e-9);
            Assert.AreEqual(1, _withdraw.EligibilityProgress, 1e-9);
            Assert.IsTrue(_withdraw.CanAdvance);

            _withdraw.AddPlaySeconds(1000);
            Assert.AreEqual(6840, _withdraw.RealSecondsAccumulated, 1e-9, "time does not overshoot");
        }

        [Test]
        public void RewardedVideoCutsFiveRealMinutes()
        {
            _withdraw.NotifyPlayerLevel(8);
            _withdraw.Advance();
            Assert.AreEqual(0, _withdraw.ApplyRewardedTimeReduction(), "nothing banked yet");

            _withdraw.AddPlaySeconds(1000);
            Assert.AreEqual(300, _withdraw.ApplyRewardedTimeReduction(), 1e-9);
            Assert.AreEqual(700, _withdraw.RealSecondsAccumulated, 1e-9);

            _withdraw.AddPlaySeconds(6000);
            Assert.AreEqual(300, _withdraw.ApplyRewardedTimeReduction(), 1e-9);
            _withdraw.AddPlaySeconds(1000);
            Assert.IsTrue(_withdraw.IsEligibilityMet);
            Assert.AreEqual(0, _withdraw.ApplyRewardedTimeReduction(), "nothing left to skip");
        }

        // ---- 阶段三 ----------------------------------------------------------

        [Test]
        public void IdentityNeedsOneThousandDollars()
        {
            _withdraw.NotifyPlayerLevel(8);
            _withdraw.Advance();
            _withdraw.AddPlaySeconds(6840);
            Assert.IsTrue(_withdraw.Advance());
            Assert.AreEqual(WithdrawStage.IdentityVerification, _withdraw.Stage);
            Assert.AreEqual(1000, _withdraw.RemainingIdentityAmount, 1e-9);
            Assert.AreEqual(0, _withdraw.IdentityProgress, 1e-9);
            Assert.IsFalse(_withdraw.IsIdentityMet);
            Assert.IsFalse(_withdraw.CanAdvance, "leaving 阶段三 is a submission, not an advance");

            Assert.AreEqual(450, _withdraw.RegisterIdentityProgress(450), 1e-9);
            Assert.AreEqual(550, _withdraw.RemainingIdentityAmount, 1e-9);
            Assert.AreEqual(0.45, _withdraw.IdentityProgress, 1e-9);

            Assert.AreEqual(550, _withdraw.RegisterIdentityProgress(700), 1e-9, "only what is still needed counts");
            Assert.AreEqual(0, _withdraw.RemainingIdentityAmount, 1e-9);
            Assert.IsTrue(_withdraw.IsIdentityMet);
            Assert.AreEqual(1, _withdraw.IdentityProgress, 1e-9);

            Assert.AreEqual(0, _withdraw.RegisterIdentityProgress(100), 1e-9, "rewards after the requirement no longer count");
        }

        [Test]
        public void IdentityProgressIsIgnoredInOtherStages()
        {
            Assert.AreEqual(0, _withdraw.RegisterIdentityProgress(500), 1e-9);
            Assert.AreEqual(1000, _withdraw.RemainingIdentityAmount, 1e-9);
        }

        // ---- 阶段四 ----------------------------------------------------------

        private void ReachIdentityMet()
        {
            _withdraw.NotifyPlayerLevel(8);
            _withdraw.Advance();
            _withdraw.AddPlaySeconds(6840);
            _withdraw.Advance();
            _withdraw.RegisterIdentityProgress(1000);
        }

        [Test]
        public void SubmitCreatesAnExtractingEntryAndLocksTheStage()
        {
            ReachIdentityMet();
            ReviewEntry submitted = null;
            _withdraw.ReviewSubmitted += entry => submitted = entry;

            ReviewEntry entry = _withdraw.SubmitForReview(1234.5);
            Assert.IsNotNull(entry);
            Assert.AreSame(entry, submitted);
            Assert.AreEqual(_clock.UtcNow, entry.SubmittedUtc);
            Assert.AreEqual(1234.5, entry.Amount, 1e-9);
            Assert.AreEqual(ReviewStatus.Extracting, entry.Status);
            Assert.AreEqual(1, entry.Round);
            Assert.AreEqual(WithdrawStage.Review, _withdraw.Stage);
            Assert.AreEqual(1, _withdraw.History.Count);
            Assert.IsTrue(_withdraw.HasExtractingEntry());
            Assert.IsFalse(_withdraw.CanAdvance);
            Assert.IsNull(_withdraw.SubmitForReview(500), "cannot submit twice");
        }

        [Test]
        public void SubmissionNeedsIdentityVerifiedAndCash()
        {
            Assert.IsNull(_withdraw.SubmitForReview(100), "wrong stage");

            ReachIdentityMet();
            Assert.IsNull(_withdraw.SubmitForReview(0), "nothing to withdraw");
        }

        [Test]
        public void ReviewFailsAfterSevenDays()
        {
            ReachIdentityMet();
            ReviewEntry entry = _withdraw.SubmitForReview(500);
            ReviewEntry failed = null;
            _withdraw.ReviewFailed += e => failed = e;

            _clock.AdvanceDays(6.99);
            _withdraw.Tick(_clock.UtcNow);
            Assert.IsNull(failed);
            Assert.AreEqual(ReviewStatus.Extracting, entry.Status);

            _clock.AdvanceDays(0.02);
            _withdraw.Tick(_clock.UtcNow);
            Assert.AreSame(entry, failed);
            Assert.AreEqual(ReviewStatus.Failed, entry.Status);
            Assert.AreEqual(_clock.UtcNow, entry.StatusChangedUtc);
            Assert.IsFalse(_withdraw.HasExtractingEntry());

            failed = null;
            _withdraw.Tick(_clock.UtcNow);
            Assert.IsNull(failed, "failure is reported once");
        }

        [Test]
        public void ResubmitStartsAnotherCountdownAsANewRow()
        {
            ReachIdentityMet();
            ReviewEntry first = _withdraw.SubmitForReview(500);
            Assert.IsFalse(_withdraw.CanResubmit(first.Id), "still extracting");
            Assert.IsNull(_withdraw.Resubmit(first.Id));

            _clock.AdvanceDays(7);
            _withdraw.Tick(_clock.UtcNow);
            Assert.AreEqual(ReviewStatus.Failed, first.Status);
            Assert.IsTrue(_withdraw.CanResubmit(first.Id));

            _clock.AdvanceDays(1);
            ReviewEntry second = _withdraw.Resubmit(first.Id);
            Assert.IsNotNull(second);
            Assert.AreNotSame(first, second);
            Assert.IsFalse(string.IsNullOrEmpty(second.Id) && first.Id == second.Id);
            Assert.AreEqual(500, second.Amount, 1e-9);
            Assert.AreEqual(ReviewStatus.Extracting, second.Status);
            Assert.AreEqual(2, second.Round);
            Assert.AreEqual(_clock.UtcNow, second.SubmittedUtc);
            Assert.AreEqual(2, _withdraw.History.Count, "每次新的提取审核都在历史记录中单独新增一条");
            Assert.AreEqual(ReviewStatus.Failed, first.Status, "the old row keeps its status");
            Assert.IsFalse(_withdraw.CanResubmit(first.Id), "only one review extracts at a time");

            _clock.AdvanceDays(7);
            _withdraw.Tick(_clock.UtcNow);
            Assert.AreEqual(ReviewStatus.Failed, second.Status);
            Assert.IsTrue(_withdraw.CanResubmit(first.Id));
            Assert.IsTrue(_withdraw.CanResubmit(second.Id));

            Assert.IsFalse(_withdraw.CanResubmit("missing"));
        }

        [Test]
        public void CompletingAReviewRestartsFromTheLevelRequirementWithTheNextTarget()
        {
            ReachIdentityMet();
            ReviewEntry entry = _withdraw.SubmitForReview(500);
            ReviewEntry completed = null;
            var stages = new List<WithdrawStage>();
            _withdraw.ReviewCompleted += e => completed = e;
            _withdraw.StageChanged += (from, to) => stages.Add(to);

            Assert.IsFalse(_withdraw.CompleteReview(entry.Id + "x"));
            Assert.IsTrue(_withdraw.CompleteReview(entry.Id));
            Assert.AreSame(entry, completed);
            Assert.AreEqual(ReviewStatus.Success, entry.Status);
            Assert.IsFalse(_withdraw.IsFirstWithdrawal);
            Assert.AreEqual(1, _withdraw.CompletedWithdrawals);
            Assert.AreEqual(58, _withdraw.TargetLevel, "8 + 50");
            Assert.AreEqual(WithdrawStage.LevelRequirement, _withdraw.Stage);
            Assert.AreEqual(0, _withdraw.RealSecondsAccumulated);
            Assert.AreEqual(1000, _withdraw.RemainingIdentityAmount, 1e-9);
            CollectionAssert.AreEqual(new[] { WithdrawStage.LevelRequirement }, stages, "subscribed after the submission");
            Assert.IsFalse(_withdraw.CompleteReview(entry.Id), "already completed");
        }

        // ---- History / method ---------------------------------------------

        [Test]
        public void HistorySortsExtractingFirstThenNewestChange()
        {
            ReachIdentityMet();
            ReviewEntry first = _withdraw.SubmitForReview(500);
            _clock.AdvanceDays(7);
            _withdraw.Tick(_clock.UtcNow); // first failed at day 7
            _clock.AdvanceDays(1);
            ReviewEntry second = _withdraw.Resubmit(first.Id);
            _clock.AdvanceDays(7);
            _withdraw.Tick(_clock.UtcNow); // second failed at day 15
            _clock.AdvanceDays(1);
            ReviewEntry third = _withdraw.Resubmit(first.Id);

            List<ReviewEntry> sorted = _withdraw.GetSortedHistory();
            CollectionAssert.AreEqual(new[] { third, second, first }, sorted, "提取中 above 失败, newest change on top");
        }

        [Test]
        public void WithdrawMethodMustBeFilledIn()
        {
            Assert.IsFalse(_withdraw.HasWithdrawMethod);
            _withdraw.SetMethod(new WithdrawMethod { MethodType = "PayPal", AccountName = "", AccountNumber = "x" });
            Assert.IsFalse(_withdraw.HasWithdrawMethod, "account name missing");
            _withdraw.SetMethod(null);
            Assert.IsFalse(_withdraw.HasWithdrawMethod);

            int changes = 0;
            _withdraw.MethodChanged += () => changes++;
            _withdraw.SetMethod(FilledMethod());
            Assert.IsTrue(_withdraw.HasWithdrawMethod);
            Assert.AreEqual(1, changes);
            Assert.AreEqual("PayPal", _withdraw.Method.MethodType);
        }

        [Test]
        public void StateCanBeRestored()
        {
            ReachIdentityMet();
            ReviewEntry entry = _withdraw.SubmitForReview(500);
            _withdraw.SetMethod(FilledMethod());

            var restored = new WithdrawController(_config, _clock);
            restored.SetState(
                _withdraw.Stage, _withdraw.IsFirstWithdrawal, _withdraw.CompletedWithdrawals, _withdraw.TargetLevel,
                _withdraw.RealSecondsAccumulated, _withdraw.RemainingIdentityAmount, _withdraw.Method, _withdraw.History);

            Assert.AreEqual(WithdrawStage.Review, restored.Stage);
            Assert.AreEqual(1, restored.History.Count);
            Assert.AreEqual(entry.Id, restored.History[0].Id);
            Assert.IsTrue(restored.HasWithdrawMethod);
        }
    }
}
