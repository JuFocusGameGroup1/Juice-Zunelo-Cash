using System.Collections.Generic;
using JuiceZuneloCash.Core.Ad;
using JuiceZuneloCash.Core.Analytics;
using JuiceZuneloCash.Core.Items;
using JuiceZuneloCash.Core.Services;
using JuiceZuneloCash.Core.Session;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace JuiceZuneloCash.Tests
{
    [TestFixture]
    public class JuiceAnalyticsTests
    {
        private sealed class CapturingTransport : IAnalyticsTransport
        {
            public readonly List<KeyValuePair<string, JObject>> Sent = new List<KeyValuePair<string, JObject>>();

            public void Send(string eventName, string parametersJson)
            {
                Sent.Add(new KeyValuePair<string, JObject>(eventName, JObject.Parse(parametersJson)));
            }

            public JObject Last(string eventName)
            {
                for (int i = Sent.Count - 1; i >= 0; i--)
                {
                    if (Sent[i].Key == eventName)
                    {
                        return Sent[i].Value;
                    }
                }

                return null;
            }

            public int Count(string eventName)
            {
                int count = 0;
                for (int i = 0; i < Sent.Count; i++)
                {
                    if (Sent[i].Key == eventName)
                    {
                        count++;
                    }
                }

                return count;
            }

            public List<JObject> All(string eventName)
            {
                var list = new List<JObject>();
                foreach (var pair in Sent)
                {
                    if (pair.Key == eventName)
                    {
                        list.Add(pair.Value);
                    }
                }

                return list;
            }
        }

        private CapturingTransport _transport;
        private long _utcMs;
        private double _elapsed;
        private double _walletBalance;
        private int _mergeCount;
        private JuiceAnalytics _analytics;

        [SetUp]
        public void SetUp()
        {
            _transport = new CapturingTransport();
            _utcMs = 1794900000000L;
            _elapsed = 10;
            _walletBalance = 42.5d;
            _mergeCount = 12;
            _analytics = new JuiceAnalytics(
                _transport,
                fakeMoneyProvider: () => _walletBalance,
                levelInfoProvider: () => new JObject { ["merge_count"] = _mergeCount },
                utcMilliseconds: () => _utcMs,
                elapsedSeconds: () => _elapsed)
            {
                UserLevel = 7,
                LevelId = 2,
            };
        }

        private static void AssertBase(JObject fields, int userLevel, int levelId, int logLevel, string category)
        {
            Assert.AreEqual(userLevel, (int)fields["user_level"]);
            Assert.AreEqual(levelId, (int)fields["level_id"]);
            Assert.AreEqual(logLevel, (int)fields["log_level"]);
            Assert.AreEqual(JTokenType.Integer, fields["user_level"]?.Type);
            Assert.IsTrue(fields["level_id"]?.Type == JTokenType.Integer || fields["level_id"]?.Type == JTokenType.String);
            foreach (string key in new[] { "user_vip_level", "user_power", "game_paid_balance" })
            {
                Assert.AreEqual(JTokenType.Integer, fields[key]?.Type, key);
                Assert.AreEqual(0, (int)fields[key], key);
            }

            Assert.IsNotNull(fields["fake_money"]);
            Assert.AreNotEqual(JTokenType.String, fields["fake_money"].Type);
            Assert.IsNull(fields["game_free_balance"], "Base fields use fake_money, not game_free_balance");

            if (category == null)
            {
                Assert.IsNull(fields["event_category"]);
            }
            else
            {
                Assert.AreEqual(category, (string)fields["event_category"]);
            }
        }

        [Test]
        public void QueuesBeforeReadyThenDrainsInOrderWithoutResending()
        {
            _analytics.Track("custom_a", new JObject { ["v"] = 1 });
            _analytics.Track("custom_b");
            Assert.AreEqual(0, _transport.Sent.Count);
            Assert.AreEqual(2, _analytics.PendingCount);

            _analytics.SetTransportReady(true);
            _analytics.SetTransportReady(true);
            Assert.AreEqual(2, _transport.Sent.Count);
            Assert.AreEqual(0, _analytics.PendingCount);
            Assert.AreEqual("custom_a", _transport.Sent[0].Key);
            Assert.AreEqual("custom_b", _transport.Sent[1].Key);

            _analytics.Track("custom_c");
            Assert.AreEqual(3, _transport.Sent.Count);
        }

        [Test]
        public void EnrichesSnapshotAndProtectsCommonFields()
        {
            var mutable = new JObject
            {
                ["nested"] = new JObject { ["value"] = 1 },
                ["user_level"] = 999,
                ["level_id"] = 888,
                ["fake_money"] = 777,
                ["log_level"] = 99,
                ["event_category"] = "wrong",
            };
            _analytics.Track(AnalyticsEvents.LevelStart, mutable);
            ((JObject)mutable["nested"])["value"] = 99;
            _analytics.UserLevel = 9;
            _walletBalance = 50d;

            Assert.AreEqual(0, _transport.Sent.Count);
            _analytics.SetTransportReady(true);

            JObject fields = _transport.Last(AnalyticsEvents.LevelStart);
            AssertBase(fields, 7, 2, 3, "play_level");
            Assert.AreEqual(42.5, (double)fields["fake_money"], 0.0001);
            Assert.AreEqual(1, (int)fields["nested"]["value"]);

            _analytics.Track("unmapped_event", new JObject { ["event_category"] = "should_not_pass" });
            AssertBase(_transport.Last("unmapped_event"), 9, 2, 5, null);
        }

        [Test]
        public void GameSessionLegacyEventsAreTranslatedAndNonDocEventsFiltered()
        {
            var config = JuiceZuneloCash.Core.Configuration.GameConfig.CreateDefault();
            var session = GameSession.Start(
                config, new FakeRandom(), new FakeClock(), new InMemorySaveRepository(), _analytics, ignoreSave: true);
            _analytics.SetTransportReady(true);
            _transport.Sent.Clear();

            Assert.AreEqual(0, _transport.Count(AnalyticsEvents.GameStart), "game_start is not a doc event");

            session.OnUpgradeItem(2, out _);
            Assert.AreEqual(0, _transport.Count(AnalyticsEvents.ItemUse), "OnUpgradeItem alone must not double-report item_use");

            session.TryUseItem(ItemType.Hammer);
            Assert.AreEqual(1, _transport.Count(AnalyticsEvents.ItemUse));
            JObject itemUse = _transport.Last(AnalyticsEvents.ItemUse);
            AssertBase(itemUse, session.Levels.Level, _analytics.LevelId, 4, "item_change");
            Assert.AreEqual(JTokenType.Integer, itemUse["level_id"]?.Type);
            Assert.AreEqual("item_1002", (string)itemUse["item_id"]);
            Assert.AreEqual("hammer_prop", (string)itemUse["item_name"]);
            Assert.AreEqual(1, (int)itemUse["item_num"]);
            Assert.AreEqual("user_use", (string)itemUse["reason"]);

            session.GrantItem(ItemType.Bomb);
            JObject itemAdd = _transport.Last(AnalyticsEvents.ItemAdd);
            Assert.AreEqual("item_1001", (string)itemAdd["item_id"]);
            Assert.AreEqual("boom_prop", (string)itemAdd["item_name"]);
            Assert.AreEqual("ad_show", (string)itemAdd["reason"]);
            Assert.AreEqual(0, _transport.Count(AnalyticsEvents.ItemRefill));

            session.OnMerge(9);
            Assert.AreEqual(1, _transport.Count(AnalyticsEvents.GameBalanceAdd));
            Assert.AreEqual(0, _transport.Count(AnalyticsEvents.Merge));
            Assert.AreEqual(0, _transport.Count(AnalyticsEvents.TierUnlock));
            JObject balanceAdd = _transport.Last(AnalyticsEvents.GameBalanceAdd);
            AssertBase(balanceAdd, session.Levels.Level, _analytics.LevelId, 4, "game_balance_change");
            Assert.Greater((double)balanceAdd["game_free_balance_num"], 0d);
            Assert.GreaterOrEqual((double)balanceAdd["game_free_balance_after"], (double)balanceAdd["game_free_balance_num"]);

            IAnalytics sink = _analytics;
            sink.Track(AnalyticsEvents.ReviewSubmit, new Dictionary<string, object>
            {
                ["amount"] = 10.5, ["order_id"] = "ord_1", ["bank_transfer"] = "paypal",
            });
            JObject start = _transport.Last(AnalyticsEvents.WithdrawStart);
            AssertBase(start, session.Levels.Level, _analytics.LevelId, 1, "withdraw");
            Assert.AreEqual(10.5, (double)start["withdraw_amount"], 0.0001);
            Assert.AreEqual("ord_1", (string)start["withdraw_order_id"]);
            Assert.AreEqual("paypal", (string)start["bank_transfer"]);
            Assert.AreEqual("verifying_identity", (string)_transport.Last(AnalyticsEvents.WithdrawProgress3)["progress_stage"]);

            sink.Track(AnalyticsEvents.WithdrawStageChange, new Dictionary<string, object> { ["stage"] = "Eligibility" });
            Assert.AreEqual("pass_level", (string)_transport.Last(AnalyticsEvents.WithdrawProgress1)["progress_stage"]);

            sink.Track(AnalyticsEvents.ReviewFailed, new Dictionary<string, object> { ["amount"] = 10.5, ["order_id"] = "ord_1" });
            Assert.AreEqual("failed", (string)_transport.Last(AnalyticsEvents.WithdrawFailed)["status"]);
            Assert.AreEqual("review_timeout", (string)_transport.Last(AnalyticsEvents.WithdrawFailed)["status_reason"]);

            sink.Track(AnalyticsEvents.ReviewSuccess, new Dictionary<string, object> { ["amount"] = 10.5, ["order_id"] = "ord_1" });
            Assert.AreEqual("success", (string)_transport.Last(AnalyticsEvents.WithdrawSuccess)["status"]);
        }

        [Test]
        public void LevelSessionPutsLevelInfoEverywhereAndEndFieldsOnlyOnEnd()
        {
            _analytics.SetTransportReady(true);
            _analytics.LevelStarted();
            string id = _analytics.SessionId;
            Assert.IsTrue(System.Text.RegularExpressions.Regex.IsMatch(id, @"^ls_\d{13}$"));

            JObject start = _transport.Last(AnalyticsEvents.LevelStart);
            AssertBase(start, 7, 2, 3, "play_level");
            Assert.AreEqual(12, (int)start["level_info"]["merge_count"]);
            Assert.AreEqual(JTokenType.String, start["level_id"]?.Type);
            Assert.AreEqual("2", (string)start["level_id"]);
            Assert.IsNull(start["duration"]);
            Assert.IsNull(start["add_detail"]);
            Assert.IsNull(start["result_detail"]);

            _analytics.ItemChanged(ItemType.Hammer, true, 3, 5, "ad_show");
            _analytics.ItemChanged(ItemType.Hammer, false, 1, 4, "user_use");
            Assert.IsNull(_transport.Last(AnalyticsEvents.ItemUse)["add_detail"]);

            _mergeCount = 30;
            _elapsed = 22.9;
            _analytics.LevelFailed("warning_line");
            JObject failed = _transport.Last(AnalyticsEvents.LevelFailed);
            AssertBase(failed, 7, 2, 3, "play_level");
            Assert.AreEqual(id, (string)failed["level_session_id"]);
            Assert.AreEqual(30, (int)failed["level_info"]["merge_count"]);
            Assert.AreEqual(12L, (long)failed["duration"]);
            Assert.AreEqual(3, (int)failed["add_detail"]["item_1002"]);
            Assert.AreEqual(1, (int)failed["cost_detail"]["item_1002"]);
            Assert.AreEqual("warning_line", (string)failed["result_detail"]["failure_reason"]);

            _analytics.LevelRevived();
            _analytics.LevelRevived();
            Assert.AreEqual(1, _transport.Count(AnalyticsEvents.Revive));
            Assert.AreEqual(id, (string)_transport.Last(AnalyticsEvents.Revive)["level_session_id"]);
            Assert.IsNull(_transport.Last(AnalyticsEvents.Revive)["duration"]);

            _analytics.LevelPassed();
            _analytics.LevelPassed();
            Assert.AreEqual(1, _transport.Count(AnalyticsEvents.LevelPass));
            AssertBase(_transport.Last(AnalyticsEvents.LevelPass), 7, 2, 1, "play_level");
        }

        [Test]
        public void RewardStepsFollowShowLuckyBonusExitRules()
        {
            _analytics.SetTransportReady(true);
            var normal = _analytics.BeginReward(false, 1);
            normal.Show();
            normal.Show();
            Assert.AreEqual(1, _transport.Count(AnalyticsEvents.LevelReward));
            JObject show = _transport.Last(AnalyticsEvents.LevelReward);
            AssertBase(show, 7, 2, 4, "play_level");
            Assert.AreEqual("show", (string)show["step_id"]);
            Assert.AreEqual(JTokenType.Null, show["task_end"].Type);
            Assert.AreEqual(0, ((JObject)show["task_reward"]).Count);

            _utcMs += 3000;
            normal.Claim(false, 3.25);
            normal.Claim(true, 99);
            JObject exit = _transport.Last(AnalyticsEvents.LevelReward);
            Assert.AreEqual("exit", (string)exit["step_id"]);
            Assert.AreEqual("success", (string)exit["task_result"]);
            Assert.AreEqual(3.25, (double)exit["task_reward"]["USD"], 0.0001);
            Assert.AreEqual(_utcMs, (long)exit["task_end"]);

            var lucky = _analytics.BeginReward(true, 1);
            lucky.Show();
            lucky.Claim(true, 8.5);
            var luckyEvents = _transport.All(AnalyticsEvents.ActivityLuckyBonus);
            Assert.AreEqual(2, luckyEvents.Count);
            AssertBase(luckyEvents[1], 7, 2, 4, "task_event");
            Assert.AreEqual("activity_luckybonus", (string)luckyEvents[1]["task_id"]);
            Assert.AreEqual("luckybonus", (string)luckyEvents[1]["step_id"]);
        }

        [Test]
        public void WithdrawalActivityQuartersReportOnceAndPersistAcrossClone()
        {
            _analytics.SetTransportReady(true);
            var state = new WithdrawAnalyticsState();
            Assert.IsTrue(_analytics.WithdrawalProgress(state, 1, 1, 0));
            Assert.IsFalse(_analytics.WithdrawalProgress(state, 1, 1, 0.1));
            Assert.IsTrue(_analytics.WithdrawalProgress(state, 1, 1, 0.9));
            Assert.IsTrue(_analytics.WithdrawalProgress(state, 1, 1, 1.0));

            var events = _transport.All(AnalyticsEvents.ActivityWithdraw);
            Assert.AreEqual(5, events.Count);
            AssertBase(events[0], 7, 2, 4, "task_event");
            Assert.AreEqual("withdraw_01", (string)events[0]["task_id"]);
            Assert.AreEqual("task_01", (string)events[0]["task_sid"]);
            Assert.AreEqual("0", (string)events[0]["step_id"]);
            Assert.AreEqual("25", (string)events[1]["step_id"]);
            Assert.AreEqual("50", (string)events[2]["step_id"]);
            Assert.AreEqual("75", (string)events[3]["step_id"]);
            Assert.AreEqual("100", (string)events[4]["step_id"]);
            Assert.AreEqual("success", (string)events[4]["task_result"]);
            Assert.AreNotEqual(JTokenType.Null, events[4]["task_end"].Type);

            var restored = state.Clone();
            Assert.IsFalse(_analytics.WithdrawalProgress(restored, 1, 1, 1.0), "Restored completed state must not re-report 100");
            Assert.IsTrue(_analytics.WithdrawalProgress(restored, 1, 2, 0.1));
            Assert.AreEqual("task_02", (string)_transport.Last(AnalyticsEvents.ActivityWithdraw)["task_sid"]);
            Assert.AreEqual("0", (string)_transport.Last(AnalyticsEvents.ActivityWithdraw)["step_id"]);
        }

        [Test]
        public void HomeGuideAndAdParametersMatchDocFields()
        {
            _analytics.SetTransportReady(true);
            _analytics.Home(JuiceAnalytics.Inventory(null));
            _analytics.Home(JuiceAnalytics.Inventory(null));
            Assert.AreEqual(1, _transport.Count(AnalyticsEvents.GameHome));
            AssertBase(_transport.Last(AnalyticsEvents.GameHome), 7, 2, 1, "game_home");
            Assert.AreEqual(0, (int)_transport.Last(AnalyticsEvents.GameHome)["items_detail"]["item_1001"]);

            _analytics.NewbieGuideStatus(3, "skip", 0);
            AssertBase(_transport.Last(AnalyticsEvents.GuideNewbie), 7, 2, 1, "guide");
            Assert.AreEqual("step_003", (string)_transport.Last(AnalyticsEvents.GuideNewbie)["funnel_step_id"]);
            Assert.AreEqual(0, (int)_transport.Last(AnalyticsEvents.GuideNewbie)["is_compulsory"]);
            Assert.AreEqual("skip", (string)_transport.Last(AnalyticsEvents.GuideNewbie)["step_status"]);

            JObject ad = _analytics.AdParameters(AdType.Rewarded, AdScenes.HammerProp);
            Assert.AreEqual("ad_funnel", (string)ad["event_category"]);
            Assert.AreEqual("reward", (string)ad["ad_type"]);
            Assert.AreEqual("hammer_prop", (string)ad["ad_scene"]);
            Assert.AreEqual("USD", (string)ad["currency"]);
            Assert.AreEqual(42.5, (double)ad["fake_money"], 0.0001);
            Assert.AreEqual(2, (int)ad["level_id"]);
            Assert.AreEqual(7, (int)ad["user_level"]);
        }
    }
}
