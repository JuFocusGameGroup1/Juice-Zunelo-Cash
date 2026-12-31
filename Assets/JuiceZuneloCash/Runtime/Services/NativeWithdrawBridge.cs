using System;
using System.Globalization;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Scripting;

namespace JuiceZuneloCash.Runtime.Services
{
    /// <summary>与 Casual 相同的 Unity→Android JSON 包装字段（Android SDK 直接读取这些字段名）。</summary>
    [Serializable]
    public class UnityAndroidData
    {
        public string yXhgBGtA6O86Fd_0;
        public string yXhgBGtA6O86Fd_1;
        public string yXhgBGtA6O86Fd_2;
        public string yXhgBGtA6O86Fd_3;
        public string yXhgBGtA6O86Fd_4;
        public string yXhgBGtA6O86Fd_5;
        public string yXhgBGtA6O86Fd_6;
    }

    /// <summary>与 Casual WithdrawalPageState 字段完全一致，原生提现页按同一 JSON 结构解析。</summary>
    [Serializable]
    [Preserve]
    public sealed class WithdrawalPageState
    {
        public int state;
        public int stage;
        public string userLevel;
        public string money;
        public bool updateOnly;
        public bool levelGoalReached;
        public int completedMainLevel;
        public int completedCycles;
        public int levelTable;
        public int levelGoal;
        public int cycleStartMainLevel;
        public bool luckyCardClaimed;
        public bool withdrawalReady;
        public int nextStage;
        public int playedMinutes;
        public double remainingRealSeconds;
        public int remainingDisplayMinutes;
        public double identityTargetMoney;
        public double identityEarnedMoney;
        public double remainingIdentityMoney;
        public double identityProgress;
        public bool identityComplete;
        public string buttonAction;
    }

    /// <summary>
    /// 与 Casual JsbScriptSDK 提现部分一致的桥接：Unity→Android 走同一 Java 类和静态方法、同一 JSON 字段；
    /// Android→Unity 由挂在 android_to_unity GameObject 上的 <see cref="AndroidToUnity"/> 接收同名回调。
    /// </summary>
    public static class NativeWithdrawBridge
    {
        public const string UnitySendMessageObjectName = "android_to_unity";
        private const string JavaBridgeClass = "mmah.jong.tchcb.puzzle.cocos.DdCgnsDIkd";
        private const string JavaBridgeMethod = "setDdCgnsDIkd";

        /// <summary>(moneyUsd 美元余额, 原始字符串) — 先触发余额覆盖，再处理 JSON 里的 withdrawStage（对齐 Casual 顺序）。</summary>
        public static event Action<double, string> BalanceFromNative;

        public static event Action<string> WithdrawalAction;
        public static event Action<int, int?> WithdrawalStateChanged;
        public static event Action WithdrawalTimeRewarded;
        public static event Action<bool> NativeVideoCallback;

        /// <summary>对齐 Casual JsbScriptSDK.IsAdShowing：激励/插屏播放期间为 true，拦截打开提现页与重复播激励。</summary>
        public static bool IsAdShowing { get; set; }

        /// <summary>每次发给原生的请求（便于 Editor 诊断与单测断言发送内容）。</summary>
        public static event Action<string, string> RequestSent;

        public static string LastSentMethodType { get; private set; }
        public static string LastSentJson { get; private set; }

        public static string UnityToAndroid(string methodType, string pram1 = "", string pram2 = "",
            string pram3 = "", string pram4 = "", string pram5 = "", string pram6 = "")
        {
            var data = new UnityAndroidData
            {
                yXhgBGtA6O86Fd_0 = methodType,
                yXhgBGtA6O86Fd_1 = pram1,
                yXhgBGtA6O86Fd_2 = pram2,
                yXhgBGtA6O86Fd_3 = pram3,
                yXhgBGtA6O86Fd_4 = pram4,
                yXhgBGtA6O86Fd_5 = pram5,
                yXhgBGtA6O86Fd_6 = pram6
            };

            string json = JsonUtility.ToJson(data);
            LastSentMethodType = methodType;
            LastSentJson = json;
            RequestSent?.Invoke(methodType, json);

#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var javaClass = new AndroidJavaClass(JavaBridgeClass))
                {
                    return javaClass.CallStatic<string>(JavaBridgeMethod, json);
                }
            }
            catch (AndroidJavaException error)
            {
                Debug.LogWarning("[NativeWithdrawBridge] Java bridge error: " + error.Message);
                if (methodType == "showWithdraw")
                {
                    NotifyWithdrawalAction("withdrawal_fail");
                }
                return string.Empty;
            }
#else
            return string.Empty;
#endif
        }

        /// <summary>对应 Casual JsbScriptSDK.ShowWithdraw。</summary>
        public static void ShowWithdraw(string userLevel, string money, int stage = 1,
            WithdrawalPageState progress = null)
        {
            var state = progress ?? new WithdrawalPageState();
            state.stage = stage;
            state.state = stage;
            state.userLevel = userLevel ?? string.Empty;
            state.money = money ?? "0";

            bool laterCycle = state.completedCycles > 0 || state.levelTable == 2;
            int levelGoal = state.levelGoal > 0 ? state.levelGoal : (laterCycle ? 40 : 8);
            state.levelGoal = levelGoal;

            int completedForGoal = laterCycle
                ? Math.Min(levelGoal, Math.Max(0, state.completedMainLevel - Math.Max(0, state.cycleStartMainLevel)))
                : state.completedMainLevel;

            string stageProgress;
            switch (stage)
            {
                case 1:
                    stageProgress = completedForGoal.ToString(CultureInfo.InvariantCulture) + "/" + levelGoal.ToString(CultureInfo.InvariantCulture);
                    break;
                case 2:
                    stageProgress = state.playedMinutes.ToString(CultureInfo.InvariantCulture);
                    break;
                case 3:
                    stageProgress = state.identityEarnedMoney.ToString("0.####", CultureInfo.InvariantCulture);
                    break;
                default:
                    stageProgress = "0";
                    break;
            }

            UnityToAndroid("showWithdraw", state.userLevel, state.money, state.userLevel,
                stage.ToString(CultureInfo.InvariantCulture), stageProgress, JsonUtility.ToJson(state));

#if UNITY_EDITOR
            // Editor 没有原生提现页：仅已达标的点击模拟阶段确认，其余直接释放页面占用；状态刷新不推进。
            if (!state.updateOnly && state.withdrawalReady && stage >= 1 && stage <= 3)
            {
                NotifyWithdrawalState(new JObject
                {
                    ["withdrawStage"] = stage == 3 ? 1 : stage + 1,
                    ["completedCycles"] = state.completedCycles
                }.ToString(Formatting.None));
                NotifyWithdrawalAction("withdrawal_return");
            }
            else if (!state.updateOnly)
            {
                NotifyWithdrawalAction("withdrawal_return");
            }
#endif
        }

        /// <summary>只刷新原生页显示数据（updateOnly=true），不触发阶段确认。</summary>
        public static void UpdateWithdraw(WithdrawalPageState state)
        {
            if (state == null) return;
            state.updateOnly = true;
            ShowWithdraw(state.userLevel, state.money, state.stage, state);
        }

        public static void NotifyWithdrawalAction(string action) => WithdrawalAction?.Invoke(action);

        public static void NotifyWithdrawalTimeReward() => WithdrawalTimeRewarded?.Invoke();

        public static void NotifyNativeVideoCallback(bool success) => NativeVideoCallback?.Invoke(success);

        /// <summary>统一回传读取 withdrawStage；兼容纯数字和带 state/completedCycles 的 JSON，合法范围 1..3。</summary>
        public static bool NotifyWithdrawalState(string payload)
        {
            if (string.IsNullOrWhiteSpace(payload)) return false;

            int state;
            int? completedCycles = null;
            if (!int.TryParse(payload, NumberStyles.Integer, CultureInfo.InvariantCulture, out state))
            {
                try
                {
                    var data = JObject.Parse(payload);
                    JToken stageToken = data["withdrawStage"] ?? data["state"];
                    if (stageToken == null || !int.TryParse(stageToken.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out state))
                    {
                        return false;
                    }

                    if (data["completedCycles"] != null)
                    {
                        if (!int.TryParse(data["completedCycles"].ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int cycle) || cycle < 0)
                        {
                            return false;
                        }
                        completedCycles = cycle;
                    }
                }
                catch (JsonException)
                {
                    return false;
                }
            }

            if (state < 1 || state > 3) return false;
            WithdrawalStateChanged?.Invoke(state, completedCycles);
            return true;
        }

        /// <summary>
        /// 对应 Casual TxSuccessCallBack：安卓把提走后的最新美元余额传过来，本地直接覆盖余额而不是自己加减；
        /// 若带 withdrawStage 则随后通知阶段确认。
        /// </summary>
        public static bool TxSuccessCallBack(string str)
        {
            if (string.IsNullOrWhiteSpace(str)) return false;

            string moneyText = str.Trim();
            JObject result = null;
            if (moneyText.StartsWith("{", StringComparison.Ordinal))
            {
                try
                {
                    result = JObject.Parse(moneyText);
                }
                catch (JsonException)
                {
                    return false;
                }
                moneyText = result["money"]?.ToString();
            }

            if (!double.TryParse(moneyText, NumberStyles.Float, CultureInfo.InvariantCulture, out double amount) ||
                double.IsNaN(amount) || double.IsInfinity(amount) || amount < 0 || amount > 1e9)
            {
                return false;
            }

            BalanceFromNative?.Invoke(amount, str);
            if (result != null)
            {
                NotifyWithdrawalState(result.ToString(Formatting.None));
            }
            return true;
        }
    }

    /// <summary>
    /// Android UnitySendMessage 接收端：GameObject 名称必须是 android_to_unity（与 Casual 场景一致），方法名与 SDK 回调一致。
    /// </summary>
    [Preserve]
    public sealed class AndroidToUnity : MonoBehaviour
    {
        [Preserve]
        public void OnWithdrawalAction(string action)
        {
            NativeWithdrawBridge.NotifyWithdrawalAction(action);
        }

        [Preserve]
        public void yXhgBGtA6O86Fd0(string str)
        {
            NativeWithdrawBridge.TxSuccessCallBack(str);
        }

        [Preserve]
        public void yXhgBGtA6O86Fd3(string str)
        {
            NativeWithdrawBridge.NotifyWithdrawalState(str);
        }

        [Preserve]
        public void yXhgBGtA6O86Fd1(string str)
        {
            bool success = false;
            try
            {
                JObject jo = JObject.Parse(str);
                success = string.Equals(jo?["success"]?.ToString(), "1", StringComparison.Ordinal);
            }
            catch (Exception)
            {
                success = false;
            }

            NativeWithdrawBridge.NotifyNativeVideoCallback(success);
        }

        [Preserve]
        public void yXhgBGtA6O86Fd2(string str)
        {
            NativeWithdrawBridge.NotifyWithdrawalTimeReward();
        }
    }
}
