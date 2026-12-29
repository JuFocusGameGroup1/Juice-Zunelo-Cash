using JuiceZuneloCash.Core.Configuration;
using JuiceZuneloCash.Core.Dispenser;
using JuiceZuneloCash.Core.Items;
using JuiceZuneloCash.Core.Progression;
using JuiceZuneloCash.Core.Random;
using NUnit.Framework;

namespace JuiceZuneloCash.Tests
{
    [TestFixture]
    public class LuckyBonusTrackerTests
    {
        private LuckyBonusConfig _config;

        [OneTimeSetUp]
        public void SetUp()
        {
            _config = GameConfig.CreateDefault().LuckyBonus;
        }

        [Test]
        public void FirstBonusFiresAtLevelSix()
        {
            var tracker = new LuckyBonusTracker(_config);
            for (int i = 0; i < 20; i++)
            {
                Assert.IsFalse(tracker.RegisterMerge(5), "no bonus before level 6");
            }

            Assert.IsFalse(tracker.HasTriggered);
            Assert.AreEqual(-1, tracker.MergesToNextTrigger, "unknown before the first bonus");

            Assert.IsTrue(tracker.RegisterMerge(6), "level 6 triggers the first bonus");
            Assert.IsTrue(tracker.HasTriggered);
            Assert.AreEqual(0, tracker.MergesSinceLastTrigger);
            Assert.AreEqual(15, tracker.MergesToNextTrigger);
        }

        [Test]
        public void AfterwardsEveryFifteenMergesTriggerABonus()
        {
            var tracker = new LuckyBonusTracker(_config);
            tracker.RegisterMerge(6);

            for (int round = 0; round < 3; round++)
            {
                for (int i = 1; i < 15; i++)
                {
                    Assert.IsFalse(tracker.RegisterMerge(7));
                    Assert.AreEqual(15 - i, tracker.MergesToNextTrigger);
                }

                Assert.IsTrue(tracker.RegisterMerge(7), "15th merge");
                Assert.AreEqual(0, tracker.MergesSinceLastTrigger);
            }
        }

        [Test]
        public void CounterSpansLevelsByDefault()
        {
            var tracker = new LuckyBonusTracker(_config);
            tracker.RegisterMerge(6);
            for (int i = 0; i < 10; i++)
            {
                tracker.RegisterMerge(7);
            }

            tracker.RegisterLevelUp();
            Assert.AreEqual(10, tracker.MergesSinceLastTrigger, "level-ups do not reset the counter by default");
        }

        [Test]
        public void CounterCanBeResetOnLevelUp()
        {
            var config = new LuckyBonusConfig
            {
                FirstTriggerLevel = _config.FirstTriggerLevel,
                IntervalMerges = _config.IntervalMerges,
                ResetCounterOnLevelUp = true,
            };
            var tracker = new LuckyBonusTracker(config);
            tracker.RegisterMerge(6);
            for (int i = 0; i < 10; i++)
            {
                tracker.RegisterMerge(7);
            }

            tracker.RegisterLevelUp();
            Assert.AreEqual(0, tracker.MergesSinceLastTrigger);
        }
    }

    [TestFixture]
    public class ElementDispenserTests
    {
        private DispenserConfig _config;

        [OneTimeSetUp]
        public void SetUp()
        {
            _config = GameConfig.CreateDefault().Dispenser;
        }

        [Test]
        public void ScenarioWeightsFollowTheBoard()
        {
            var random = new FakeRandom();
            var dispenser = new ElementDispenser(_config, random);
            random.EnqueuePicks(0, 1); // tier 1 then tier 2, so the anti-streak rule stays out of the way

            dispenser.Refill(boardHasHighTier: false);
            CollectionAssert.AreEqual(new double[] { 30, 25, 25, 20 }, random.LastWeights);

            dispenser.Pop(boardHasHighTier: true);
            CollectionAssert.AreEqual(new double[] { 20, 25, 25, 30 }, random.LastWeights);
        }

        [Test]
        public void PreviewIsHonouredWhenPopping()
        {
            var random = new FakeRandom();
            var dispenser = new ElementDispenser(_config, random);
            random.EnqueuePicks(2, 0, 1, 2);

            dispenser.Refill(false);
            Assert.AreEqual(3, dispenser.CurrentTier);
            Assert.AreEqual(1, dispenser.NextTier, "下次发放元素预览");

            Assert.AreEqual(3, dispenser.Pop(false), "the previewed element becomes current");
            Assert.AreEqual(1, dispenser.CurrentTier);
            Assert.AreEqual(2, dispenser.NextTier, "a fresh preview is rolled");
        }

        [Test]
        public void ThirdIdenticalRollIsExcluded()
        {
            var random = new FakeRandom();
            var dispenser = new ElementDispenser(_config, random);
            random.EnqueuePicks(0, 0);

            dispenser.Refill(false);
            Assert.AreEqual(1, dispenser.CurrentTier);
            Assert.AreEqual(1, dispenser.NextTier);

            random.EnqueuePicks(1);
            dispenser.Pop(false);
            CollectionAssert.AreEqual(new double[] { 0, 25, 25, 20 }, random.LastWeights, "tier 1 is excluded after two in a row");
            Assert.AreEqual(2, dispenser.NextTier);
        }

        [Test]
        public void StreakIsBrokenByADifferentTier()
        {
            var random = new FakeRandom();
            var dispenser = new ElementDispenser(_config, random);
            random.EnqueuePicks(0, 1, 1);

            dispenser.Refill(false);
            dispenser.Pop(false);
            CollectionAssert.AreEqual(new double[] { 30, 25, 25, 20 }, random.LastWeights, "1 then 2 is not a streak");

            random.EnqueuePicks(1);
            dispenser.Pop(false);
            CollectionAssert.AreEqual(new double[] { 30, 0, 25, 20 }, random.LastWeights, "2 then 2 excludes tier 2");
        }

        [Test]
        public void RandomSequenceNeverContainsThreeIdenticalTiers()
        {
            var random = new SystemRandom(2026);
            var dispenser = new ElementDispenser(_config, random);
            dispenser.Refill(false);
            int previous = 0, beforePrevious = 0;
            for (int i = 0; i < 5000; i++)
            {
                bool highTier = i % 50 < 10;
                int tier = dispenser.Pop(highTier);
                Assert.GreaterOrEqual(tier, 1);
                Assert.LessOrEqual(tier, 4);
                Assert.IsFalse(tier == previous && previous == beforePrevious, "three in a row at roll " + i);
                beforePrevious = previous;
                previous = tier;
            }
        }

        [Test]
        public void ResetClearsQueueAndStreak()
        {
            var random = new FakeRandom();
            var dispenser = new ElementDispenser(_config, random);
            random.EnqueuePicks(0, 0);
            dispenser.Refill(false);

            dispenser.Reset();
            Assert.AreEqual(0, dispenser.CurrentTier);
            Assert.AreEqual(0, dispenser.NextTier);

            dispenser.Refill(false);
            CollectionAssert.AreEqual(new double[] { 30, 25, 25, 20 }, random.LastWeights, "no exclusion after a reset");
        }

        [Test]
        public void StateSurvivesARoundTrip()
        {
            var random = new FakeRandom();
            var dispenser = new ElementDispenser(_config, random);
            random.EnqueuePicks(0, 0);
            dispenser.Refill(false);
            dispenser.SetState(dispenser.GetQueue(), dispenser.GetRecentTiers());

            Assert.AreEqual(1, dispenser.CurrentTier);
            Assert.AreEqual(1, dispenser.NextTier);
            dispenser.Pop(false);
            CollectionAssert.AreEqual(new double[] { 0, 25, 25, 20 }, random.LastWeights, "recent rolls restored too");
        }
    }

    [TestFixture]
    public class MergeChainAndInventoryTests
    {
        private GameConfig _config;

        [OneTimeSetUp]
        public void SetUp()
        {
            _config = GameConfig.CreateDefault();
        }

        [Test]
        public void FirstFourTiersStartUnlocked()
        {
            var chain = new MergeChainState(_config.Merge);
            for (int tier = 1; tier <= 16; tier++)
            {
                Assert.AreEqual(tier <= 4, chain.IsUnlocked(tier), "tier " + tier);
            }

            Assert.IsFalse(chain.IsUnlocked(0));
            Assert.IsFalse(chain.IsUnlocked(17));
        }

        [Test]
        public void MergingUnlocksTheCreatedTierOnce()
        {
            var chain = new MergeChainState(_config.Merge);
            var unlocked = new System.Collections.Generic.List<int>();
            chain.TierUnlocked += unlocked.Add;

            Assert.IsTrue(chain.Unlock(5));
            Assert.IsTrue(chain.IsUnlocked(5));
            Assert.IsFalse(chain.Unlock(5), "already unlocked");
            Assert.IsFalse(chain.Unlock(4), "unlocked from the start");
            Assert.IsFalse(chain.Unlock(17), "out of range");
            CollectionAssert.AreEqual(new[] { 5 }, unlocked);
        }

        [Test]
        public void InventoryStartsWithTwoOfEachItem()
        {
            var inventory = new Inventory(_config.Items);
            foreach (ItemType type in ItemTypes.All)
            {
                Assert.AreEqual(2, inventory.GetCount(type));
                Assert.IsTrue(inventory.TryUse(type));
                Assert.IsTrue(inventory.TryUse(type));
                Assert.AreEqual(0, inventory.GetCount(type));
                Assert.IsFalse(inventory.TryUse(type), "用完后 cannot be used");
                Assert.IsFalse(inventory.HasAny(type));
            }
        }

        [Test]
        public void RewardedVideoGrantsOneItem()
        {
            var inventory = new Inventory(_config.Items);
            inventory.TryUse(ItemType.Bomb);
            inventory.TryUse(ItemType.Bomb);
            inventory.Add(ItemType.Bomb, _config.Items.RefillPerAd);
            Assert.AreEqual(1, inventory.GetCount(ItemType.Bomb));
            Assert.AreEqual(2, inventory.GetCount(ItemType.Hammer), "other items untouched");
            inventory.Add(ItemType.Bomb, 0);
            Assert.AreEqual(1, inventory.GetCount(ItemType.Bomb));
        }

        [Test]
        public void ResetRestoresTheInitialStock()
        {
            var inventory = new Inventory(_config.Items);
            inventory.TryUse(ItemType.Upgrade);
            inventory.Reset();
            Assert.AreEqual(2, inventory.GetCount(ItemType.Upgrade));
        }
    }
}
