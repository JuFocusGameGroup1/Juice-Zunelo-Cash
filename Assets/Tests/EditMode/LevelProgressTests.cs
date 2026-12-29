using JuiceZuneloCash.Core.Configuration;
using JuiceZuneloCash.Core.Progression;
using NUnit.Framework;

namespace JuiceZuneloCash.Tests
{
    [TestFixture]
    public class LevelProgressTests
    {
        private LevelConfig _config;

        [OneTimeSetUp]
        public void SetUp()
        {
            _config = GameConfig.CreateDefault().Level;
        }

        [Test]
        public void MergeCountsMapToTheDocumentedLevels()
        {
            var progress = new LevelProgress(_config);
            Assert.AreEqual(1, progress.Level);
            Assert.AreEqual(0, progress.MergeCount);

            Assert.AreEqual(1, progress.GetLevelForMerges(4));
            Assert.AreEqual(2, progress.GetLevelForMerges(5));
            Assert.AreEqual(2, progress.GetLevelForMerges(9));
            Assert.AreEqual(3, progress.GetLevelForMerges(10));
            Assert.AreEqual(5, progress.GetLevelForMerges(20));
            Assert.AreEqual(5, progress.GetLevelForMerges(24));
            Assert.AreEqual(7, progress.GetLevelForMerges(25), "levels 6 and 7 share the 25 threshold");
            Assert.AreEqual(7, progress.GetLevelForMerges(29));
            Assert.AreEqual(9, progress.GetLevelForMerges(30), "levels 8 and 9 share the 30 threshold");
            Assert.AreEqual(10, progress.GetLevelForMerges(40));
        }

        [Test]
        public void LevelsContinuePastTheTable()
        {
            var progress = new LevelProgress(_config);
            Assert.AreEqual(80, progress.GetMergesForLevel(11), "40 merges per level beyond 10");
            Assert.AreEqual(120, progress.GetMergesForLevel(12));
            Assert.AreEqual(11, progress.GetLevelForMerges(80));
            Assert.AreEqual(11, progress.GetLevelForMerges(119));
            Assert.AreEqual(12, progress.GetLevelForMerges(120));
            Assert.AreEqual(40, progress.GetLevelForMerges(40 + 30 * 40));
        }

        [Test]
        public void ThresholdsAreExposedPerLevel()
        {
            var progress = new LevelProgress(_config);
            Assert.AreEqual(0, progress.GetMergesForLevel(1));
            Assert.AreEqual(5, progress.GetMergesForLevel(2));
            Assert.AreEqual(25, progress.GetMergesForLevel(6));
            Assert.AreEqual(25, progress.GetMergesForLevel(7));
            Assert.AreEqual(30, progress.GetMergesForLevel(8));
            Assert.AreEqual(40, progress.GetMergesForLevel(10));
            Assert.AreEqual(0, progress.GetMergesForLevel(0));
        }

        [Test]
        public void AddMergesReportsEveryLevelGained()
        {
            var progress = new LevelProgress(_config);
            Assert.AreEqual(0, progress.AddMerges(4).Count, "still level 1");
            Assert.AreEqual(1, progress.Level);

            var gained = progress.AddMerges(1);
            CollectionAssert.AreEqual(new[] { 2 }, gained);
            Assert.AreEqual(2, progress.Level);
            Assert.AreEqual(5, progress.MergeCount);

            progress.AddMerges(19);
            Assert.AreEqual(24, progress.MergeCount);
            Assert.AreEqual(5, progress.Level);

            // 6 and 7 have the same threshold, so one merge grants both.
            CollectionAssert.AreEqual(new[] { 6, 7 }, progress.AddMerges(1));
            Assert.AreEqual(7, progress.Level);

            progress.AddMerges(4);
            CollectionAssert.AreEqual(new[] { 8, 9 }, progress.AddMerges(1));
            Assert.AreEqual(9, progress.Level);

            CollectionAssert.AreEqual(new[] { 10 }, progress.AddMerges(10));
            CollectionAssert.AreEqual(new[] { 11, 12 }, progress.AddMerges(80));
            Assert.AreEqual(12, progress.Level);
        }

        [Test]
        public void ProgressInsideTheLevelDrivesTheBar()
        {
            var progress = new LevelProgress(_config);
            progress.AddMerges(22);
            Assert.AreEqual(5, progress.Level);
            Assert.AreEqual(0.4, progress.ProgressToNextLevel, 1e-9);
            Assert.AreEqual(3, progress.MergesToNextLevel);

            progress.AddMerges(3);
            Assert.AreEqual(7, progress.Level);
            Assert.AreEqual(0, progress.ProgressToNextLevel, 1e-9, "level 7 starts fresh");
            Assert.AreEqual(5, progress.MergesToNextLevel);
        }

        [Test]
        public void LevelChangedFiresOncePerCallWithTheFinalLevel()
        {
            var progress = new LevelProgress(_config);
            var raised = new System.Collections.Generic.List<int>();
            progress.LevelChanged += level => raised.Add(level);

            progress.AddMerges(5);
            progress.AddMerges(5);
            CollectionAssert.AreEqual(new[] { 2, 3 }, raised);

            progress.AddMerges(15); // merges 10 → 25 jumps over levels 4, 5, 6 and 7 at once
            CollectionAssert.AreEqual(new[] { 2, 3, 7 }, raised, "6 and 7 are granted together");
        }

        [Test]
        public void RestoredStateMatchesAFreshRun()
        {
            var fresh = new LevelProgress(_config);
            fresh.AddMerges(37);
            var restored = new LevelProgress(_config, 37);
            Assert.AreEqual(fresh.Level, restored.Level);
            Assert.AreEqual(fresh.MergeCount, restored.MergeCount);
            Assert.AreEqual(fresh.ProgressToNextLevel, restored.ProgressToNextLevel, 1e-9);
        }
    }
}
