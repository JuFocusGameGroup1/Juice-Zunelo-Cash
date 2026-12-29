namespace JuiceZuneloCash.Core.Analytics
{
    /// <summary>Provisional event names, to be reconciled with《网赚果汁合成_埋点文档》.</summary>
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
    }
}
