using System;
using System.Reflection;
using JuiceZuneloCash.Core.Configuration;
using JuiceZuneloCash.Core.Session;
using JuiceZuneloCash.Core.Withdraw;
using JuiceZuneloCash.Runtime.Services;
using NUnit.Framework;
using UnityEngine;

namespace JuiceZuneloCash.Tests
{
    [TestFixture]
    public class NativeWithdrawBridgeTests
    {
        [Test]
        public void ShowWithdrawSendsCasualMethodAndWrapperFields()
        {
            string capturedMethod = null;
            string capturedJson = null;
            Action<string, string> handler = (m, j) => { capturedMethod = m; capturedJson = j; };
            NativeWithdrawBridge.RequestSent += handler;
            try
            {
                var state = new WithdrawalPageState
                {
                    updateOnly = true, // 测试只验证发送参数，不触发 Editor 模拟确认
                    levelGoal = 8,
                    completedMainLevel = 3,
                    completedCycles = 0,
                    levelTable = 1,
                    withdrawalReady = false
                };

                NativeWithdrawBridge.ShowWithdraw("8", "50.94", 1, state);

                Assert.AreEqual("showWithdraw", capturedMethod);
                var wrapper = JsonUtility.FromJson<UnityAndroidData>(capturedJson);
                Assert.AreEqual("showWithdraw", wrapper.yXhgBGtA6O86Fd_0);
                Assert.AreEqual("8", wrapper.yXhgBGtA6O86Fd_1);
                Assert.AreEqual("50.94", wrapper.yXhgBGtA6O86Fd_2);
                Assert.AreEqual("8", wrapper.yXhgBGtA6O86Fd_3);
                Assert.AreEqual("1", wrapper.yXhgBGtA6O86Fd_4);
                Assert.AreEqual("3/8", wrapper.yXhgBGtA6O86Fd_5, "阶段一提交已完成大关/目标大关进度串");
                StringAssert.Contains("\"stage\":1", wrapper.yXhgBGtA6O86Fd_6);
                StringAssert.Contains("\"withdrawalReady\"", wrapper.yXhgBGtA6O86Fd_6);
                StringAssert.Contains("\"remainingIdentityMoney\"", wrapper.yXhgBGtA6O86Fd_6);
            }
            finally
            {
                NativeWithdrawBridge.RequestSent -= handler;
            }
        }

        [Test]
        public void NotifyWithdrawalStateAcceptsOneToThreeAndRejectsInvalidPayloads()
        {
            var received = new System.Collections.Generic.List<int>();
            Action<int, int?> handler = (s, c) => received.Add(s);
            NativeWithdrawBridge.WithdrawalStateChanged += handler;
            try
            {
                Assert.IsTrue(NativeWithdrawBridge.NotifyWithdrawalState("2"));
                Assert.IsTrue(NativeWithdrawBridge.NotifyWithdrawalState("{\"withdrawStage\":3,\"completedCycles\":0}"));
                Assert.IsTrue(NativeWithdrawBridge.NotifyWithdrawalState("{\"state\":1}"));
                Assert.IsFalse(NativeWithdrawBridge.NotifyWithdrawalState("4"));
                Assert.IsFalse(NativeWithdrawBridge.NotifyWithdrawalState("0"));
                Assert.IsFalse(NativeWithdrawBridge.NotifyWithdrawalState("not-json"));

                Assert.AreEqual(3, received.Count);
                CollectionAssert.AreEqual(new[] { 2, 3, 1 }, received);
            }
            finally
            {
                NativeWithdrawBridge.WithdrawalStateChanged -= handler;
            }
        }

        [Test]
        public void AndroidToUnityCallbacksReachBridgeMethodsByExactNames()
        {
            var go = new GameObject(NativeWithdrawBridge.UnitySendMessageObjectName);
            try
            {
                var receiver = go.AddComponent<AndroidToUnity>();
                double? lastBalance = null;
                int timeRewards = 0;
                int? lastStage = null;
                Action<double, string> balHandler = (b, raw) => lastBalance = b;
                Action timeHandler = () => timeRewards++;
                Action<int, int?> stageHandler = (s, c) => lastStage = s;
                NativeWithdrawBridge.BalanceFromNative += balHandler;
                NativeWithdrawBridge.WithdrawalTimeRewarded += timeHandler;
                NativeWithdrawBridge.WithdrawalStateChanged += stageHandler;
                try
                {
                    receiver.yXhgBGtA6O86Fd0("{\"money\":\"50.94\"}");
                    Assert.AreEqual(50.94d, lastBalance.Value, 1e-9, "Fd0 解析美元金额");
                    Assert.IsNotNull(typeof(AndroidToUnity).GetMethod("yXhgBGtA6O86Fd0"));
                    Assert.IsNotNull(typeof(AndroidToUnity).GetMethod("yXhgBGtA6O86Fd1"));
                    Assert.IsNotNull(typeof(AndroidToUnity).GetMethod("yXhgBGtA6O86Fd2"));
                    Assert.IsNotNull(typeof(AndroidToUnity).GetMethod("yXhgBGtA6O86Fd3"));
                    Assert.IsNotNull(typeof(AndroidToUnity).GetMethod("OnWithdrawalAction"));

                    receiver.yXhgBGtA6O86Fd2(string.Empty);
                    Assert.AreEqual(1, timeRewards, "Fd2 触发减时奖励通知");

                    receiver.yXhgBGtA6O86Fd3("2");
                    Assert.AreEqual(2, lastStage, "Fd3 触发阶段状态通知");
                }
                finally
                {
                    NativeWithdrawBridge.BalanceFromNative -= balHandler;
                    NativeWithdrawBridge.WithdrawalTimeRewarded -= timeHandler;
                    NativeWithdrawBridge.WithdrawalStateChanged -= stageHandler;
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void ConfirmNativeStageRequiresMatchingRequestAndRestartsTableTwoCycle()
        {
            var withdraw = new WithdrawController(GameConfig.CreateDefault().Withdraw, new FakeClock());
            Assert.AreEqual(1, (int)withdraw.Stage, "原生阶段一编号为 1");

            Assert.IsFalse(withdraw.ConfirmNativeStage(2), "未发送过请求时忽略阶段回传");

            withdraw.NotifyPlayerLevel(30);
            withdraw.RequestNativeStage();
            Assert.IsFalse(withdraw.ConfirmNativeStage(3), "跳级回传被拒绝");
            Assert.IsTrue(withdraw.ConfirmNativeStage(2, 0));
            Assert.AreEqual(WithdrawStage.Eligibility, withdraw.Stage);
            Assert.AreEqual(2, (int)withdraw.Stage);

            withdraw.AddPlaySeconds(withdraw.RequiredRealSeconds);
            withdraw.RequestNativeStage();
            Assert.IsTrue(withdraw.ConfirmNativeStage(3, 0));
            Assert.AreEqual(WithdrawStage.IdentityVerification, withdraw.Stage);
            Assert.IsTrue(withdraw.IsIdentityMet == false);

            withdraw.RegisterIdentityProgress(1000);
            Assert.IsTrue(withdraw.IsIdentityMet);
            withdraw.RequestNativeStage();
            Assert.IsTrue(withdraw.ConfirmNativeStage(1, 0), "第三阶段回传 1 完成本轮并进入下一轮表2");
            Assert.AreEqual(WithdrawStage.LevelRequirement, withdraw.Stage);
            Assert.IsFalse(withdraw.IsFirstWithdrawal);
            Assert.AreEqual(1, withdraw.CompletedCycles);

            Assert.IsFalse(withdraw.ConfirmNativeStage(1, 1), "重复回调不会被重复消费");
        }

        [Test]
        public void NativeBalanceCallbackOverwritesWalletWithoutAccumulating()
        {
            GameSession session = TestSessions.Create();
            session.Wallet.Credit(120d);
            Assert.AreEqual(120d, session.Wallet.Balance, 1e-9);

            double withdrawn = session.ApplyNativeBalanceFromNative(50.94d);
            Assert.AreEqual(50.94d, session.Wallet.Balance, 1e-9, "原生回传多少余额就是多少，不是在原余额上累加");
            Assert.AreEqual(69.06d, withdrawn, 1e-6);
            Assert.AreEqual(0d, session.Wallet.Extracting, 1e-9, "原生接管后本地不再保留提取中锁定");
            Assert.AreEqual(session.Wallet.Balance, session.Wallet.Available, 1e-9, "可用金额与余额一致");

            double withdrawnAgain = session.ApplyNativeBalanceFromNative(50.94d);
            Assert.AreEqual(0d, withdrawnAgain, 1e-6, "重复同步同一余额不重复报扣款");
        }

        [Test]
        public void OldSaveStageNumbersMigrateToNativeNumbering()
        {
            GameConfig config = GameConfig.CreateDefault();
            var repo = new InMemorySaveRepository();
            var legacy = new Core.Save.SaveData
            {
                WithdrawNativeModelVersion = 0,
                WithdrawStage = 1, // 旧枚举 1 是 Eligibility
                IsFirstWithdrawal = true,
                Balance = 42.5
            };
            repo.Save(legacy);

            GameSession loaded = GameSession.Start(config, new FakeRandom(), new FakeClock(), repo, new RecordingAnalytics());
            Assert.AreEqual(WithdrawStage.Eligibility, loaded.Withdraw.Stage);
            Assert.AreEqual(2, (int)loaded.Withdraw.Stage);
            Assert.AreEqual(42.5d, loaded.Wallet.Balance, 1e-9);
        }

        [Test]
        public void NextStageMatchesCasualCurrentStageWhenNotReady()
        {
            GameSession session = TestSessions.Create();
            var go = new GameObject("WithdrawPageStateTestHost");
            try
            {
                var ui = go.AddComponent<JuiceZuneloCash.Runtime.UI.GameUI>();
                var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                typeof(JuiceZuneloCash.Runtime.UI.GameUI).GetField("_session", flags).SetValue(ui, session);
                MethodInfo build = typeof(JuiceZuneloCash.Runtime.UI.GameUI).GetMethod("BuildNativeWithdrawPageState", flags);

                var notReady = (WithdrawalPageState)build.Invoke(ui, null);
                Assert.IsFalse(notReady.withdrawalReady);
                Assert.AreEqual(notReady.stage, notReady.nextStage, "对齐 Casual: 未达标时 nextStage = 当前 stage");

                TestSessions.MergeUpTo(session, TestSessions.MergesForLevel(30));
                var ready = (WithdrawalPageState)build.Invoke(ui, null);
                Assert.IsTrue(ready.withdrawalReady);
                Assert.AreEqual(2, ready.nextStage, "达标后 nextStage = NextNativeStage");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void AdShowingBlocksOpeningNativeWithdrawPage()
        {
            GameSession session = TestSessions.Create();
            var go = new GameObject("WithdrawAdGuardTestHost");
            bool previous = NativeWithdrawBridge.IsAdShowing;
            try
            {
                var ui = go.AddComponent<JuiceZuneloCash.Runtime.UI.GameUI>();
                var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                typeof(JuiceZuneloCash.Runtime.UI.GameUI).GetField("_session", flags).SetValue(ui, session);
                MethodInfo open = typeof(JuiceZuneloCash.Runtime.UI.GameUI).GetMethod("OpenNativeWithdrawPage", flags);

                NativeWithdrawBridge.IsAdShowing = true;
                open.Invoke(ui, new object[] { false });
                Assert.IsFalse(ui.IsNativeWithdrawPageOpen, "广告播放中拦截打开提现页（IsAdShowing 对齐 Casual）");
            }
            finally
            {
                NativeWithdrawBridge.IsAdShowing = previous;
                UnityEngine.Object.DestroyImmediate(go);
            }
        }
    }
}
