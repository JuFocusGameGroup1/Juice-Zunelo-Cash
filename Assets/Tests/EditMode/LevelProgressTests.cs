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

            // Per-level costs 0,5,10,15,20,25,25,30,30,40 sum to cumulative 0,5,15,30,50,75,100,130,160,200.
            Assert.AreEqual(1, progress.GetLevelForMerges(4));
            Assert.AreEqual(2, progress.GetLevelForMerges(5));
            Assert.AreEqual(2, progress.GetLevelForMerges(14));
            Assert.AreEqual(3, progress.GetLevelForMerges(15));
            Assert.AreEqual(4, progress.GetLevelForMerges(30));
            Assert.AreEqual(5, progress.GetLevelForMerges(50));
            Assert.AreEqual(5, progress.GetLevelForMerges(74));
            Assert.AreEqual(6, progress.GetLevelForMerges(75));
            Assert.AreEqual(7, progress.GetLevelForMerges(100));
            Assert.AreEqual(7, progress.GetLevelForMerges(129));
            Assert.AreEqual(8, progress.GetLevelForMerges(130));
            Assert.AreEqual(9, progress.GetLevelForMerges(160));
            Assert.AreEqual(10, progress.GetLevelForMerges(200));
        }

        [Test]
        public void LevelsContinuePastTheTable()
        {
            var progress = new LevelProgress(_config);
            Assert.AreEqual(200, progress.GetMergesForLevel(10));
            Assert.AreEqual(240, progress.GetMergesForLevel(11), "40 merges per level from 10 onwards");
            Assert.AreEqual(280, progress.GetMergesForLevel(12));
            Assert.AreEqual(11, progress.GetLevelForMerges(240));
            Assert.AreEqual(11, progress.GetLevelForMerges(279));
            Assert.AreEqual(12, progress.GetLevelForMerges(280));
            Assert.AreEqual(40, progress.GetLevelForMerges(200 + 30 * 40));
        }

        [Test]
        public void CumulativeThresholdsAreExposedPerLevel()
        {
            var progress = new LevelProgress(_config);
            Assert.AreEqual(0, progress.GetMergesForLevel(1));
            Assert.AreEqual(5, progress.GetMergesForLevel(2));
            Assert.AreEqual(75, progress.GetMergesForLevel(6));
            Assert.AreEqual(100, progress.GetMergesForLevel(7));
            Assert.AreEqual(130, progress.GetMergesForLevel(8));
            Assert.AreEqual(200, progress.GetMergesForLevel(10));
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

            progress.AddMerges(69);
            Assert.AreEqual(74, progress.MergeCount);
            Assert.AreEqual(5, progress.Level);

            CollectionAssert.AreEqual(new[] { 6 }, progress.AddMerges(1));
            Assert.AreEqual(75, progress.MergeCount);
            Assert.AreEqual(6, progress.Level);

            CollectionAssert.AreEqual(new[] { 7, 8, 9 }, progress.AddMerges(85), "one batch call from 75 to 160 crosses levels 7, 8 and 9");
            Assert.AreEqual(9, progress.Level);

            CollectionAssert.AreEqual(new[] { 10, 11 }, progress.AddMerges(80), "160 → 240 crosses levels 10 and 11");
            Assert.AreEqual(11, progress.Level);
        }

        [Test]
        public void ProgressInsideTheLevelDrivesTheBar()
        {
            var progress = new LevelProgress(_config);
            progress.AddMerges(60); // level 5 spans 50..75, so 10 of 25 merges done
            Assert.AreEqual(5, progress.Level);
            Assert.AreEqual(0.4, progress.ProgressToNextLevel, 1e-9);
            Assert.AreEqual(15, progress.MergesToNextLevel);

            progress.AddMerges(15); // reaches 75 (level 6)
            Assert.AreEqual(6, progress.Level);
            Assert.AreEqual(0, progress.ProgressToNextLevel, 1e-9, "level 6 starts fresh");
            Assert.AreEqual(25, progress.MergesToNextLevel);
        }

        [Test]
        public void LevelChangedFiresOncePerCallWithTheFinalLevel()
        {
            var progress = new LevelProgress(_config);
            var raised = new System.Collections.Generic.List<int>();
            progress.LevelChanged += level => raised.Add(level);

            progress.AddMerges(5);
            progress.AddMerges(10); // merges 5 → 15 reaches level 3
            CollectionAssert.AreEqual(new[] { 2, 3 }, raised);

            progress.AddMerges(60); // merges 15 → 75 reaches level 6 in one call
            CollectionAssert.AreEqual(new[] { 2, 3, 6 }, raised);
        }

        [Test]
        public void RestoredStateMatchesAFreshRun()
        {
            var fresh = new LevelProgress(_config);
            fresh.AddMerges(137);
            var restored = new LevelProgress(_config, 137);
            Assert.AreEqual(fresh.Level, restored.Level);
            Assert.AreEqual(fresh.MergeCount, restored.MergeCount);
            Assert.AreEqual(fresh.ProgressToNextLevel, restored.ProgressToNextLevel, 1e-9);
        }
    }
}
