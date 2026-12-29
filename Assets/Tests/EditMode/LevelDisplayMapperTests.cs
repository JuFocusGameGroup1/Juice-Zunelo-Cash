using JuiceZuneloCash.Core.Configuration;
using JuiceZuneloCash.Core.Progression;
using JuiceZuneloCash.Core.Services;
using JuiceZuneloCash.Core.Withdraw;
using NUnit.Framework;

namespace JuiceZuneloCash.Tests
{
    [TestFixture]
    public class LevelDisplayMapperTests
    {
        private GameConfig _config;

        [OneTimeSetUp]
        public void SetUp()
        {
            _config = GameConfig.CreateDefault();
        }

        [Test]
        public void ActualLevelIsTheRunningSumOfSubLevels_FirstTable()
        {
            var table = _config.Withdraw.LevelRequirement.FirstWithdrawalTable;
            double[] expected = { 1, 2, 3, 4, 6, 10, 18, 30 };
            for (int level = 1; level <= 8; level++)
            {
                Assert.AreEqual(expected[level - 1], LevelDisplayMapper.GetCumulativeActual(table, level), 1e-9, "level " + level);
                Assert.AreEqual(expected[level - 1], table[level - 1].ActualLevel, 1e-9, "table column agrees with the sum");
            }

            Assert.AreEqual(2, LevelDisplayMapper.GetSubLevels(table, 5));
            Assert.AreEqual(12, LevelDisplayMapper.GetSubLevels(table, 8));
            Assert.AreEqual(12, LevelDisplayMapper.GetSubLevels(table, 9), "levels past the table repeat the last row");
            Assert.AreEqual(42, LevelDisplayMapper.GetCumulativeActual(table, 9), 1e-9);
        }

        [Test]
        public void ActualLevelIsTheRunningSumOfSubLevels_SubsequentTable()
        {
            var table = _config.Withdraw.LevelRequirement.SubsequentWithdrawalTable;
            double[] cumulativeAt = { 5, 10, 12, 23, 39, 60, 86, 117, 145 };
            int[] levels = { 5, 10, 11, 16, 21, 26, 31, 36, 40 };
            for (int i = 0; i < levels.Length; i++)
            {
                Assert.AreEqual(cumulativeAt[i], LevelDisplayMapper.GetCumulativeActual(table, levels[i]), 1e-9, "level " + levels[i]);
            }

            Assert.AreEqual(1, LevelDisplayMapper.GetSubLevels(table, 10));
            Assert.AreEqual(2, LevelDisplayMapper.GetSubLevels(table, 11));
            Assert.AreEqual(3, LevelDisplayMapper.GetSubLevels(table, 16));
            Assert.AreEqual(7, LevelDisplayMapper.GetSubLevels(table, 36));
            Assert.AreEqual(7, LevelDisplayMapper.GetSubLevels(table, 41), "extrapolated");
            Assert.AreEqual(152, LevelDisplayMapper.GetCumulativeActual(table, 41), 1e-9);
        }

        [Test]
        public void DisplayFollowsProgressInsideTheCurrentLevel()
        {
            var levels = new LevelProgress(_config.Level);
            levels.AddMerges(22); // level 5, 2 of the 5 merges towards level 6

            LevelDisplayInfo info = LevelDisplayMapper.Compute(_config.Withdraw, true, levels, 8);
            Assert.AreEqual(5, info.PlayerLevel);
            Assert.AreEqual(0.4, info.ProgressToNextLevel, 1e-9);
            Assert.AreEqual(3, info.MergesToNextLevel);
            Assert.AreEqual(8, info.TargetLevel);
            Assert.AreEqual(3, info.LevelsLeft);
            Assert.AreEqual(2, info.SubLevelCount, "小等级要求 of level 5");
            Assert.AreEqual(0, info.SubLevelIndex);
            Assert.AreEqual(4.8, info.ActualLevel, 1e-9, "4 completed sub-levels + 40% of 2");
            Assert.AreEqual(30, info.TargetActualLevel, 1e-9);
            Assert.IsFalse(info.IsTargetReached);
        }

        [Test]
        public void SubLevelIndexAdvancesWithMergeProgress()
        {
            var levels = new LevelProgress(_config.Level);
            levels.AddMerges(21); // 20% of the way from level 5 to 6, one of two sub-levels
            LevelDisplayInfo info = LevelDisplayMapper.Compute(_config.Withdraw, true, levels, 8);
            Assert.AreEqual(0, info.SubLevelIndex);
            Assert.AreEqual(4.4, info.ActualLevel, 1e-9);

            levels.AddMerges(2); // 60%
            info = LevelDisplayMapper.Compute(_config.Withdraw, true, levels, 8);
            Assert.AreEqual(1, info.SubLevelIndex);
            Assert.AreEqual(5.2, info.ActualLevel, 1e-9);
        }

        [Test]
        public void TargetReachedReportsNoLevelsLeft()
        {
            var levels = new LevelProgress(_config.Level);
            levels.AddMerges(30); // level 9
            LevelDisplayInfo info = LevelDisplayMapper.Compute(_config.Withdraw, true, levels, 8);
            Assert.AreEqual(9, info.PlayerLevel);
            Assert.AreEqual(0, info.LevelsLeft);
            Assert.IsTrue(info.IsTargetReached);
        }

        [Test]
        public void NonFirstWithdrawalUsesTheSubsequentTable()
        {
            var levels = new LevelProgress(_config.Level);
            levels.AddMerges(22);
            LevelDisplayInfo info = LevelDisplayMapper.Compute(_config.Withdraw, false, levels, 58);
            Assert.AreEqual(1, info.SubLevelCount, "levels 1–10 hold a single sub-level in 表2");
            Assert.AreEqual(4.4, info.ActualLevel, 1e-9, "4 completed + 40% of 1");
            Assert.AreEqual(271, info.TargetActualLevel, 1e-9, "145 + 18 levels × 7 sub-levels");
            Assert.AreEqual(53, info.LevelsLeft);
        }
    }

    [TestFixture]
    public class WithdrawCopyTests
    {
        private GameConfig _config;
        private WithdrawController _withdraw;

        [OneTimeSetUp]
        public void ConfigSetUp()
        {
            _config = GameConfig.CreateDefault();
        }

        [SetUp]
        public void SetUp()
        {
            _withdraw = new WithdrawController(_config.Withdraw, new FakeClock());
        }

        private LevelDisplayInfo DisplayFor(int merges)
        {
            var levels = new LevelProgress(_config.Level);
            levels.AddMerges(merges);
            _withdraw.NotifyPlayerLevel(levels.Level); // GameSession does this on every level-up
            return LevelDisplayMapper.Compute(_config.Withdraw, _withdraw.IsFirstWithdrawal, levels, _withdraw.TargetLevel);
        }

        [Test]
        public void StageTitlesFollowTheDoc()
        {
            Assert.AreEqual("Exchange Cash", WithdrawCopy.GetStageTitle(WithdrawStage.LevelRequirement));
            Assert.AreEqual("Obtaining eligibility...", WithdrawCopy.GetStageTitle(WithdrawStage.Eligibility));
            Assert.AreEqual("Verifying Identity...", WithdrawCopy.GetStageTitle(WithdrawStage.IdentityVerification));
            Assert.AreEqual("Processing withdrawal...", WithdrawCopy.GetStageTitle(WithdrawStage.Review));
        }

        [Test]
        public void LevelStageButtonShowsProgressBreakdown()
        {
            Assert.AreEqual(
                "Lv 5/8 · 3 merges to Lv 6 · Sub-level 0/2",
                WithdrawCopy.GetWithdrawButtonText(_withdraw, DisplayFor(22), 0));
        }

        [Test]
        public void EveryFinishedStageShowsWithdrawNow()
        {
            Assert.AreEqual("Withdraw Now", WithdrawCopy.GetWithdrawButtonText(_withdraw, DisplayFor(30), 0), "level met");

            _withdraw.NotifyPlayerLevel(8);
            _withdraw.Advance();
            _withdraw.AddPlaySeconds(2160);
            Assert.AreEqual("24 min to withdraw all", WithdrawCopy.GetWithdrawButtonText(_withdraw, DisplayFor(30), 0));
            _withdraw.AddPlaySeconds(4680);
            Assert.AreEqual("Withdraw Now", WithdrawCopy.GetWithdrawButtonText(_withdraw, DisplayFor(30), 0), "time met");

            _withdraw.Advance();
            Assert.AreEqual("$1,000 left to withdraw all", WithdrawCopy.GetWithdrawButtonText(_withdraw, DisplayFor(30), 0));
            _withdraw.RegisterIdentityProgress(449.5);
            Assert.AreEqual("$550.50 left to withdraw all", WithdrawCopy.GetWithdrawButtonText(_withdraw, DisplayFor(30), 0));
            _withdraw.RegisterIdentityProgress(1000);
            Assert.AreEqual("Withdraw Now", WithdrawCopy.GetWithdrawButtonText(_withdraw, DisplayFor(30), 0), "identity met");

            _withdraw.SubmitForReview(1000);
            Assert.AreEqual("Withdraw $1,000", WithdrawCopy.GetWithdrawButtonText(_withdraw, DisplayFor(30), 1000));
        }

        [Test]
        public void LevelStartHintFollowsTheStage()
        {
            Assert.AreEqual("3 levels left to withdraw all instantly", WithdrawCopy.GetLevelStartHint(_withdraw, DisplayFor(22)));
            Assert.AreEqual("1 level left to withdraw all instantly", WithdrawCopy.GetLevelStartHint(_withdraw, DisplayFor(26)));
            Assert.AreEqual("You can now withdraw cash.", WithdrawCopy.GetLevelStartHint(_withdraw, DisplayFor(30)));

            _withdraw.NotifyPlayerLevel(8);
            _withdraw.Advance();
            _withdraw.AddPlaySeconds(2160);
            Assert.AreEqual("24 mins left to withdraw all instantly", WithdrawCopy.GetLevelStartHint(_withdraw, DisplayFor(30)));
            _withdraw.AddPlaySeconds(4680);
            Assert.AreEqual("You can now withdraw cash.", WithdrawCopy.GetLevelStartHint(_withdraw, DisplayFor(30)));

            _withdraw.Advance();
            Assert.AreEqual("$1,000 left to withdraw all instantly", WithdrawCopy.GetLevelStartHint(_withdraw, DisplayFor(30)));
            _withdraw.RegisterIdentityProgress(1000);
            Assert.AreEqual("You can now withdraw cash.", WithdrawCopy.GetLevelStartHint(_withdraw, DisplayFor(30)));

            _withdraw.SubmitForReview(1000);
            Assert.AreEqual("Withdrawal in review", WithdrawCopy.GetLevelStartHint(_withdraw, DisplayFor(30)));
        }

        [Test]
        public void ProgressBubbleFollowsStageCopyAndVisibility()
        {
            var level = WithdrawCopy.GetBubbleState(_withdraw, DisplayFor(22));
            Assert.IsTrue(level.Visible);
            Assert.AreEqual("Lv 5/8 · Sub-level 0/2", level.Line1);
            StringAssert.StartsWith("Actual ", level.Line2);

            var levelDone = WithdrawCopy.GetBubbleState(_withdraw, DisplayFor(30));
            Assert.IsTrue(levelDone.Visible);
            Assert.AreEqual("Withdraw Now", levelDone.Line1, "level met shows Withdraw Now");
            Assert.AreEqual(string.Empty, levelDone.Line2);

            _withdraw.NotifyPlayerLevel(8);
            _withdraw.Advance();
            _withdraw.AddPlaySeconds(2160);
            var elig = WithdrawCopy.GetBubbleState(_withdraw, DisplayFor(30));
            Assert.IsTrue(elig.Visible);
            Assert.AreEqual("24 minutes to", elig.Line1);
            Assert.AreEqual("withdraw all", elig.Line2);

            _withdraw.AddPlaySeconds(4680);
            var eligDone = WithdrawCopy.GetBubbleState(_withdraw, DisplayFor(30));
            Assert.AreEqual("Withdraw Now", eligDone.Line1, "time 0 / eligibility met shows Withdraw Now");

            _withdraw.Advance();
            var id = WithdrawCopy.GetBubbleState(_withdraw, DisplayFor(30));
            Assert.AreEqual("$1,000 left to", id.Line1);
            Assert.AreEqual("withdraw all", id.Line2);

            _withdraw.RegisterIdentityProgress(1000);
            var idDone = WithdrawCopy.GetBubbleState(_withdraw, DisplayFor(30));
            Assert.AreEqual("Withdraw Now", idDone.Line1, "identity met shows Withdraw Now");

            _withdraw.SubmitForReview(1000);
            Assert.IsFalse(WithdrawCopy.GetBubbleState(_withdraw, DisplayFor(30)).Visible, "Bubble hidden during Review");
        }

        [Test]
        public void TransitionTextsMatchTheDoc()
        {
            Assert.AreEqual("Earn $1,000 more to verify your identity.", WithdrawCopy.GetIdentityTransitionText(1000));
            Assert.AreEqual("Earn $1,234.50 more to verify your identity.", WithdrawCopy.GetIdentityTransitionText(1234.5));
            Assert.AreEqual("Play online for 60 minutes to unlock early eligibility", WithdrawCopy.GetEligibilityTransitionText(60));
        }

        [Test]
        public void CashFormatting()
        {
            Assert.AreEqual("$1,000", WithdrawCopy.FormatCash(1000));
            Assert.AreEqual("$1,234.50", WithdrawCopy.FormatCash(1234.5));
            Assert.AreEqual("$0", WithdrawCopy.FormatCash(0));
        }
    }
}
