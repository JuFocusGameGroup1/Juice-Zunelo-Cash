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

        private static LevelProgress LevelsAtActual(int actualLevel)
        {
            var levels = new LevelProgress(GameConfig.CreateDefault().Level);
            levels.SetState(TestSessions.MergesForLevel(actualLevel));
            return levels;
        }

        private LevelDisplayInfo DisplayFirst(int actualLevel, out WithdrawController withdraw)
        {
            withdraw = new WithdrawController(_config.Withdraw, new FakeClock());
            withdraw.NotifyPlayerLevel(actualLevel);
            return LevelDisplayMapper.Compute(_config.Withdraw, withdraw, LevelsAtActual(actualLevel));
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
        }

        [Test]
        public void ActualLevelIsTheRunningSumOfSubLevels_SubsequentTable()
        {
            var table = _config.Withdraw.LevelRequirement.SubsequentWithdrawalTable;
            Assert.AreEqual(145, table[table.Count - 1].ActualLevel, 1e-9);
            Assert.AreEqual(145, LevelDisplayMapper.GetCumulativeActual(table, table.Count), 1e-9);
        }

        [Test]
        public void HudSnapshotUsesActualLevelForLevelBarAndMappedLevelForBadge()
        {
            var session = TestSessions.Create();
            session.OnMerge(5);
            TestSessions.MergeUpTo(session, 90); // 实际 6 级 (75~100)，进度 15/25 = 0.6

            JuiceZuneloCash.Presentation.HudViewState state = JuiceZuneloCash.Presentation.HudSnapshotMapper.Map(session);
            Assert.AreEqual("Level 6", state.LevelText, "LevelBar 遵从第3条显示实际等级");
            Assert.AreEqual(0.6f, state.LevelBarFill, 1e-6f, "LevelBar 进度条走实际等级到下一级的进度");
            Assert.AreEqual("5", state.BadgeLevelText, "LevelBadge 遵从 8.1 显示表1换算后的大等级");
            Assert.AreEqual("8", state.BadgeTargetText);
            Assert.AreEqual("2/2", state.LittleText, "LittleText 对齐解环当前小关步数 (已完成1/2 → 当前第2关 2/2)");
            Assert.IsTrue(state.ShowLittleProgress);

            var fresh = TestSessions.Create();
            JuiceZuneloCash.Presentation.HudViewState init = JuiceZuneloCash.Presentation.HudSnapshotMapper.Map(fresh);
            Assert.IsFalse(init.ShowLittleProgress, "小等级要求为 1 时不显示 LittleText 气泡");
        }

        [Test]
        public void TableOneMapsActualLevelToBigLevelAndSubProgress()
        {
            LevelDisplayInfo d1 = DisplayFirst(1, out _);
            Assert.AreEqual(1, d1.Level);
            Assert.AreEqual(0, d1.SubLevelIndex);
            Assert.AreEqual(1, d1.SubLevelCount);
            Assert.AreEqual(8, d1.TargetLevel);
            Assert.AreEqual(30, d1.TargetActualLevel, 1e-9);
            Assert.AreEqual(8, d1.LevelsLeft);
            Assert.IsFalse(d1.IsTargetReached);

            LevelDisplayInfo d5 = DisplayFirst(5, out _);
            Assert.AreEqual(5, d5.Level);
            Assert.AreEqual(0, d5.SubLevelIndex);
            Assert.AreEqual(2, d5.SubLevelCount);

            LevelDisplayInfo d6 = DisplayFirst(6, out _);
            Assert.AreEqual(6, d6.ActualPlayerLevel);
            Assert.AreEqual(5, d6.Level, "用户实际 6 级显示 5 级");
            Assert.AreEqual(1, d6.SubLevelIndex, "小进度 1 级");
            Assert.AreEqual(2, d6.SubLevelCount, "小进度 1/2");
            Assert.AreEqual(0.5, d6.BigLevelProgress, 1e-9);

            // 实际 6 级升到一半 (6→7 需 25 次合成，再走 15 次 = 60%): 小进度内部进度 0.6，大等级整体进度 (1+0.6)/2 = 0.8
            var levels = LevelsAtActual(6);
            levels.AddMerges(15);
            var w = new WithdrawController(_config.Withdraw, new FakeClock());
            w.NotifyPlayerLevel(levels.Level);
            LevelDisplayInfo mid = LevelDisplayMapper.Compute(_config.Withdraw, w, levels);
            Assert.AreEqual(5, mid.Level);
            Assert.AreEqual(1, mid.SubLevelIndex);
            Assert.AreEqual(0.6, mid.SubLevelFill, 1e-9);
            Assert.AreEqual(0.8, mid.BigLevelProgress, 1e-9);

            LevelDisplayInfo d7 = DisplayFirst(7, out _);
            Assert.AreEqual(6, d7.Level);
            Assert.AreEqual(0, d7.SubLevelIndex);
            Assert.AreEqual(4, d7.SubLevelCount);
        }

        [Test]
        public void TableOneCompletesAtActualLevelThirty()
        {
            LevelDisplayInfo at8 = DisplayFirst(8, out _);
            Assert.AreEqual(6, at8.Level, "实际 8 级在表1只换算到显示 6 级");
            Assert.IsFalse(at8.IsTargetReached);

            LevelDisplayInfo at29 = DisplayFirst(29, out _);
            Assert.AreEqual(8, at29.Level, "表1最后一档显示大等级封顶在 8，不滑落也不乱跳");
            Assert.IsFalse(at29.IsTargetReached);
            Assert.AreEqual(1, at29.LevelsLeft);

            LevelDisplayInfo at30 = DisplayFirst(30, out _);
            Assert.AreEqual(8, at30.Level);
            Assert.IsTrue(at30.IsTargetReached);
            Assert.AreEqual(1, at30.BigLevelProgress, 1e-9);
            Assert.AreEqual(0, at30.LevelsLeft);
        }

        [Test]
        public void TableTwoAccumulatesFromCurrentBigLevelAndRequires145MoreActualLevels()
        {
            var w = new WithdrawController(_config.Withdraw, new FakeClock());
            w.NotifyPlayerLevel(30);
            w.Advance();
            w.AddPlaySeconds(w.RequiredRealSeconds);
            w.Advance();
            w.RegisterIdentityProgress(1000);
            w.SubmitForReview(100);

            Assert.IsFalse(w.IsFirstWithdrawal);
            Assert.AreEqual(30, w.LevelStageStartActualLevel);
            Assert.AreEqual(8, w.LevelStageStartBigLevel);
            Assert.AreEqual(48, w.TargetLevel);

            LevelDisplayInfo AtActual(int actual)
            {
                var levels = LevelsAtActual(actual);
                w.NotifyPlayerLevel(actual);
                return LevelDisplayMapper.Compute(_config.Withdraw, w, levels);
            }

            LevelDisplayInfo start = AtActual(30);
            Assert.AreEqual(8, start.Level, "切到表2时从当前大等级 8 继续，不掉回 1 也不跳成 19");
            Assert.AreEqual(48, start.TargetLevel);
            Assert.AreEqual(40, start.LevelsLeft);
            Assert.AreEqual(1, start.SubLevelCount, "表2第1行小等级要求为 1");

            LevelDisplayInfo after5 = AtActual(35); // 本轮升了 5 级，走完表2前 5 行
            Assert.AreEqual(13, after5.Level);
            Assert.AreEqual(35, after5.LevelsLeft);

            LevelDisplayInfo at10 = AtActual(40); // 表2第11行（小等级 2，区间 [10,12)）
            Assert.AreEqual(18, at10.Level);
            Assert.AreEqual(2, at10.SubLevelCount);
            Assert.AreEqual(0, at10.SubLevelIndex);

            LevelDisplayInfo at11 = AtActual(41); // 走完第 1 个小进度
            Assert.AreEqual(18, at11.Level);
            Assert.AreEqual(1, at11.SubLevelIndex);

            LevelDisplayInfo at144 = AtActual(174); // 再升 144 级仍未走满 145
            Assert.IsFalse(at144.IsTargetReached);
            Assert.AreEqual(47, at144.Level);
            Assert.AreEqual(1, at144.LevelsLeft);

            LevelDisplayInfo at145 = AtActual(175); // 再升满 145 级走满表2
            Assert.IsTrue(at145.IsTargetReached);
            Assert.AreEqual(48, at145.Level);
            Assert.AreEqual(0, at145.LevelsLeft);

            // 再走一轮表2：大等级继续从 48 累加到 88，本轮基准变成当前实际等级。
            w.Advance();
            w.AddPlaySeconds(w.RequiredRealSeconds);
            w.Advance();
            w.RegisterIdentityProgress(1000);
            w.SubmitForReview(100);
            Assert.AreEqual(48, w.LevelStageStartBigLevel);
            Assert.AreEqual(88, w.TargetLevel);
            Assert.AreEqual(175, w.LevelStageStartActualLevel);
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

        private LevelDisplayInfo DisplayForActual(int actualLevel)
        {
            var levels = new LevelProgress(_config.Level);
            levels.SetState(TestSessions.MergesForLevel(actualLevel));
            _withdraw.NotifyPlayerLevel(levels.Level);
            return LevelDisplayMapper.Compute(_config.Withdraw, _withdraw, levels);
        }

        private void AdvancePastLevelStage()
        {
            _withdraw.NotifyPlayerLevel(30);
            _withdraw.Advance();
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
                "Lv 5/8 · Sub-level 1/2",
                WithdrawCopy.GetWithdrawButtonText(_withdraw, DisplayForActual(6), 0));
        }

        [Test]
        public void EveryFinishedStageShowsWithdrawNow()
        {
            LevelDisplayInfo met = DisplayForActual(30);
            Assert.AreEqual("Withdraw Now", WithdrawCopy.GetWithdrawButtonText(_withdraw, met, 0), "表1 完成 (实际30级)");

            _withdraw.Advance();
            _withdraw.AddPlaySeconds(2160);
            Assert.AreEqual("24 min to withdraw all", WithdrawCopy.GetWithdrawButtonText(_withdraw, met, 0));
            _withdraw.AddPlaySeconds(4680);
            Assert.AreEqual("Withdraw Now", WithdrawCopy.GetWithdrawButtonText(_withdraw, met, 0), "time met");

            _withdraw.Advance();
            Assert.AreEqual("$1,000 left to withdraw all", WithdrawCopy.GetWithdrawButtonText(_withdraw, met, 0));
            _withdraw.RegisterIdentityProgress(449.5);
            Assert.AreEqual("$550.50 left to withdraw all", WithdrawCopy.GetWithdrawButtonText(_withdraw, met, 0));
            _withdraw.RegisterIdentityProgress(1000);
            Assert.AreEqual("Withdraw Now", WithdrawCopy.GetWithdrawButtonText(_withdraw, met, 0), "identity met");

            _withdraw.SubmitForReview(1000);
            Assert.AreEqual("Lv 8/48 · Sub-level 0/1", WithdrawCopy.GetWithdrawButtonText(_withdraw, DisplayForActual(30), 0), "提交后回到新一轮表2等级要求");
        }

        [Test]
        public void LevelStartHintFollowsTheStage()
        {
            LevelDisplayInfo level5 = DisplayForActual(5);
            Assert.AreEqual("Level 4", WithdrawCopy.GetLevelStartHintTarget(_withdraw, level5));
            Assert.IsFalse(WithdrawCopy.IsLevelStartHintReady(_withdraw));
            Assert.AreEqual("Level 4 left to withdraw all instantly", WithdrawCopy.GetLevelStartHint(_withdraw, level5));
            Assert.AreEqual("Level 2", WithdrawCopy.GetLevelStartHintTarget(_withdraw, DisplayForActual(11)));
            Assert.AreEqual("Level 8", WithdrawCopy.GetLevelStartHintTarget(_withdraw, DisplayForActual(1)), "Lv1 未走完任何大等级，显示全部 8 个未完成大等级");

            _withdraw.NotifyPlayerLevel(30);
            Assert.IsTrue(WithdrawCopy.IsLevelStartHintReady(_withdraw));
            Assert.AreEqual(string.Empty, WithdrawCopy.GetLevelStartHintTarget(_withdraw, DisplayForActual(30)));
            Assert.AreEqual("You can now withdraw cash.", WithdrawCopy.GetLevelStartHint(_withdraw, DisplayForActual(30)));

            AdvancePastLevelStage();
            _withdraw.AddPlaySeconds(2160);
            Assert.AreEqual("24 minutes", WithdrawCopy.GetLevelStartHintTarget(_withdraw, DisplayForActual(30)));
            Assert.AreEqual("24 minutes left to withdraw all instantly", WithdrawCopy.GetLevelStartHint(_withdraw, DisplayForActual(30)));
            _withdraw.AddPlaySeconds(4680);
            Assert.AreEqual("You can now withdraw cash.", WithdrawCopy.GetLevelStartHint(_withdraw, DisplayForActual(30)));

            _withdraw.Advance();
            Assert.AreEqual("$1,000", WithdrawCopy.GetLevelStartHintTarget(_withdraw, DisplayForActual(30)));
            Assert.AreEqual("$1,000 left to withdraw all instantly", WithdrawCopy.GetLevelStartHint(_withdraw, DisplayForActual(30)));
            _withdraw.RegisterIdentityProgress(1000);
            Assert.AreEqual("You can now withdraw cash.", WithdrawCopy.GetLevelStartHint(_withdraw, DisplayForActual(30)));
        }

        [Test]
        public void SubmitForReviewReturnsMainLineToNextCycleRequirement()
        {
            _withdraw.NotifyPlayerLevel(30);
            _withdraw.Advance();
            _withdraw.AddPlaySeconds(_withdraw.RequiredRealSeconds);
            _withdraw.Advance();
            _withdraw.RegisterIdentityProgress(1000);
            ReviewEntry entry = _withdraw.SubmitForReview(100);

            Assert.IsNotNull(entry, "满足身份金额后提交审核成功");
            Assert.AreEqual(WithdrawStage.LevelRequirement, _withdraw.Stage, "主线立即进入下一轮表2等级要求，7天审核独立倒计时");
            Assert.IsFalse(WithdrawCopy.IsLevelStartHintReady(_withdraw));
            Assert.IsFalse(string.IsNullOrEmpty(WithdrawCopy.GetLevelStartHintTarget(_withdraw, DisplayForActual(30))));
        }

        [Test]
        public void ProgressBubbleOnlyShowsWithdrawNowWhenReady()
        {
            var session = TestSessions.Create();
            var initial = JuiceZuneloCash.Presentation.HudSnapshotMapper.Map(session);
            Assert.IsFalse(initial.BubbleState.Visible);
            Assert.AreEqual(string.Empty, initial.BubbleState.Line1);

            TestSessions.MergeUpTo(session, 1000);
            var ready = JuiceZuneloCash.Presentation.HudSnapshotMapper.Map(session);
            Assert.IsTrue(ready.BubbleState.Visible);
            Assert.AreEqual("Withdraw Now", ready.BubbleState.Line1);
            Assert.AreEqual(string.Empty, ready.BubbleState.Line2);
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
