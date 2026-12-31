using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using JuiceZuneloCash.Core.Ad;
using JuiceZuneloCash.Core.Items;
using JuiceZuneloCash.Core.Services;
using JuiceZuneloCash.Core.Session;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace JuiceZuneloCash.Core.Analytics
{
    /// <summary>
    /// Unified analytics entry and payload builder aligned with《网赚果汁合成_埋点文档》:
    /// deep-cloned parameter snapshots, event_category / game common fields / log_level injection,
    /// FIFO startup queue until SetTransportReady(true), then serialized delivery to IAnalyticsTransport.
    /// Pure C# so the full pipeline is unit-testable without Unity.
    /// </summary>
    public sealed class JuiceAnalytics : IAnalytics, IAnalyticsUserContext
    {
        private static readonly Stopwatch Clock = Stopwatch.StartNew();

        private readonly Queue<KeyValuePair<string, JObject>> _pending = new Queue<KeyValuePair<string, JObject>>();
        private readonly Func<double> _fakeMoneyProvider;
        private readonly Func<string> _withdrawMethodProvider;
        private readonly Func<JObject> _levelInfoProvider;
        private readonly Func<long> _utcMilliseconds;
        private readonly Func<double> _elapsedSeconds;

        private string _sessionId;
        private readonly JObject _gains = new JObject();
        private readonly JObject _costs = new JObject();
        private bool _ready, _draining, _sessionActive, _sessionFailed, _homeReported;
        private long _lastSessionId;
        private double _startedAt;

        public JuiceAnalytics(
            IAnalyticsTransport transport = null,
            Func<double> fakeMoneyProvider = null,
            Func<string> withdrawMethodProvider = null,
            Func<JObject> levelInfoProvider = null,
            Func<long> utcMilliseconds = null,
            Func<double> elapsedSeconds = null)
        {
            Transport = transport;
            _fakeMoneyProvider = fakeMoneyProvider ?? (() => 0d);
            _withdrawMethodProvider = withdrawMethodProvider ?? (() => "");
            _levelInfoProvider = levelInfoProvider;
            _utcMilliseconds = utcMilliseconds ?? (() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            _elapsedSeconds = elapsedSeconds ?? (() => Clock.Elapsed.TotalSeconds);
        }

        public IAnalyticsTransport Transport { get; set; }

        public int UserLevel { get; set; } = 1;

        public int LevelId { get; set; } = 1;

        public int PendingCount => _pending.Count;

        public string SessionId => _sessionId;

        public bool SessionActive => _sessionActive;

        public event Action<string, JObject> PayloadSent;

        public JObject Parameters(string eventName, JObject business = null)
        {
            var fields = business == null ? new JObject() : (JObject)business.DeepClone();
            string category = AnalyticsEventRules.CategoryOf(eventName);
            fields.Remove("event_category");
            if (category != null)
            {
                fields["event_category"] = category;
            }

            AddBase(fields, AnalyticsEventRules.LogLevelOf(eventName));
            return fields;
        }

        private void AddBase(JObject fields, int priority)
        {
            fields["user_level"] = Math.Max(1, UserLevel);
            fields["user_vip_level"] = 0;
            fields["user_power"] = 0;
            fields["game_paid_balance"] = 0;
            fields["fake_money"] = RoundMoney(_fakeMoneyProvider());
            if (fields["level_id"]?.Type != JTokenType.String)
            {
                fields["level_id"] = Math.Max(1, LevelId);
            }
            fields["log_level"] = priority;
            fields["event_client_time"] = _utcMilliseconds();
        }

        public void Track(string eventName, JObject business = null)
        {
            if (string.IsNullOrWhiteSpace(eventName))
            {
                return;
            }

            _pending.Enqueue(new KeyValuePair<string, JObject>(eventName, Parameters(eventName, business)));
            Drain();
        }

        public void TrackParameters(string eventName, IReadOnlyDictionary<string, object> parameters = null)
        {
            Track(eventName, ToJObject(parameters));
        }

        void IAnalytics.Track(string eventName, IReadOnlyDictionary<string, object> parameters) =>
            DispatchSessionEvent(eventName, ToJObject(parameters));

        public void TrackV2Event(string eventName, JObject parameters = null) => Track(eventName, parameters);

        public void AppCustomEvent(string eventName, JObject parameters = null) => Track(eventName, parameters);

        public void BuryingPoint(string eventName, string value) =>
            Track(eventName, new JObject { ["strvalue"] = value });

        public void SetTransportReady(bool value)
        {
            _ready = value;
            Drain();
        }

        private void Drain()
        {
            if (!_ready || _draining || Transport == null)
            {
                return;
            }

            _draining = true;
            try
            {
                while (_ready && _pending.Count > 0)
                {
                    KeyValuePair<string, JObject> item = _pending.Peek();
                    Transport.Send(item.Key, item.Value.ToString(Formatting.None));
                    _pending.Dequeue();
                    PayloadSent?.Invoke(item.Key, (JObject)item.Value.DeepClone());
                }
            }
            finally
            {
                _draining = false;
            }
        }

        // ---- Item / currency helpers ----------------------------------------

        public static string ItemId(ItemType type)
        {
            switch (type)
            {
                case ItemType.Bomb: return "item_1001";
                case ItemType.Hammer: return "item_1002";
                default: return "item_1003";
            }
        }

        public static string ItemName(ItemType type)
        {
            switch (type)
            {
                case ItemType.Bomb: return "boom_prop";
                case ItemType.Hammer: return "hammer_prop";
                default: return "upgrade_prop";
            }
        }

        public static string ItemAdScene(ItemType type) => ItemName(type);

        private static ItemType ParseItemType(JToken token)
        {
            string raw = token?.ToString() ?? "";
            foreach (ItemType type in ItemTypes.All)
            {
                if (string.Equals(raw, type.ToString(), StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(raw, ItemId(type), StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(raw, ItemName(type), StringComparison.OrdinalIgnoreCase))
                {
                    return type;
                }
            }

            return ItemType.Hammer;
        }

        public static JObject Inventory(Inventory inventory)
        {
            var result = new JObject();
            for (int i = 0; i < ItemTypes.All.Length; i++)
            {
                ItemType type = ItemTypes.All[i];
                result[ItemId(type)] = inventory != null ? inventory.GetCount(type) : 0;
            }

            return result;
        }

        public void ItemChanged(ItemType type, bool added, int amount, int after, string reason, string subReason = "")
        {
            if (amount <= 0 || string.IsNullOrEmpty(reason))
            {
                return;
            }

            string id = ItemId(type);
            if (_sessionActive)
            {
                JObject totals = added ? _gains : _costs;
                totals[id] = ((long?)totals[id] ?? 0L) + amount;
            }

            Track(added ? AnalyticsEvents.ItemAdd : AnalyticsEvents.ItemUse, new JObject
            {
                ["item_id"] = id,
                ["item_name"] = ItemName(type),
                ["item_num"] = amount,
                ["item_after"] = after,
                ["reason"] = reason,
                ["sub_reason"] = subReason ?? "",
            });
        }

        /// <summary>Real withdrawable currency (balance_change). Fake money uses GameBalanceChanged.</summary>
        public void BalanceChanged(double amount, double after, string reason, string subReason = "", bool added = true)
        {
            if (amount <= 0)
            {
                return;
            }

            Track(added ? AnalyticsEvents.BalanceAdd : AnalyticsEvents.BalanceUse, new JObject
            {
                ["balance_num"] = RoundMoney(amount),
                ["balance_after"] = RoundMoney(after),
                ["reason"] = reason,
                ["sub_reason"] = subReason ?? "",
            });
        }

        /// <summary>Fake-money currency changes (game_balance_change, per 汇总 note 3).</summary>
        public void GameBalanceChanged(double amount, double after, string reason, string subReason = "", bool added = true)
        {
            if (amount <= 0)
            {
                return;
            }

            Track(added ? AnalyticsEvents.GameBalanceAdd : AnalyticsEvents.GameBalanceUse, new JObject
            {
                ["game_free_balance_num"] = RoundMoney(amount),
                ["game_free_balance_after"] = RoundMoney(after),
                ["reason"] = reason,
                ["sub_reason"] = subReason ?? "",
            });
        }

        // ---- Home / login / guide -------------------------------------------

        public void Home(JObject items)
        {
            if (_homeReported)
            {
                return;
            }

            _homeReported = true;
            Track(AnalyticsEvents.GameHome, new JObject { ["items_detail"] = items?.DeepClone() ?? new JObject() });
        }

        public void NewbieGuide(int step, bool complete = false, int compulsory = 1) =>
            NewbieGuideStatus(step, complete ? "complete" : "show", compulsory);

        public void NewbieGuideStatus(int step, string stepStatus, int compulsory = 1)
        {
            if (step < 1 || string.IsNullOrEmpty(stepStatus))
            {
                return;
            }

            Track(AnalyticsEvents.GuideNewbie, new JObject
            {
                ["funnel_group_id"] = "newbie_guide_01",
                ["funnel_step_id"] = "step_" + step.ToString("000", CultureInfo.InvariantCulture),
                ["is_compulsory"] = compulsory,
                ["step_status"] = stepStatus,
            });
        }

        // ---- Level session (play_level) -------------------------------------

        private JObject CurrentLevelInfo()
        {
            JObject extra = _levelInfoProvider?.Invoke();
            return extra != null ? (JObject)extra.DeepClone() : new JObject { ["level_id"] = Math.Max(1, LevelId) };
        }

        public void LevelStarted()
        {
            _lastSessionId = Math.Max(_utcMilliseconds(), _lastSessionId + 1);
            _sessionId = "ls_" + _lastSessionId.ToString(CultureInfo.InvariantCulture);
            _startedAt = _elapsedSeconds();
            _gains.RemoveAll();
            _costs.RemoveAll();
            _sessionActive = true;
            _sessionFailed = false;
            Track(AnalyticsEvents.LevelStart, LevelBaseFields());
        }

        private JObject LevelBaseFields()
        {
            return new JObject
            {
                ["level_session_id"] = _sessionId ?? "",
                ["level_type"] = "main",
                ["level_id"] = Math.Max(1, LevelId).ToString(CultureInfo.InvariantCulture),
                ["level_difficulty"] = "normal",
                ["level_info"] = CurrentLevelInfo(),
            };
        }

        private JObject LevelEndFields(JObject resultDetail, string failureReason)
        {
            JObject fields = LevelBaseFields();
            var result = resultDetail == null ? new JObject() : (JObject)resultDetail.DeepClone();
            if (failureReason != null)
            {
                result["failure_reason"] = failureReason;
            }

            fields["result_detail"] = result;
            fields["duration"] = Math.Max(0L, (long)(_elapsedSeconds() - _startedAt));
            fields["add_detail"] = (JObject)_gains.DeepClone();
            fields["cost_detail"] = (JObject)_costs.DeepClone();
            return fields;
        }

        public void LevelPassed(JObject resultDetail = null)
        {
            if (!_sessionActive || _sessionFailed)
            {
                return;
            }

            Track(AnalyticsEvents.LevelPass, LevelEndFields(resultDetail, null));
            _sessionActive = false;
        }

        public void LevelFailed(string reason = null, JObject resultDetail = null)
        {
            if (!_sessionActive || _sessionFailed)
            {
                return;
            }

            Track(AnalyticsEvents.LevelFailed, LevelEndFields(resultDetail, reason));
            _sessionFailed = true;
        }

        public void LevelRetried()
        {
            if (!_sessionActive)
            {
                return;
            }

            Track(AnalyticsEvents.LevelRetry, LevelBaseFields());
        }

        public void LevelRevived()
        {
            if (!_sessionActive || !_sessionFailed)
            {
                return;
            }

            Track(AnalyticsEvents.Revive, LevelBaseFields());
            _sessionFailed = false;
        }

        // ---- Reward popup steps (level_reward / activity_luckybonus) ---------

        public RewardPresentation BeginReward(bool lucky, int level) => new RewardPresentation(this, lucky, LevelBaseFields());

        public sealed class RewardPresentation
        {
            private readonly JuiceAnalytics _owner;
            private readonly bool _lucky;
            private readonly JObject _levelContext;
            private long _start;
            private bool _shown, _claimed;

            internal RewardPresentation(JuiceAnalytics owner, bool lucky, JObject levelContext)
            {
                _owner = owner;
                _lucky = lucky;
                _levelContext = levelContext;
            }

            public void Show()
            {
                if (_shown)
                {
                    return;
                }

                _start = _owner._utcMilliseconds();
                _shown = true;
                Send("show", 0);
            }

            public void Claim(bool full, double amount)
            {
                if (!_shown || _claimed)
                {
                    return;
                }

                _claimed = true;
                Send(full ? "luckybonus" : "exit", amount);
            }

            private void Send(string step, double amount)
            {
                var fields = _lucky ? new JObject() : (JObject)_levelContext.DeepClone();
                fields["step_id"] = step;
                fields["task_start"] = _start;
                fields["task_end"] = step == "show" ? JValue.CreateNull() : new JValue(_owner._utcMilliseconds());
                fields["task_reward"] = amount > 0 ? new JObject { ["USD"] = RoundMoney(amount) } : new JObject();
                if (step != "show")
                {
                    fields["task_result"] = "success";
                }

                if (_lucky)
                {
                    fields["task_scene"] = "main";
                    fields["task_id"] = "activity_luckybonus";
                    fields["task_sid"] = "";
                    _owner.Track(AnalyticsEvents.ActivityLuckyBonus, fields);
                }
                else
                {
                    _owner.Track(AnalyticsEvents.LevelReward, fields);
                }
            }
        }

        // ---- Withdraw events (withdraw) --------------------------------------

        public void WithdrawView(string bankTransfer = null)
        {
            var fields = BaseWithdrawFields("wd_" + _utcMilliseconds().ToString(CultureInfo.InvariantCulture));
            if (!string.IsNullOrEmpty(bankTransfer))
            {
                fields["bank_transfer"] = bankTransfer;
            }

            Track(AnalyticsEvents.WithdrawView, fields);
        }

        public void WithdrawRecord(string orderId, double amount, string status)
        {
            var fields = BaseWithdrawFields("wd_" + _utcMilliseconds().ToString(CultureInfo.InvariantCulture));
            PutWithdrawCommon(fields, orderId, amount, status, null, null);
            Track(AnalyticsEvents.WithdrawRecord, fields);
        }

        public void WithdrawProgress(int stageNumber, string progressStage, double? amount = null)
        {
            if (stageNumber < 1 || stageNumber > 3)
            {
                return;
            }

            var fields = new JObject
            {
                ["progress_stage"] = progressStage ?? "",
                ["withdraw_currency"] = "USD",
            };
            if (amount.HasValue && amount.Value > 0)
            {
                fields["withdraw_amount"] = RoundMoney(amount.Value);
            }

            Track("withdraw_progress" + stageNumber.ToString(CultureInfo.InvariantCulture), fields);
        }

        public void WithdrawStart(double amount, string orderId = null, string bankTransfer = null) =>
            Track(AnalyticsEvents.WithdrawStart, BuildWithdrawResult(amount, orderId, bankTransfer, "", null, false));

        public void WithdrawSucceeded(double amount, string orderId = null, string bankTransfer = null) =>
            Track(AnalyticsEvents.WithdrawSuccess, BuildWithdrawResult(amount, orderId, bankTransfer, "success", "", true));

        public void WithdrawFailed(double amount, string orderId = null, string statusReason = null, string bankTransfer = null) =>
            Track(AnalyticsEvents.WithdrawFailed, BuildWithdrawResult(amount, orderId, bankTransfer, "failed", statusReason ?? "", true));

        private static JObject BaseWithdrawFields(string sessionId) => new JObject
        {
            ["withdraw_session_id"] = sessionId,
            ["withdraw_currency"] = "USD",
        };

        private JObject BuildWithdrawResult(double amount, string orderId, string bankTransfer, string status, string statusReason, bool includeStatus)
        {
            string sessionId = !string.IsNullOrEmpty(orderId)
                ? "wd_" + orderId
                : "wd_" + _utcMilliseconds().ToString(CultureInfo.InvariantCulture);
            JObject fields = BaseWithdrawFields(sessionId);
            PutWithdrawCommon(fields, orderId, amount, status, statusReason, bankTransfer);
            return fields;
        }

        private static void PutWithdrawCommon(JObject fields, string orderId, double amount, string status, string statusReason, string bankTransfer)
        {
            if (!string.IsNullOrEmpty(orderId))
            {
                fields["withdraw_order_id"] = orderId;
            }

            if (amount > 0)
            {
                fields["withdraw_amount"] = RoundMoney(amount);
            }

            if (!string.IsNullOrEmpty(bankTransfer))
            {
                fields["bank_transfer"] = bankTransfer;
            }

            if (status != null && (status.Length > 0 || statusReason != null))
            {
                fields["status"] = status;
                fields["status_reason"] = statusReason ?? "";
            }
        }

        // ---- activity_withdraw quarters --------------------------------------

        public bool WithdrawalProgress(WithdrawAnalyticsState state, int cycle, int stage, double ratio)
        {
            if (state == null || stage < 1 || stage > 3)
            {
                return false;
            }

            bool newStage = state.TaskStart <= 0 || state.Stage != stage || state.Cycle != cycle;
            if (newStage)
            {
                state.TaskStart = _utcMilliseconds();
                state.Stage = stage;
                state.Cycle = cycle;
                state.Quarter = -1;
                state.Completed = false;
            }

            int quarter = Math.Max(0, Math.Min(4, (int)Math.Floor(ratio * 4 + 0.0000001)));
            if (quarter <= state.Quarter)
            {
                return false;
            }

            for (int i = state.Quarter + 1; i <= quarter; i++)
            {
                Track(AnalyticsEvents.ActivityWithdraw, WithdrawTaskFields(state.TaskStart, cycle, stage, i * 25));
            }

            state.Quarter = quarter;
            if (quarter == 4)
            {
                state.Completed = true;
            }

            return true;
        }

        private JObject WithdrawTaskFields(long taskStart, int cycle, int stage, int percent)
        {
            var fields = new JObject
            {
                ["task_scene"] = "main",
                ["task_id"] = "withdraw_" + Math.Max(1, Math.Min(99, cycle)).ToString("00", CultureInfo.InvariantCulture),
                ["task_sid"] = "task_" + stage.ToString("00", CultureInfo.InvariantCulture),
                ["step_id"] = percent.ToString(CultureInfo.InvariantCulture),
                ["task_start"] = taskStart,
                ["task_end"] = percent >= 100 ? new JValue(_utcMilliseconds()) : JValue.CreateNull(),
                ["task_reward"] = new JObject(),
            };
            if (percent >= 100)
            {
                fields["task_result"] = "success";
            }

            return fields;
        }

        // ---- Ad request parameters -------------------------------------------

        public JObject AdParameters(AdType type, string scene)
        {
            var fields = new JObject
            {
                ["event_category"] = "ad_funnel",
                ["ad_type"] = type == AdType.Rewarded ? "reward" : "interstitial",
                ["ad_scene"] = scene,
                ["currency"] = "USD",
            };
            AddBase(fields, 3);
            return fields;
        }

        // ---- Legacy GameSession event mapping --------------------------------

        private void DispatchSessionEvent(string eventName, JObject p)
        {
            switch (eventName)
            {
                // Internal Core events without a matching entry in the official tracking doc:
                // delivered to in-memory IAnalytics test doubles, but never sent to Transport.
                case AnalyticsEvents.GameStart:
                case AnalyticsEvents.Merge:
                case AnalyticsEvents.TierUnlock:
                case AnalyticsEvents.LevelUp:
                case AnalyticsEvents.RewardClaim:
                case AnalyticsEvents.LuckyBonus:
                case AnalyticsEvents.WithdrawMethodSet:
                case AnalyticsEvents.WithdrawTimeReduce:
                case AnalyticsEvents.SessionSave:
                    return;

                case AnalyticsEvents.ItemUse:
                {
                    ItemType type = ParseItemType(p["item"]);
                    int after = p["left"] != null ? (int)p["left"] : (p["item_after"] != null ? (int)p["item_after"] : 0);
                    ItemChanged(type, false, 1, after, "user_use");
                    return;
                }

                case AnalyticsEvents.ItemRefill:
                {
                    ItemType type = ParseItemType(p["item"]);
                    int num = p["num"] != null ? (int)p["num"] : 1;
                    int after = p["left"] != null ? (int)p["left"] : 0;
                    ItemChanged(type, true, num, after, "ad_show");
                    return;
                }

                case AnalyticsEvents.Revive:
                    LevelRevived();
                    return;

                case AnalyticsEvents.Restart:
                    LevelRetried();
                    LevelStarted();
                    return;

                case AnalyticsEvents.TutorialComplete:
                    NewbieGuideStatus(1, "complete", 1);
                    return;

                case AnalyticsEvents.WithdrawStageChange:
                {
                    string stage = (string)p["stage"];
                    if (stage == "Eligibility")
                    {
                        WithdrawProgress(1, "pass_level");
                    }
                    else if (stage == "IdentityVerification")
                    {
                        WithdrawProgress(2, "obtaining_eligibility");
                    }

                    return;
                }

                case AnalyticsEvents.ReviewSubmit:
                    WithdrawStart(GetDouble(p, "amount"), (string)p["order_id"], (string)p["bank_transfer"]);
                    WithdrawProgress(3, "verifying_identity", GetDouble(p, "amount"));
                    return;

                case AnalyticsEvents.ReviewResubmit:
                    WithdrawStart(GetDouble(p, "amount"), (string)p["order_id"], (string)p["bank_transfer"]);
                    return;

                case AnalyticsEvents.ReviewFailed:
                    WithdrawFailed(GetDouble(p, "amount"), (string)p["order_id"], "review_timeout", (string)p["bank_transfer"]);
                    return;

                case AnalyticsEvents.ReviewSuccess:
                    WithdrawSucceeded(GetDouble(p, "amount"), (string)p["order_id"], (string)p["bank_transfer"]);
                    return;

                default:
                    Track(eventName, p);
                    return;
            }
        }

        private static double GetDouble(JObject fields, string key) => fields[key] != null ? (double)fields[key] : 0d;

        private static double RoundMoney(double value) => Math.Round(value, 4, MidpointRounding.AwayFromZero);

        private static JObject ToJObject(IReadOnlyDictionary<string, object> parameters)
        {
            if (parameters == null)
            {
                return new JObject();
            }

            var result = new JObject();
            foreach (KeyValuePair<string, object> pair in parameters)
            {
                result[pair.Key] = pair.Value == null ? JValue.CreateNull() : JToken.FromObject(pair.Value);
            }

            return result;
        }
    }
}
