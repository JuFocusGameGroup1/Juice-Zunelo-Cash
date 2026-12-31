using JuiceZuneloCash.Core.Withdraw;

namespace JuiceZuneloCash.Presentation
{
    /// <summary>合成链单个档位的只读展示数据；View 根据 Tier 与 IsUnlocked 选图，不接触 Model。</summary>
    public readonly struct HudChainItem
    {
        public readonly int Tier;
        public readonly bool IsUnlocked;
        public readonly string RewardText;
        public readonly bool HasReward;

        public HudChainItem(int tier, bool isUnlocked, string rewardText, bool hasReward)
        {
            Tier = tier;
            IsUnlocked = isUnlocked;
            RewardText = rewardText ?? string.Empty;
            HasReward = hasReward;
        }
    }

    /// <summary>底部单个道具槽的只读展示数据。</summary>
    public readonly struct HudItemSlot
    {
        public readonly int Count;
        public readonly bool HasCount;
        public readonly string CountText;

        public HudItemSlot(int count)
        {
            Count = count;
            HasCount = count > 0;
            CountText = count.ToString();
        }
    }

    /// <summary>
    /// 主界面 HUD 的只读状态快照（纯 C#，不含 UnityEngine 对象）。
    /// View 只负责 ApplyHud 写入控件；所有文案与数值格式化集中在 HudSnapshotMapper。
    /// </summary>
    public sealed class HudViewState
    {
        public string CashText;
        public string WithdrawButtonText;
        public bool ShowWithdrawDot;

        public float LevelBarFill;
        public float SubLevelExpFill;
        public string LevelText;
        public string BadgeLevelText;
        public string BadgeTargetText;
        public bool IsFirstBigLevel;
        public bool IsTargetBigLevel;
        public string LittleText;
        public bool ShowLittleProgress;
        public int ActualPlayerLevel;
        public int MergesToNextLevel;

        public WithdrawCopy.BubbleState BubbleState;
        public string BubbleSignature;

        public HudChainItem[] Chain;
        public int NextTier;
        public HudItemSlot[] Items;
    }
}
