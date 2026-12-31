using System.Collections.Generic;
using System.Reflection;
using JuiceZuneloCash.Core.Withdraw;
using JuiceZuneloCash.Runtime.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace JuiceZuneloCash.Tests
{
    [TestFixture]
    public class CashFlyEffectTests
    {
        private readonly List<GameObject> _cleanup = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _cleanup)
            {
                if (go != null) Object.DestroyImmediate(go);
            }
            _cleanup.Clear();
        }

        [Test]
        public void MergeRewardHoldsBalanceDuringFlightThenUpdatesAndShowsGainLabel()
        {
            double balance = 100d;
            var setup = CreateEffect(() => balance);

            balance += 10d;
            setup.Effect.Play(10d, new Vector2(20f, 420f), false);

            Assert.AreEqual("$100", setup.Screen.CashLabel.text, "Casual 飞行途中顶部余额保持原值不动");
            Assert.IsTrue(setup.Screen.CashLabelLocked);
            Assert.AreEqual(1, setup.Effect.ActiveFlightCount);

            float t0 = Time.unscaledTime;
            MethodInfo tickFlights = GetMethod("TickFlights");
            MethodInfo tickLabel = GetMethod("TickAddLabel");

            // 第一段散开未完成时，本次 $10 按 $2/张拆成 5 张同时起飞
            tickFlights.Invoke(setup.Effect, new object[] { t0 + 0.1f });
            int activeEarly = CountActiveNotes(setup.Effect.transform);
            Assert.AreEqual(5, activeEarly, "$10 按 $2/张拆成 5 张同时起飞");

            foreach (Transform child in setup.Effect.transform)
            {
                if (!child.gameObject.activeSelf) continue;
                Vector2 localInRoot = (Vector2)setup.Root.InverseTransformPoint(child.position);
                Assert.Greater(localInRoot.y, 0f);
                Assert.Less(localInRoot.y, 1080f);
            }

            tickFlights.Invoke(setup.Effect, new object[] { t0 + 5f });
            Assert.AreEqual(0, setup.Effect.ActiveFlightCount);
            Assert.IsFalse(setup.Effect.IsBusy);
            Assert.IsFalse(setup.Screen.CashLabelLocked);
            Assert.AreEqual("$110", setup.Screen.CashLabel.text, "整组到达后才刷新顶部余额");

            Transform gain = FindChild(setup.Effect.transform, "FlyGainText");
            Assert.IsNotNull(gain);
            Assert.IsTrue(gain.gameObject.activeSelf);
            var gainText = gain.GetComponent<UnityEngine.UI.Text>();
            StringAssert.StartsWith("+", gainText.text);
            Vector2 gainRoot = (Vector2)setup.Root.InverseTransformPoint(gain.position);
            Vector2 labelRoot = (Vector2)setup.Root.InverseTransformPoint(setup.Screen.CashLabel.rectTransform.position);
            Assert.Less(Vector2.Distance(gainRoot, labelRoot), 100f);

            tickLabel.Invoke(setup.Effect, new object[] { t0 + 5f + 2f });
            Assert.IsFalse(gain.gameObject.activeSelf, "飘字 0.55s 停留 + 0.45s 淡出后隐藏");
        }

        [Test]
        public void PopupRewardWaitsForPopupCloseBeforeTakingOff()
        {
            double balance = 200d;
            var setup = CreateEffect(() => balance);
            bool popupOpen = true;
            setup.Effect.PopupBlocked = () => popupOpen;

            balance += 6d;
            setup.Effect.Play(6d, new Vector2(0f, 480f), true);

            MethodInfo tryStart = GetMethod("TryStartPendingPopups");
            MethodInfo tickFlights = GetMethod("TickFlights");

            tryStart.Invoke(setup.Effect, null);
            Assert.AreEqual(0, setup.Effect.ActiveFlightCount, "弹窗还开着时不起飞（对应 Casual IsClaimPopupVisible）");
            Assert.IsTrue(setup.Effect.IsBusy, "待起飞的飞钱仍占用忙状态，拦截下一个奖励弹窗");
            Assert.AreEqual("$200", setup.Screen.CashLabel.text);

            popupOpen = false;
            float t0 = Time.unscaledTime;
            tryStart.Invoke(setup.Effect, null);
            Assert.AreEqual(1, setup.Effect.ActiveFlightCount, "弹窗关闭后开始起飞");

            tickFlights.Invoke(setup.Effect, new object[] { t0 + 0.4f });
            Assert.AreEqual("$200", setup.Screen.CashLabel.text, "飞行途中余额不提前变化");
            Assert.AreEqual(3, CountActiveNotes(setup.Effect.transform), "$6 按 $2/张拆成 3 张钞票");

            tickFlights.Invoke(setup.Effect, new object[] { t0 + 5f });
            Assert.IsFalse(setup.Effect.IsBusy);
            Assert.IsFalse(setup.Screen.CashLabelLocked);
            Assert.AreEqual("$206", setup.Screen.CashLabel.text);
        }

        [Test]
        public void NoteCountRoundsUpByAmountAndCapsAtTen()
        {
            Assert.AreEqual(0, CashFlyEffect.GetNoteCountForAmount(0d));
            Assert.AreEqual(1, CashFlyEffect.GetNoteCountForAmount(1d));
            Assert.AreEqual(1, CashFlyEffect.GetNoteCountForAmount(2d), "整除时不向上多算一张");
            Assert.AreEqual(2, CashFlyEffect.GetNoteCountForAmount(2.1d), "超过面额一点点就向上取整");
            Assert.AreEqual(2, CashFlyEffect.GetNoteCountForAmount(4d));
            Assert.AreEqual(6, CashFlyEffect.GetNoteCountForAmount(11d));
            Assert.AreEqual(10, CashFlyEffect.GetNoteCountForAmount(20d));
            Assert.AreEqual(10, CashFlyEffect.GetNoteCountForAmount(500d), "最多封顶 10 张");

            double balance = 0d;
            var setup = CreateEffect(() => balance);
            setup.Effect.Play(500d, new Vector2(0f, 420f), false);
            float t0 = Time.unscaledTime;
            GetMethod("TickFlights").Invoke(setup.Effect, new object[] { t0 + 0.05f });
            Assert.AreEqual(10, CountActiveNotes(setup.Effect.transform), "大额奖励实际飞行也最多生成 10 张纸币");

            var single = CreateEffect(() => balance);
            single.Effect.Play(2d, new Vector2(0f, 420f), false);
            GetMethod("TickFlights").Invoke(single.Effect, new object[] { Time.unscaledTime + 0.05f });
            Assert.AreEqual(1, CountActiveNotes(single.Effect.transform), "小额奖励只飞 1 张纸币");
        }

        private sealed class Setup
        {
            public RectTransform Root;
            public GameScreen Screen;
            public CashFlyEffect Effect;
        }

        private Setup CreateEffect(System.Func<double> getBalance)
        {
            var rootGo = new GameObject("FlyTestRoot", typeof(RectTransform));
            _cleanup.Add(rootGo);
            RectTransform root = rootGo.GetComponent<RectTransform>();
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.zero;
            root.pivot = new Vector2(0.5f, 0f);
            root.sizeDelta = new Vector2(540f, 1080f);

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/JuiceZuneloCash/ABResources/UI/GameScreen.prefab");
            GameObject screenGo = Object.Instantiate(prefab, root, false);
            _cleanup.Add(screenGo);
            var screen = screenGo.GetComponent<GameScreen>();
            screen.CollectReferences();

            var effect = CashFlyEffect.Attach(root, screen, getBalance, () => false);
            _cleanup.Add(effect.gameObject);
            return new Setup { Root = root, Screen = screen, Effect = effect };
        }

        private static int CountActiveNotes(Transform root)
        {
            int n = 0;
            foreach (Transform child in root)
            {
                if (child.name == "MoneyPrefab" && child.gameObject.activeSelf) n++;
            }
            return n;
        }

        private static MethodInfo GetMethod(string name)
        {
            return typeof(CashFlyEffect).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic);
        }

        private static Transform FindChild(Transform parent, string childName)
        {
            foreach (Transform child in parent)
            {
                if (child.name == childName) return child;
            }
            return null;
        }
    }
}
