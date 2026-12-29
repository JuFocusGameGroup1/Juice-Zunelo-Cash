using System;
using System.Collections.Generic;
using JuiceZuneloCash.Core.Ad;
using JuiceZuneloCash.Core.Board;
using JuiceZuneloCash.Core.Configuration;
using JuiceZuneloCash.Core.Economy;
using JuiceZuneloCash.Core.Services;
using NUnit.Framework;

namespace JuiceZuneloCash.Tests
{
    [TestFixture]
    public class ReviveRuleTests
    {
        private ReviveConfig _config;

        [OneTimeSetUp]
        public void SetUp()
        {
            _config = GameConfig.CreateDefault().Revive;
        }

        [Test]
        public void RemovesUpToTenLowTiersStartingFromTheWarningLine()
        {
            var elements = new List<BoardElementInfo>
            {
                new BoardElementInfo(1, 5, 3.0),
                new BoardElementInfo(2, 6, 5.0), // tier 6 is above the limit even though it is the highest
                new BoardElementInfo(3, 1, 4.0),
                new BoardElementInfo(4, 2, 2.0),
                new BoardElementInfo(5, 5, 1.0),
            };

            List<BoardElementInfo> selected = ReviveRule.SelectElementsToRemove(elements, _config);
            CollectionAssert.AreEqual(new[] { 3, 1, 4, 5 }, selected.ConvertAll(e => e.Id), "highest first, 5 级及以下 only");
        }

        [Test]
        public void CapsAtTheConfiguredCount()
        {
            var elements = new List<BoardElementInfo>();
            for (int i = 1; i <= 14; i++)
            {
                elements.Add(new BoardElementInfo(i, 3, i));
            }

            List<BoardElementInfo> selected = ReviveRule.SelectElementsToRemove(elements, _config);
            Assert.AreEqual(10, selected.Count);
            Assert.AreEqual(14, selected[0].Id, "closest to the warning line goes first");
            Assert.AreEqual(5, selected[9].Id);
        }

        [Test]
        public void EqualHeightsFallBackToIdOrder()
        {
            var elements = new List<BoardElementInfo>
            {
                new BoardElementInfo(9, 2, 1.0),
                new BoardElementInfo(4, 2, 1.0),
            };

            List<BoardElementInfo> selected = ReviveRule.SelectElementsToRemove(elements, _config);
            CollectionAssert.AreEqual(new[] { 4, 9 }, selected.ConvertAll(e => e.Id));
        }

        [Test]
        public void EmptyOrHighTierOnlyBoardsRemoveNothing()
        {
            Assert.AreEqual(0, ReviveRule.SelectElementsToRemove(new List<BoardElementInfo>(), _config).Count);
            var onlyHigh = new List<BoardElementInfo> { new BoardElementInfo(1, 9, 1), new BoardElementInfo(2, 16, 2) };
            Assert.AreEqual(0, ReviveRule.SelectElementsToRemove(onlyHigh, _config).Count);
        }
    }

    [TestFixture]
    public class WalletTests
    {
        [Test]
        public void AvailableExcludesCashLockedInReviews()
        {
            var wallet = new Wallet(2);
            Assert.AreEqual(0, wallet.Available);

            wallet.Credit(100);
            Assert.AreEqual(100, wallet.Balance);
            Assert.AreEqual(100, wallet.Available);
            Assert.AreEqual(100, wallet.LifetimeEarned);

            Assert.IsTrue(wallet.TryLock(60));
            Assert.AreEqual(60, wallet.Extracting);
            Assert.AreEqual(40, wallet.Available, "可用金额会扣除提取中的金额");

            Assert.IsFalse(wallet.TryLock(50), "cannot lock more than is available");
            Assert.IsFalse(wallet.TryLock(0));
        }

        [Test]
        public void FailedReviewReleasesTheCash()
        {
            var wallet = new Wallet(2);
            wallet.Credit(100);
            wallet.TryLock(60);
            wallet.Release(60);
            Assert.AreEqual(0, wallet.Extracting);
            Assert.AreEqual(100, wallet.Available);
            Assert.AreEqual(100, wallet.Balance);
        }

        [Test]
        public void SuccessfulReviewTakesTheCashOutOfTheWallet()
        {
            var wallet = new Wallet(2);
            wallet.Credit(100);
            wallet.TryLock(60);
            wallet.ConfirmExtracted(60);
            Assert.AreEqual(0, wallet.Extracting);
            Assert.AreEqual(40, wallet.Balance);
            Assert.AreEqual(40, wallet.Available);
            Assert.AreEqual(100, wallet.LifetimeEarned, "lifetime total keeps the withdrawn cash");
        }

        [Test]
        public void CreditsAreRoundedAndNonPositiveOnesIgnored()
        {
            var wallet = new Wallet(2);
            int changes = 0;
            wallet.Changed += () => changes++;
            wallet.Credit(0);
            wallet.Credit(-5);
            Assert.AreEqual(0, changes);

            wallet.Credit(1.2049);
            wallet.Credit(0.505);
            Assert.AreEqual(1.71, wallet.Balance, 1e-9, "rounded half away from zero on every credit");
            Assert.AreEqual(2, changes);
        }

        [Test]
        public void StateCanBeRestored()
        {
            var wallet = new Wallet(2);
            wallet.SetState(300, 120, 900);
            Assert.AreEqual(300, wallet.Balance);
            Assert.AreEqual(120, wallet.Extracting);
            Assert.AreEqual(180, wallet.Available);
            Assert.AreEqual(900, wallet.LifetimeEarned);
        }
    }

    [TestFixture]
    public class AdPolicyTests
    {
        private AdConfig _config;

        [OneTimeSetUp]
        public void SetUp()
        {
            _config = GameConfig.CreateDefault().Ads;
        }

        [Test]
        public void FirstInterstitialIsAlwaysAllowed()
        {
            var policy = new AdPolicy(_config, new FakeClock());
            Assert.IsTrue(policy.ShouldShowInterstitial());
            Assert.AreEqual(0, policy.CooldownRemainingSeconds, 1e-9);
            Assert.AreEqual(60, policy.CooldownSeconds);
        }

        [Test]
        public void EveryAdRestartsTheCooldown()
        {
            var clock = new FakeClock();
            var policy = new AdPolicy(_config, clock);

            policy.NotifyAdShown(AdType.Rewarded);
            Assert.IsFalse(policy.ShouldShowInterstitial(), "激励视频 also refreshes the interval");
            Assert.AreEqual(60, policy.CooldownRemainingSeconds, 1e-9);

            clock.Advance(TimeSpan.FromSeconds(30));
            Assert.IsFalse(policy.ShouldShowInterstitial());
            Assert.AreEqual(30, policy.CooldownRemainingSeconds, 1e-9);

            clock.Advance(TimeSpan.FromSeconds(31));
            Assert.IsTrue(policy.ShouldShowInterstitial());
            Assert.AreEqual(0, policy.CooldownRemainingSeconds, 1e-9);

            policy.NotifyAdShown(AdType.Interstitial);
            clock.Advance(TimeSpan.FromSeconds(59));
            Assert.IsFalse(policy.ShouldShowInterstitial(), "插屏 restarts the interval again");
            clock.Advance(TimeSpan.FromSeconds(2));
            Assert.IsTrue(policy.ShouldShowInterstitial());
        }

        [Test]
        public void StateCanBeRestored()
        {
            var clock = new FakeClock();
            var policy = new AdPolicy(_config, clock);
            policy.NotifyAdShown(AdType.Interstitial);

            var restored = new AdPolicy(_config, clock);
            restored.SetState(policy.LastAdShownUtcTicks);
            clock.Advance(TimeSpan.FromSeconds(10));
            Assert.AreEqual(50, restored.CooldownRemainingSeconds, 1e-9);
        }
    }
}
