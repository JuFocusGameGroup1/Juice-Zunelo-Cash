using JuiceZuneloCash.Core.Items;
using JuiceZuneloCash.Presentation;

namespace JuiceZuneloCash.Runtime.Board
{
    /// <summary>把现有 BoardController 适配为纯 C# 的 IBoardControl 接口，供 Presenter 调用而不反向依赖具体棋盘类。</summary>
    public sealed class BoardControlAdapter : IBoardControl
    {
        private readonly BoardController _board;

        public BoardControlAdapter(BoardController board)
        {
            _board = board;
        }

        public ItemType? TargetingItem => _board.TargetingItem;
        public bool IsBombArmed => _board.IsBombArmed;
        public void SetPaused(bool paused) => _board.SetPaused(paused);
        public void CancelTargeting() => _board.CancelTargeting();
        public bool ArmBomb() => _board.ArmBomb();
        public void DisarmBomb() => _board.DisarmBomb();
        public bool BeginTargeting(ItemType item) => _board.BeginTargeting(item);
        public void ClearBoard() => _board.ClearBoard();
        public int PerformRevive() => _board.PerformRevive();
    }
}
