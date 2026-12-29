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
        /// Withdraw 按钮文案: 等级要求阶段显示已完成等级、当前等级、可提取等级与小等级进度要求;
        /// 获取资格阶段显示剩余时长 + "to withdraw all"; 身份验证阶段显示剩余金额 + "left to withdraw
        /// all"; 任一阶段完成后统一显示 Withdraw Now.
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
                        "Lv {0}/{1} · {2} merges to Lv {3} · Sub-level {4}/{5}",
                        display.PlayerLevel,
                        display.TargetLevel,
                        display.MergesToNextLevel,
                        display.PlayerLevel + 1,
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
        /// 升级要求时显示当前/可提取等级、小等级进度与已完成实际等级; 获取资格时显示剩余时长 + to withdraw all;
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
                        string.Format(CultureInfo.InvariantCulture, "Lv {0}/{1} · Sub-level {2}/{3}", display.PlayerLevel, display.TargetLevel, display.SubLevelIndex, display.SubLevelCount),
                        string.Format(CultureInfo.InvariantCulture, "Actual {0:F1}/{1:F0}", display.ActualLevel, display.TargetActualLevel));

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

        /// <summary>
        /// 关卡开始提示内容随阶段: 剩余等级数 / 剩余时间 / 剩余金额 + "left to withdraw all instantly";
        /// 阶段完成时显示 You can now withdraw cash.
        /// </summary>
        public static string GetLevelStartHint(WithdrawController withdraw, in LevelDisplayInfo display)
        {
            switch (withdraw.Stage)
            {
                case WithdrawStage.LevelRequirement:
                    if (withdraw.IsLevelRequirementMet)
                    {
                        return LevelComplete;
                    }

                    return Plural(display.LevelsLeft, "level") + " left to withdraw all instantly";

                case WithdrawStage.Eligibility:
                    if (withdraw.IsEligibilityMet)
                    {
                        return LevelComplete;
                    }

                    return Plural((int)Math.Ceiling(withdraw.DisplayMinutesRemaining), "min") + " left to withdraw all instantly";

                case WithdrawStage.IdentityVerification:
                    if (withdraw.IsIdentityMet)
                    {
                        return LevelComplete;
                    }

                    return FormatCash(withdraw.RemainingIdentityAmount) + " left to withdraw all instantly";

                default:
                    return "Withdrawal in review";
            }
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
