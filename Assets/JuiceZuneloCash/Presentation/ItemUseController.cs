using JuiceZuneloCash.Core.Ad;
using JuiceZuneloCash.Core.Items;
using JuiceZuneloCash.Core.Services;
using JuiceZuneloCash.Core.Session;

namespace JuiceZuneloCash.Presentation
{
    public enum ItemClickOutcome
    {
        None = 0,
        DisarmedBomb,
        ArmedBomb,
        StartedTargeting,
        CancelledTargeting,
        StartedRewardedRefill,
    }

    /// <summary>
    /// 道具点击业务规则（从 GameUI 抽离）：炸弹开关/0库存看广告、锤子与升级的瞄准开关、0库存直接看广告。
    /// 道具入包后由 Inventory.Changed 事件驱动 HudStatePresenter 自动刷新 UI，不在这里手动刷界面或弹窗/toast。
    /// </summary>
    public static class ItemUseController
    {
        public static ItemClickOutcome HandleClick(GameSession session, IBoardControl board, IAdService ads, ItemType type)
        {
            if (type == ItemType.Bomb)
            {
                if (board.IsBombArmed)
                {
                    board.DisarmBomb();
                    return ItemClickOutcome.DisarmedBomb;
                }

                if (!session.Inventory.HasAny(type))
                {
                    StartRewardedRefill(session, ads, type);
                    return ItemClickOutcome.StartedRewardedRefill;
                }

                board.ArmBomb();
                return ItemClickOutcome.ArmedBomb;
            }

            if (!session.Inventory.HasAny(type))
            {
                StartRewardedRefill(session, ads, type);
                return ItemClickOutcome.StartedRewardedRefill;
            }

            if (board.TargetingItem == type)
            {
                board.CancelTargeting();
                return ItemClickOutcome.CancelledTargeting;
            }

            board.BeginTargeting(type);
            return ItemClickOutcome.StartedTargeting;
        }

        public static ItemClickOutcome HandleAddClick(GameSession session, IAdService ads, ItemType type)
        {
            StartRewardedRefill(session, ads, type);
            return ItemClickOutcome.StartedRewardedRefill;
        }

        private static void StartRewardedRefill(GameSession session, IAdService ads, ItemType item)
        {
            ads.ShowRewarded(completed =>
            {
                session.Ads.NotifyAdShown(AdType.Rewarded);
                if (completed)
                {
                    session.GrantItem(item);
                }
            });
        }
    }
}
