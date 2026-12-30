using System.Reflection;
using JuiceZuneloCash.Core.Items;
using JuiceZuneloCash.Core.Session;
using JuiceZuneloCash.Runtime.Board;
using JuiceZuneloCash.Runtime.Bootstrap;
using JuiceZuneloCash.Runtime.Services;
using JuiceZuneloCash.Runtime.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace JuiceZuneloCash.Tests
{
    [TestFixture]
    public class FeedbackRegressionTests
    {
        private const string GameScreenPrefabPath = "Assets/JuiceZuneloCash/ABResources/UI/GameScreen.prefab";
        private readonly System.Collections.Generic.List<Object> _cleanup = new System.Collections.Generic.List<Object>();

        [TearDown]
        public void TearDown()
        {
            for (int i = _cleanup.Count - 1; i >= 0; i--)
            {
                if (_cleanup[i] != null)
                {
                    Object.DestroyImmediate(_cleanup[i]);
                }
            }
            _cleanup.Clear();
        }

        private GameScreen NewScreen()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(GameScreenPrefabPath);
            Assert.IsNotNull(prefab);
            var go = Object.Instantiate(prefab);
            _cleanup.Add(go);
            var screen = go.GetComponent<GameScreen>();
            Assert.IsNotNull(screen);
            screen.CollectReferences();
            return screen;
        }

        [Test]
        public void ZeroCountItemIconsStayOpaque()
        {
            GameScreen screen = NewScreen();
            GameSession session = TestSessions.Create();
            foreach (ItemType type in ItemTypes.All)
            {
                while (session.Inventory.TryUse(type))
                {
                }
            }

            screen.RefreshItems(session, null);
            FieldInfo field = typeof(GameScreen).GetField("_itemIcons", BindingFlags.Instance | BindingFlags.NonPublic);
            var icons = (UnityEngine.UI.Image[])field.GetValue(screen);
            Assert.Greater(icons.Length, 0);
            foreach (UnityEngine.UI.Image icon in icons)
            {
                if (icon != null)
                {
                    Assert.AreEqual(1f, icon.color.a, 0.0001f, "zero-count item icon must not be dimmed");
                }
            }
        }

        [Test]
        public void NormalToastIsHiddenWhileTargetingHintStillShows()
        {
            GameScreen screen = NewScreen();
            screen.ShowTargetingHint(null);
            screen.Toast("10 cups cleared from the top.");

            var bgField = typeof(GameScreen).GetField("_toastBackground", BindingFlags.Instance | BindingFlags.NonPublic);
            var labelField = typeof(GameScreen).GetField("_toastText", BindingFlags.Instance | BindingFlags.NonPublic);
            var bg = (UnityEngine.UI.Image)bgField.GetValue(screen);
            var label = (UnityEngine.UI.Text)labelField.GetValue(screen);
            Assert.IsNotNull(bg);
            Assert.AreEqual(0f, bg.color.a, 0.0001f, "normal toast must not show background");

            screen.ShowTargetingHint("Tap any item to smash it !");
            Assert.Greater(bg.color.a, 0.99f, "hammer hint should still be visible");
            Assert.AreEqual("Tap any item to smash it !", label.text);

            screen.Toast("something else");
            Assert.AreEqual("Tap any item to smash it !", label.text, "toast must not overwrite targeting hint");

            screen.ShowTargetingHint(null);
            Assert.AreEqual(0f, bg.color.a, 0.0001f);
        }

        [Test]
        public void EmptyItemClickGrantsOneByRewardedAdWithoutOpeningPopup()
        {
            GameSession session = TestSessions.Create();
            GameBoot boot = NewInactiveComponent<GameBoot>(out GameObject bootGo);
            _cleanup.Add(bootGo);
            var ads = new MockAdService { RewardedFailChance = 0f };
            typeof(GameBoot).GetField("_ads", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(boot, ads);

            GameUI ui = NewInactiveComponent<GameUI>(out GameObject uiGo);
            _cleanup.Add(uiGo);
            SetPrivate(ui, "_boot", boot);
            SetPrivate(ui, "_session", session);

            while (session.Inventory.TryUse(ItemType.Hammer))
            {
            }
            Assert.AreEqual(0, session.Inventory.GetCount(ItemType.Hammer));

            ui.OnItemClicked(ItemType.Hammer);
            Assert.AreEqual(1, session.Inventory.GetCount(ItemType.Hammer), "watching ad refills exactly one hammer");
            Assert.AreEqual(1, ads.RewardedShown, "rewarded ad played directly without popup");
            Assert.IsNull(ui.Popups);

            // Ad not completed: no item granted.
            while (session.Inventory.TryUse(ItemType.Hammer))
            {
            }
            ads.RewardedFailChance = 1f;
            ui.OnItemClicked(ItemType.Hammer);
            Assert.AreEqual(0, session.Inventory.GetCount(ItemType.Hammer), "unfinished ad does not grant item");
            Assert.IsNull(ui.Popups);
        }

        [Test]
        public void TargetingTapOnBlankSpotCancelsItemUse()
        {
            var session = TestSessions.Create();
            var boardGo = new GameObject("BlankTapBoard");
            _cleanup.Add(boardGo);
            var board = boardGo.AddComponent<BoardController>();
            board.CupPrefab = AssetDatabase.LoadAssetAtPath<MergeElement>("Assets/JuiceZuneloCash/ABResources/Board/Cup.prefab");
            var camGo = new GameObject("BlankTapCamera");
            camGo.transform.SetParent(boardGo.transform, false);
            _cleanup.Add(camGo);
            Camera cam = camGo.AddComponent<Camera>();
            board.Initialize(session, cam, LoadArt());
            board.ClearBoard();

            Assert.IsTrue(board.BeginTargeting(ItemType.Hammer));
            Assert.AreEqual(ItemType.Hammer, board.TargetingItem);
            typeof(BoardController).GetMethod("HandleTargetingTap", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(board, null);
            Assert.IsNull(board.TargetingItem, "tapping blank area cancels hammer targeting");

            Assert.IsTrue(board.BeginTargeting(ItemType.Upgrade));
            Assert.AreEqual(ItemType.Upgrade, board.TargetingItem);
            typeof(BoardController).GetMethod("HandleTargetingTap", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(board, null);
            Assert.IsNull(board.TargetingItem, "tapping blank area cancels upgrade targeting");
        }

        private static JuiceZuneloCash.Runtime.Art.GameArt LoadArt()
        {
            string[] guids = AssetDatabase.FindAssets("t:GameArt");
            return AssetDatabase.LoadAssetAtPath<JuiceZuneloCash.Runtime.Art.GameArt>(AssetDatabase.GUIDToAssetPath(guids[0]));
        }

        private static T NewInactiveComponent<T>(out GameObject go) where T : Component
        {
            go = new GameObject("TestHost_" + typeof(T).Name);
            go.SetActive(false);
            return go.AddComponent<T>();
        }

        private static void SetPrivate(object target, string fieldName, object value)
        {
            target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
        }

        [Test]
        public void ClearSaveStartsFreshSessionWithoutOldDataWritingBack()
        {
            var config = TestSessions.DefaultConfig();
            GameSession session = TestSessions.Create(out var random, out var clock, out var repository, out var analytics);
            session.Wallet.Credit(800);
            for (int i = 0; i < 30; i++) session.OnMerge(3);
            session.Save();
            Assert.IsNotNull(repository.Data, "old save exists before clearing");

            // Same sequence as GameBoot.ClearSaveAndRestart: delete repo, start fresh session, save clean initial state.
            repository.Delete();
            GameSession fresh = GameSession.Start(config, random, clock, repository, analytics, ignoreSave: true);
            fresh.Save();

            Assert.AreEqual(0d, fresh.Wallet.Balance, 0.0001f, "fresh balance is zero after clear save");
            Assert.AreEqual(1, fresh.Levels.Level, "fresh level is 1 after clear save");
            foreach (ItemType type in ItemTypes.All)
            {
                Assert.AreEqual(config.Items.InitialCount, fresh.Inventory.GetCount(type), "initial items refilled after clear save");
            }

            GameSession reloaded = GameSession.Start(config, random, clock, repository, analytics, ignoreSave: false);
            Assert.AreEqual(0d, reloaded.Wallet.Balance, 0.0001f, "reloaded save stays clean, no old session overwrote it");
            Assert.AreEqual(1, reloaded.Levels.Level);
        }

        [Test]
        public void SettingsPopupHasResetProgressRowControlledByCallback()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/JuiceZuneloCash/ABResources/UI/PopUp/SettingsPopup.prefab");
            Assert.IsNotNull(prefab);
            var go = Object.Instantiate(prefab);
            _cleanup.Add(go);
            var settings = go.GetComponent<JuiceZuneloCash.Runtime.UI.SettingsPopup>();
            Assert.IsNotNull(settings);

            Transform row = settings.transform.Find("Frame/ClearSave");
            Assert.IsNotNull(row, "ClearSave row exists in SettingsPopup prefab");
            Assert.AreEqual("Reset Progress", row.Find("Label").GetComponent<UnityEngine.UI.Text>().text);

            SessionSettings cfg = new SessionSettings();
            settings.Bind(() => cfg, _ => { }, () => { }, () => { }, () => { });
            Assert.IsFalse(row.gameObject.activeSelf, "row hidden when clearSave callback is null");

            settings.Bind(() => cfg, _ => { }, () => { }, () => { }, () => { }, () => { });
            Assert.IsTrue(row.gameObject.activeSelf, "row visible when clearSave callback is provided");
        }
    }
}
