using JuiceZuneloCash.Core.Items;

namespace JuiceZuneloCash.Presentation
{
    /// <summary>Presenter 需要的棋盘控制能力窄接口（纯 C# 签名，不依赖 UnityEngine 或 BoardController 具体类）。</summary>
    public interface IBoardControl
    {
        ItemType? TargetingItem { get; }
        bool IsBombArmed { get; }
        void SetPaused(bool paused);
        void CancelTargeting();
        bool ArmBomb();
        void DisarmBomb();
        bool BeginTargeting(ItemType item);
        void ClearBoard();
        int PerformRevive();
    }
}
