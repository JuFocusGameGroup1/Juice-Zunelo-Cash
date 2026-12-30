using JuiceZuneloCash.Core.Items;
using JuiceZuneloCash.Core.Session;
using JuiceZuneloCash.Core.Withdraw;
using JuiceZuneloCash.Presentation;
using JuiceZuneloCash.Runtime.Services;
using NUnit.Framework;

namespace JuiceZuneloCash.Tests
{
    [TestFixture]
    public class PresentationTests
    {
        private sealed class FakeHudView : IHudView
        {
            public int ApplyCount;
            public HudViewState Last;

            public void ApplyHud(in HudViewState state)
            {
                ApplyCount++;
                Last = state;
            }
        }

        private sealed class FakeBoardControl : IBoardControl
        {
            public ItemType? TargetingItem { get; set; }
            public bool IsBombArmed { get; set; }

            public void SetPaused(bool paused)
            {
            }

            public void CancelTargeting() => TargetingItem = null;
            public bool ArmBomb() { IsBombArmed = true; return true; }
            public void DisarmBomb() { IsBombArmed = false; }
            public bool BeginTargeting(ItemType item) { TargetingItem = item; return true; }
            public void ClearBoard() { }
            public int PerformRevive() => 0;
        }

        [Test]
        public void MapperFormatsCashChainAndItemSlots()
        {
            GameSession session = TestSessions.Create();
            session.Wallet.Credit(123.45);

            HudViewState state = HudSnapshotMapper.Map(session);

            Assert.AreEqual(WithdrawCopy.FormatCash(session.Wallet.Balance), state.CashText);
            Assert.AreEqual(16, state.Chain.Length);
            Assert.IsFalse(state.Chain[7].HasReward);
            Assert.AreEqual(string.Empty, state.Chain[7].RewardText);
            Assert.IsTrue(state.Chain[8].HasReward);
            Assert.AreEqual("$20", state.Chain[8].RewardText);
            Assert.AreEqual("$100", state.Chain[15].RewardText);
            Assert.AreEqual(3, state.Items.Length);
        }

        [Test]
        public void SessionOnMergeRefreshesHudImmediatelyEvenWithoutLevelUp()
        {
            GameSession session = TestSessions.Create();
            // Position in the middle of level 20 (40 merges per level beyond level 10): +1 merge cannot level up.
            session.Levels.SetState(session.Levels.GetMergesForLevel(20) + 3);

            var view = new FakeHudView();
            using (var presenter = new HudStatePresenter(session, view))
            {
                int countBefore = view.ApplyCount;
                int mergesToNextBefore = view.Last.MergesToNextLevel;
                int levelBefore = session.Levels.Level;

                session.OnMerge(5);

                Assert.Greater(view.ApplyCount, countBefore, "session.OnMerge must push HUD snapshot immediately");
                Assert.AreEqual(levelBefore, session.Levels.Level, "precondition: this merge did not level up");
                Assert.AreEqual(levelBefore, view.Last.ActualPlayerLevel);
                Assert.AreEqual(mergesToNextBefore - 1, view.Last.MergesToNextLevel, "snapshot progress must reflect +1 merge");
            }
        }

        [Test]
        public void DisposedPresenterStopsReceivingModelEvents()
        {
            GameSession session = TestSessions.Create();
            var view = new FakeHudView();
            var presenter = new HudStatePresenter(session, view);
            presenter.Dispose();

            int countAfterDispose = view.ApplyCount;
            session.OnMerge(5);
            session.GrantItem(ItemType.Hammer);
            session.Wallet.Credit(50);

            Assert.AreEqual(countAfterDispose, view.ApplyCount, "disposed presenter must not receive further events");
        }

        [Test]
        public void InventoryChangesAutoRefreshHudWithoutManualUiCalls()
        {
            GameSession session = TestSessions.Create();
            while (session.Inventory.TryUse(ItemType.Bomb))
            {
            }

            var view = new FakeHudView();
            using (new HudStatePresenter(session, view))
            {
                view.ApplyCount = 0;
                session.GrantItem(ItemType.Bomb);
                Assert.Greater(view.ApplyCount, 0);
                Assert.IsTrue(view.Last.Items[1].HasCount, "bomb is index 1 in ItemTypes.All");
            }
        }

        [Test]
        public void ItemUseControllerCoversBombTargetingAndAdRefillBranches()
        {
            GameSession session = TestSessions.Create();
            var board = new FakeBoardControl();
            var ads = new MockAdService { RewardedFailChance = 0f };

            // Hammer targeting toggle
            Assert.AreEqual(ItemClickOutcome.StartedTargeting, ItemUseController.HandleClick(session, board, ads, ItemType.Hammer));
            Assert.AreEqual(ItemType.Hammer, board.TargetingItem);
            Assert.AreEqual(ItemClickOutcome.CancelledTargeting, ItemUseController.HandleClick(session, board, ads, ItemType.Hammer));
            Assert.IsNull(board.TargetingItem);

            // Bomb arm / disarm with stock
            Assert.AreEqual(ItemClickOutcome.ArmedBomb, ItemUseController.HandleClick(session, board, ads, ItemType.Bomb));
            Assert.IsTrue(board.IsBombArmed);
            Assert.AreEqual(ItemClickOutcome.DisarmedBomb, ItemUseController.HandleClick(session, board, ads, ItemType.Bomb));
            Assert.IsFalse(board.IsBombArmed);

            // Empty stock: direct rewarded ad grants item without arming/targeting
            while (session.Inventory.TryUse(ItemType.Bomb))
            {
            }
            Assert.AreEqual(ItemClickOutcome.StartedRewardedRefill, ItemUseController.HandleClick(session, board, ads, ItemType.Bomb));
            Assert.AreEqual(1, session.Inventory.GetCount(ItemType.Bomb));
            Assert.IsFalse(board.IsBombArmed);

            // Failed rewarded ad grants nothing
            ads.RewardedFailChance = 1f;
            while (session.Inventory.TryUse(ItemType.Hammer))
            {
            }
            ItemUseController.HandleAddClick(session, ads, ItemType.Hammer);
            Assert.AreEqual(0, session.Inventory.GetCount(ItemType.Hammer));
        }

        [Test]
        public void SettingsCommandsToggleOnlySelectedSwitch()
        {
            GameSession session = TestSessions.Create();
            SessionSettings original = session.Settings;
            SessionSettings after = SettingsCommands.Toggle(original, 0);

            Assert.AreNotEqual(original.Music, after.Music);
            Assert.AreEqual(original.Sound, after.Sound);
            Assert.AreEqual(original.Vibration, after.Vibration);
        }
    }
}
