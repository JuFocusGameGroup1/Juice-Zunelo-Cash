using JuiceZuneloCash.Core.Items;
using JuiceZuneloCash.Core.Session;
using JuiceZuneloCash.Core.Withdraw;

namespace JuiceZuneloCash.Presentation
{
    /// <summary>Model → HUD ViewState 的唯一映射处，集中所有显示格式化与显隐规则。</summary>
    public static class HudSnapshotMapper
    {
        public const int ChainTiers = 16;

        public static HudViewState Map(GameSession session)
        {
            WithdrawController withdraw = session.Withdraw;
            LevelDisplayInfo display = session.GetLevelDisplay();
            bool withdrawReady = withdraw.IsStageRequirementMet && withdraw.Stage != WithdrawStage.Review;
            // Bubble 只在当前阶段可提现（Withdraw Now）时显示，其余阶段一律隐藏。
            WithdrawCopy.BubbleState bubble = withdrawReady
                ? new WithdrawCopy.BubbleState(true, WithdrawCopy.WithdrawNow, string.Empty)
                : new WithdrawCopy.BubbleState(false, string.Empty, string.Empty);

            var state = new HudViewState
            {
                CashText = WithdrawCopy.FormatCash(session.Wallet.Balance),
                WithdrawButtonText = withdrawReady ? WithdrawCopy.WithdrawNow : "Withdraw",
                ShowWithdrawDot = withdrawReady,
                // LevelBar 遵从文档第3条: 实际玩家等级与升级进度; LevelBadge/Target 遵从 8.1 提现等级映射.
                LevelBarFill = (float)session.Levels.ProgressToNextLevel,
                SubLevelExpFill = (float)display.SubLevelFill,
                LevelText = "Level " + session.Levels.Level,
                BadgeLevelText = display.Level.ToString(),
                BadgeTargetText = display.TargetLevel.ToString(),
                IsFirstBigLevel = display.Level == 1,
                LittleText = display.SubLevelIndex + "/" + display.SubLevelCount,
                ActualPlayerLevel = display.ActualPlayerLevel,
                MergesToNextLevel = display.MergesToNextLevel,
                BubbleState = bubble,
                BubbleSignature = withdraw.Stage + "|" + bubble.Visible,
                NextTier = session.Dispenser.NextTier,
                Chain = new HudChainItem[ChainTiers],
                Items = new HudItemSlot[ItemTypes.Count]
            };

            for (int i = 0; i < ChainTiers; i++)
            {
                int tier = i + 1;
                double reward = session.Config.Merge.GetTierReward(tier);
                bool rewarded = reward > 0d;
                state.Chain[i] = new HudChainItem(
                    tier,
                    session.Chain.IsUnlocked(tier),
                    rewarded ? WithdrawCopy.FormatCash(reward) : string.Empty,
                    rewarded);
            }

            for (int i = 0; i < ItemTypes.Count && i < state.Items.Length; i++)
            {
                int count = session.Inventory.GetCount(ItemTypes.All[i]);
                state.Items[i] = new HudItemSlot(count);
            }

            return state;
        }
    }
}
