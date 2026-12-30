using System;
using System.Globalization;

namespace JuiceZuneloCash.Core.Withdraw
{
    /// <summary>
    /// Player-facing strings that depend on the withdrawal stage (doc §五). Kept here so the
    /// rules behind the copy are testable and every UI (debug panel now, real UI later) shares them.
    /// </summary>
    public static class WithdrawCopy
    {
        public const string WithdrawNow = "Withdraw Now";

        public const string LevelComplete = "You can now withdraw cash.";

        /// <summary>提现栏标题随阶段: Exchange Cash / Obtaining eligibility... / Verifying Identity...</summary>
        public static string GetStageTitle(WithdrawStage stage)
        {
            switch (stage)
            {
                case WithdrawStage.Eligibility: return "Obtaining eligibility...";
                case WithdrawStage.IdentityVerification: return "Verifying Identity...";
                case WithdrawStage.Review: return "Processing withdrawal...";
                default: return "Exchange Cash";
            }
        }

        /// <summary>
        /// 提现进度按钮文案: 等级要求阶段显示换算后的当前/目标大等级与小进度;
        /// 获取资格阶段显示剩余时长 + "to withdraw all"; 身份验证阶段显示剩余金额 + "left to withdraw
        /// all"; 当前阶段条件达成时统一显示 Withdraw Now.
        /// </summary>
        public static string GetWithdrawButtonText(
            WithdrawController withdraw,
            in LevelDisplayInfo display,
            double availableCash)
        {
            switch (withdraw.Stage)
            {
                case WithdrawStage.LevelRequirement:
                    if (withdraw.IsLevelRequirementMet)
                    {
                        return WithdrawNow;
                    }

                    return string.Format(
                        CultureInfo.InvariantCulture,
                        "Lv {0}/{1} · Sub-level {2}/{3}",
                        display.Level,
                        display.TargetLevel,
                        display.SubLevelIndex,
                        display.SubLevelCount);

                case WithdrawStage.Eligibility:
                    if (withdraw.IsEligibilityMet)
                    {
                        return WithdrawNow;
                    }

                    return string.Format(
                        CultureInfo.InvariantCulture,
                        "{0} min to withdraw all",
                        (int)Math.Ceiling(withdraw.DisplayMinutesRemaining));

                case WithdrawStage.IdentityVerification:
                    if (withdraw.IsIdentityMet)
                    {
                        return WithdrawNow;
                    }

                    return string.Format(
                        CultureInfo.InvariantCulture,
                        "{0} left to withdraw all",
                        FormatCash(withdraw.RemainingIdentityAmount));

                default:
                    return string.Format(
                        CultureInfo.InvariantCulture,
                        "Withdraw {0}",
                        FormatCash(availableCash));
            }
        }

        public struct BubbleState
        {
            public bool Visible;
            public string Line1;
            public string Line2;

            public BubbleState(bool visible, string line1, string line2)
            {
                Visible = visible;
                Line1 = line1;
                Line2 = line2;
            }
        }

        /// <summary>
        /// 主界面 Bubble (剩余进度提示, doc 第9节 关卡界面-提现-剩余进度提示):
        /// 升级要求时显示换算后的当前/目标大等级、小进度与剩余大等级数; 获取资格时显示剩余时长 + to withdraw all;
        /// 身份验证时显示剩余金额 + left to withdraw all; 当前阶段条件达成时统一显示 Withdraw Now;
        /// 进入提取审核 (Review) 后隐藏 Bubble。
        /// </summary>
        public static BubbleState GetBubbleState(WithdrawController withdraw, in LevelDisplayInfo display)
        {
            switch (withdraw.Stage)
            {
                case WithdrawStage.LevelRequirement:
                    if (withdraw.IsLevelRequirementMet)
                    {
                        return new BubbleState(true, WithdrawNow, string.Empty);
                    }

                    return new BubbleState(
                        true,
                        string.Format(CultureInfo.InvariantCulture, "Lv {0}/{1} · Sub-level {2}/{3}", display.Level, display.TargetLevel, display.SubLevelIndex, display.SubLevelCount),
                        Plural(display.LevelsLeft, "level") + " left");

                case WithdrawStage.Eligibility:
                    if (withdraw.IsEligibilityMet)
                    {
                        return new BubbleState(true, WithdrawNow, string.Empty);
                    }

                    int minutes = (int)Math.Ceiling(withdraw.DisplayMinutesRemaining);
                    return new BubbleState(
                        true,
                        string.Format(CultureInfo.InvariantCulture, minutes == 1 ? "{0} minute to" : "{0} minutes to", minutes),
                        "withdraw all");

                case WithdrawStage.IdentityVerification:
                    if (withdraw.IsIdentityMet)
                    {
                        return new BubbleState(true, WithdrawNow, string.Empty);
                    }

                    return new BubbleState(true, FormatCash(withdraw.RemainingIdentityAmount) + " left to", "withdraw all");

                default:
                    return new BubbleState(false, string.Empty, string.Empty);
            }
        }

        public const string LevelStartHintTail = "left to withdraw all instantly";

        /// <summary>当前提现阶段的目标是否已达成（对齐 Casual LevelStartNode 的 CanWithdraw）。</summary>
        public static bool IsLevelStartHintReady(WithdrawController withdraw)
        {
            switch (withdraw.Stage)
            {
                case WithdrawStage.LevelRequirement: return withdraw.IsLevelRequirementMet;
                case WithdrawStage.Eligibility: return withdraw.IsEligibilityMet;
                default: return withdraw.IsIdentityMet;
            }
        }

        /// <summary>
        /// 关卡开始提示的目标数值行（对齐 Casual LevelStartNode.remainingLabel）:
        /// 等级阶段 "Level {n}"、时长阶段 "{m} minutes"、身份金额阶段剩余金额；目标已达成时为空串。
        /// </summary>
        public static string GetLevelStartHintTarget(WithdrawController withdraw, in LevelDisplayInfo display)
        {
            if (IsLevelStartHintReady(withdraw))
            {
                return string.Empty;
            }

            switch (withdraw.Stage)
            {
                case WithdrawStage.LevelRequirement:
                    // 对齐 Casual TargetMainLevel - Max(cycleStartMainLevel, MainLevel - 1)；
                    // JZC 表2 的 display.Level 起点为 LevelStageStartBigLevel（比 Casual 的 MainLevel 小 1）。
                    int remainingBig = withdraw.IsFirstWithdrawal
                        ? display.TargetLevel - (display.Level - 1)
                        : display.TargetLevel - display.Level;
                    return string.Format(CultureInfo.InvariantCulture, "Level {0}", Math.Max(0, remainingBig));

                case WithdrawStage.Eligibility:
                    int minutes = (int)Math.Ceiling(Math.Max(0, withdraw.DisplayMinutesRemaining - 1e-6));
                    return string.Format(CultureInfo.InvariantCulture, "{0} minutes", minutes);

                default:
                    return FormatCash(withdraw.RemainingIdentityAmount);
            }
        }

        /// <summary>
        /// 关卡开始提示文案（对齐 Casual LevelStartNode）：目标数值 + "left to withdraw all instantly"；
        /// 阶段目标达成时显示 You can now withdraw cash.
        /// </summary>
        public static string GetLevelStartHint(WithdrawController withdraw, in LevelDisplayInfo display)
        {
            return IsLevelStartHintReady(withdraw)
                ? LevelComplete
                : GetLevelStartHintTarget(withdraw, display) + " " + LevelStartHintTail;
        }

        /// <summary>"Earn $1,000 more to verify your identity."</summary>
        public static string GetIdentityTransitionText(double remaining)
        {
            return "Earn " + FormatCash(remaining) + " more to verify your identity.";
        }

        /// <summary>"Play online for 60 minutes to unlock early eligibility".</summary>
        public static string GetEligibilityTransitionText(double targetMinutes)
        {
            return "Play online for " + (int)Math.Ceiling(targetMinutes) + " minutes to unlock early eligibility";
        }

        /// <summary>$1,000 for whole amounts, $1,234.50 otherwise.</summary>
        public static string FormatCash(double amount)
        {
            return "$" + FormatAmount(amount);
        }

        /// <summary>FormatCash without the sign: 1,000 or 1,234.50 (for "$+20" on the reward popups).</summary>
        public static string FormatAmount(double amount)
        {
            string format = Math.Abs(amount - Math.Round(amount)) < 1e-9 ? "N0" : "N2";
            return amount.ToString(format, CultureInfo.InvariantCulture);
        }

        private static string Plural(int count, string noun)
        {
            return count + " " + (count == 1 ? noun : noun + "s");
        }
    }
}
