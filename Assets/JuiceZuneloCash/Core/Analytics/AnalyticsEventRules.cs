using System;
using System.Collections.Generic;

namespace JuiceZuneloCash.Core.Analytics
{
    /// <summary>
    /// event_category and log_level per《网赚果汁合成_埋点文档》. Events without a rule send
    /// no event_category key and default to log_level 5.
    /// </summary>
    public static class AnalyticsEventRules
    {
        public const int DefaultLogLevel = 5;

        private static readonly Dictionary<string, KeyValuePair<string, int>> Table =
            new Dictionary<string, KeyValuePair<string, int>>(StringComparer.Ordinal)
            {
                ["app_open"] = Rule("app_open", 1),
                ["register"] = Rule("register", 1),
                ["login"] = Rule("login", 1),
                ["logout"] = Rule("logout", 1),
                ["facebook_sdk_complete"] = Rule("sdk_init", 3),
                ["ad_app_sdk_init"] = Rule("sdk_init", 3),
                ["ad_sdk_init"] = Rule("sdk_init", 4),
                ["health"] = Rule("health", 5),
                ["app_close"] = Rule("app_close", 3),
                ["page_home"] = Rule("page_home", 1),
                ["game_home"] = Rule("game_home", 1),
                ["user_logout"] = Rule("user_logout", 1),

                ["guide_newbie"] = Rule("guide", 1),

                ["ad_request_failed"] = Rule("ad_funnel", 3),
                ["ad_user_show"] = Rule("ad_funnel", 1),
                ["ad_pkwin"] = Rule("ad_funnel", 4),
                ["ad_show"] = Rule("ad_funnel", 1),
                ["ad_show_error"] = Rule("ad_funnel", 1),
                ["ad_click"] = Rule("ad_funnel", 1),
                ["ad_reward"] = Rule("ad_funnel", 4),
                ["ad_close"] = Rule("ad_funnel", 4),
                ["ad_landing"] = Rule("ad_funnel", 4),
                ["ad_iclose_show"] = Rule("ad_funnel", 4),
                ["ad_iclose_click"] = Rule("ad_funnel", 4),

                ["payment_view"] = Rule("payment", 3),
                ["payment_start"] = Rule("payment", 4),
                ["payment_success"] = Rule("payment", 1),
                ["payment_failed"] = Rule("payment", 1),

                ["withdraw_view"] = Rule("withdraw", 4),
                ["withdraw_progress1"] = Rule("withdraw", 1),
                ["withdraw_progress2"] = Rule("withdraw", 1),
                ["withdraw_progress3"] = Rule("withdraw", 1),
                ["withdraw_start"] = Rule("withdraw", 1),
                ["withdraw_success"] = Rule("withdraw", 1),
                ["withdraw_failed"] = Rule("withdraw", 1),
                ["withdraw_record"] = Rule("withdraw", 1),

                ["subscription_view"] = Rule("subscription(暂定)", 4),
                ["subscription_start"] = Rule("subscription(暂定)", 1),
                ["subscription_success"] = Rule("subscription(暂定)", 1),
                ["subscription_failed"] = Rule("subscription(暂定)", 1),
                ["subscription_cancel"] = Rule("subscription(暂定)", 1),
                ["subscription_renew"] = Rule("subscription(暂定)", 1),
                ["subscription_upgrade"] = Rule("subscription(暂定)", 1),
                ["subscription_downgrade"] = Rule("subscription(暂定)", 1),
                ["subscription_expire"] = Rule("subscription(暂定)", 1),

                ["level_start"] = Rule("play_level", 3),
                ["level_pass"] = Rule("play_level", 1),
                ["level_failed"] = Rule("play_level", 3),
                ["level_retry"] = Rule("play_level", 3),
                ["level_revive"] = Rule("play_level", 3),
                ["level_reward"] = Rule("play_level", 4),

                ["attr_by_sdk"] = Rule("ad_attribution", 3),
                ["attr_to_server"] = Rule("ad_attribution", 4),
                ["attr_by_server"] = Rule("ad_attribution", 4),
                ["install_referrer_by_sdk"] = Rule("install_referrer", 4),
                ["install_referrer_to_server"] = Rule("install_referrer", 4),

                ["balance_add"] = Rule("balance_change", 4),
                ["balance_use"] = Rule("balance_change", 4),
                ["game_balance_add"] = Rule("game_balance_change", 4),
                ["game_balance_use"] = Rule("game_balance_change", 4),
                ["item_add"] = Rule("item_change", 4),
                ["item_use"] = Rule("item_change", 4),

                ["game_error_log"] = Rule("error_log", 1),
                ["notice_show"] = Rule("notification", 4),
                ["notice_click"] = Rule("notification", 4),
                ["notice_permission"] = Rule("notice_permission", 3),
            };

        public static string CategoryOf(string eventName)
        {
            if (string.IsNullOrEmpty(eventName))
            {
                return null;
            }

            if (Table.TryGetValue(eventName, out KeyValuePair<string, int> entry))
            {
                return entry.Key;
            }

            if (eventName.StartsWith("guide_", StringComparison.Ordinal))
            {
                return "guide";
            }

            if (eventName.StartsWith("activity_", StringComparison.Ordinal))
            {
                return "task_event";
            }

            return null;
        }

        public static int LogLevelOf(string eventName)
        {
            if (string.IsNullOrEmpty(eventName))
            {
                return DefaultLogLevel;
            }

            if (Table.TryGetValue(eventName, out KeyValuePair<string, int> entry))
            {
                return entry.Value;
            }

            if (eventName.StartsWith("guide_", StringComparison.Ordinal))
            {
                return 1;
            }

            if (eventName.StartsWith("activity_", StringComparison.Ordinal))
            {
                return 4;
            }

            return DefaultLogLevel;
        }

        private static KeyValuePair<string, int> Rule(string category, int logLevel) =>
            new KeyValuePair<string, int>(category, logLevel);
    }
}
