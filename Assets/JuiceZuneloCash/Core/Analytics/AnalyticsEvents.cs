namespace JuiceZuneloCash.Core.Analytics
{
    /// <summary>
    /// Official event names from《网赚果汁合成_埋点文档》plus internal GameSession events.
    /// Internal names are translated or filtered by JuiceAnalytics before reaching the transport.
    /// </summary>
    public static class AnalyticsEvents
    {
        public const string GameStart = "game_start";
        public const string TutorialComplete = "tutorial_complete";

        public const string Merge = "merge";
        public const string TierUnlock = "tier_unlock";
        public const string LevelUp = "level_up";
        public const string RewardClaim = "reward_claim";
        public const string LuckyBonus = "lucky_bonus";

        public const string ItemUse = "item_use";
        public const string ItemRefill = "item_refill";
        public const string Fail = "level_fail";
        public const string Revive = "level_revive";
        public const string Restart = "level_restart";

        public const string AdShow = "ad_show";
        public const string AdComplete = "ad_complete";

        public const string WithdrawMethodSet = "withdraw_method_set";
        public const string WithdrawStageChange = "withdraw_stage_change";
        public const string WithdrawTimeReduce = "withdraw_time_reduce";
        public const string ReviewSubmit = "review_submit";
        public const string ReviewFailed = "review_failed";
        public const string ReviewResubmit = "review_resubmit";
        public const string ReviewSuccess = "review_success";

        public const string SessionSave = "session_save";

        // Official events from《网赚果汁合成_埋点文档》.
        public const string AppOpen = "app_open";
        public const string AppClose = "app_close";
        public const string PageHome = "page_home";
        public const string Health = "health";
        public const string GameHome = "game_home";
        public const string UserLogout = "user_logout";
        public const string GameErrorLog = "game_error_log";
        public const string GuideNewbie = "guide_newbie";

        public const string LevelStart = "level_start";
        public const string LevelPass = "level_pass";
        public const string LevelExit = "level_exit";
        public const string LevelRetry = "level_retry";
        public const string LevelFailed = "level_failed";
        public const string LevelReward = "level_reward";

        public const string ItemAdd = "item_add";
        public const string BalanceAdd = "balance_add";
        public const string BalanceUse = "balance_use";
        public const string GameBalanceAdd = "game_balance_add";
        public const string GameBalanceUse = "game_balance_use";

        public const string WithdrawView = "withdraw_view";
        public const string WithdrawProgress1 = "withdraw_progress1";
        public const string WithdrawProgress2 = "withdraw_progress2";
        public const string WithdrawProgress3 = "withdraw_progress3";
        public const string WithdrawStart = "withdraw_start";
        public const string WithdrawSuccess = "withdraw_success";
        public const string WithdrawFailed = "withdraw_failed";
        public const string WithdrawRecord = "withdraw_record";

        public const string ActivityWithdraw = "activity_withdraw";
        public const string ActivityLuckyBonus = "activity_luckybonus";

        // Ad funnel events are fired by the native ad SDK; names/levels kept here for reference.
        public const string AdRequestFailed = "ad_request_failed";
        public const string AdUserShow = "ad_user_show";
        public const string AdShowError = "ad_show_error";
        public const string AdClick = "ad_click";
        public const string AdPkWin = "ad_pkwin";
        public const string AdReward = "ad_reward";
        public const string AdClose = "ad_close";
        public const string AdLanding = "ad_landing";
        public const string AdICloseShow = "ad_iclose_show";
        public const string AdICloseClick = "ad_iclose_click";
    }

    /// <summary>Product ad_scene enum from 广告事件 sheet.</summary>
    public static class AdScenes
    {
        public const string PassLevelRewardNormal = "passlevel_reward1";
        public const string PassLevelRewardMulti = "passlevel_reward2";
        public const string BombProp = "boom_prop";
        public const string HammerProp = "hammer_prop";
        public const string UpgradeProp = "upgrade_prop";
        public const string LuckyBonusNormal = "lucky_bonus1";
        public const string LuckyBonusMulti = "lucky_bonus2";
        public const string SpeedUp = "speed_up";
        public const string LevelRevive = "level_revive";
    }
}
