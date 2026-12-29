using System;
using JuiceZuneloCash.Core.Configuration;
using JuiceZuneloCash.Core.Economy;
using JuiceZuneloCash.Core.Random;
using NUnit.Framework;

namespace JuiceZuneloCash.Tests
{
    [TestFixture]
    public class RewardCalculatorTests
    {
        private GameConfig _config;
        private FakeRandom _random;
        private RewardCalculator _rewards;

        [OneTimeSetUp]
        public void SetUp()
        {
            _config = GameConfig.CreateDefault();
        }

        [SetUp]
        public void PerTestSetUp()
        {
            _random = new FakeRandom();
            _rewards = new RewardCalculator(_config, _random);
        }

        [Test]
        public void LevelRewardsUseTheDocumentedRanges()
        {
            _random.EnqueueNormal(17);
            Assert.AreEqual(17, _rewards.RollLevelUpAmount(1));
            AssertRange(10, 30, 17, 2, _random.Requests[0]);

            _random.Requests.Clear();
            _rewards.RollLevelUpAmount(3);
            AssertRange(10, 30, 16, 2, _random.Requests[0]);

            _random.Requests.Clear();
            _rewards.RollLevelUpAmount(99);
            AssertRange(10, 30, 16, 2, _random.Requests[0], "3级及以上 covers every higher level");
        }

        [Test]
        public void LevelTwoFallsBackToTheLevelOneRuleWhileBlank()
        {
            _random.EnqueueNormal(20);
            Assert.AreEqual(20, _rewards.RollLevelUpAmount(2));
            AssertRange(10, 30, 17, 2, _random.Requests[0]);
        }

        [Test]
        public void LuckyBonusAndIdentityUseTheirOwnRanges()
        {
            _random.EnqueueNormal(23, 45, 25, 12);
            Assert.AreEqual(23, _rewards.RollLuckyBonusAmount());
            AssertRange(10, 30, 23, 2, _random.Requests[0]);

            Assert.AreEqual(45, _rewards.RollIdentityAmount(0));
            AssertRange(40, 60, 45, 2, _random.Requests[1]);

            Assert.AreEqual(25, _rewards.RollIdentityAmount(0.7));
            AssertRange(15, 40, 25, 2, _random.Requests[2]);

            Assert.AreEqual(12, _rewards.RollIdentityAmount(0.95));
            AssertRange(10, 15, 12, 2, _random.Requests[3]);

            _random.Requests.Clear();
            _rewards.RollIdentityAmount(0.69);
            AssertRange(40, 60, 45, 2, _random.Requests[0], "0～70%");
            _rewards.RollIdentityAmount(0.89);
            AssertRange(15, 40, 25, 2, _random.Requests[1], "70～90%");
            _rewards.RollIdentityAmount(0.9);
            AssertRange(10, 15, 12, 2, _random.Requests[2], "90～100%");
        }

        [Test]
        public void SkippingTheAdPaysOneTenth()
        {
            Assert.AreEqual(1.7, _rewards.GetNoAdAmount(17));
            Assert.AreEqual(2.3, _rewards.GetNoAdAmount(23));
            Assert.AreEqual(4.5, _rewards.GetNoAdAmount(45));
            Assert.AreEqual(1.6, _rewards.GetNoAdAmount(16));
            Assert.AreEqual(0, _rewards.GetNoAdAmount(0));
        }

        [Test]
        public void UnconfiguredLevelsStillNeedSomeRule()
        {
            var broken = GameConfig.CreateDefault();
            broken.Level.RewardRules.Clear();
            var rewards = new RewardCalculator(broken, new FakeRandom());
            Assert.Throws<InvalidOperationException>(() => rewards.RollLevelUpAmount(1));
        }

        [Test]
        public void SystemRandomNormalSamplesStayInsideTheRange()
        {
            var random = new SystemRandom(seed: 12345);
            var range = new NormalRange(10, 30, 17, 2);
            double sum = 0;
            const int samples = 5000;
            for (int i = 0; i < samples; i++)
            {
                int value = random.NextNormalInt(range);
                Assert.GreaterOrEqual(value, 10);
                Assert.LessOrEqual(value, 30);
                sum += value;
            }

            double mean = sum / samples;
            Assert.Greater(mean, 16.7, "mean should sit around 17");
            Assert.Less(mean, 17.3, "mean should sit around 17");

            Assert.AreEqual(5, random.NextNormalInt(new NormalRange(5, 5, 5, 2)), "zero-width range");
            Assert.AreEqual(7, random.NextNormalInt(new NormalRange(0, 10, 7, 0)), "zero deviation");
        }

        [Test]
        public void WeightedPicksRespectZeroWeights()
        {
            var random = new SystemRandom(seed: 7);
            var onlyFirst = new double[] { 1, 0, 0 };
            var onlyThird = new double[] { 0, 0, 1 };
            for (int i = 0; i < 200; i++)
            {
                Assert.AreEqual(0, random.PickWeightedIndex(onlyFirst));
                Assert.AreEqual(2, random.PickWeightedIndex(onlyThird));
            }

            int second = 0;
            for (int i = 0; i < 2000; i++)
            {
                int index = random.PickWeightedIndex(new double[] { 1, 100, 1 });
                if (index == 1)
                {
                    second++;
                }
            }

            Assert.Greater(second, 1900, "weight 100 out of 102 should win nearly always");

            Assert.AreEqual(-1, random.PickWeightedIndex(new double[0]), "empty list");
            int fallback = random.PickWeightedIndex(new double[] { 0, 0 });
            Assert.IsTrue(fallback == 0 || fallback == 1, "all-zero weights fall back to uniform");
        }

        [Test]
        public void SameSeedReplaysTheSameSequence()
        {
            var a = new SystemRandom(99);
            var b = new SystemRandom(99);
            for (int i = 0; i < 50; i++)
            {
                Assert.AreEqual(a.NextInt(1, 100), b.NextInt(1, 100));
            }
        }

        private static void AssertRange(int min, int max, double mean, double stdDev, NormalRange range, string message = "")
        {
            Assert.AreEqual(min, range.Min, message);
            Assert.AreEqual(max, range.Max, message);
            Assert.AreEqual(mean, range.Mean, message);
            Assert.AreEqual(stdDev, range.StdDev, message);
        }
    }
}
