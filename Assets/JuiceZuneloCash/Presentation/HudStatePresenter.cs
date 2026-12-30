using System;
using JuiceZuneloCash.Core.Items;
using JuiceZuneloCash.Core.Session;
using JuiceZuneloCash.Core.Withdraw;

namespace JuiceZuneloCash.Presentation
{
    /// <summary>
    /// HUD Presenter：集中订阅 GameSession 的领域事件，合并成只读快照推给 IHudView。
    /// 订阅与注销成对集中在类内（Dispose），不再散在 GameUI 的手工 Subscribe/Detach 列表里；
    /// 订阅 session.Merged 保证棋盘合成与作弊器直接调 session.OnMerge 都能即时刷新经验/等级。
    /// </summary>
    public sealed class HudStatePresenter : IDisposable
    {
        private const float LiveRefreshSeconds = 1f;

        private readonly GameSession _session;
        private IHudView _view;
        private bool _disposed;
        private bool _dispatching;
        private bool _refreshAgain;
        private float _liveTimer;

        public HudStatePresenter(GameSession session, IHudView view)
        {
            _session = session ?? throw new ArgumentNullException(nameof(session));
            _view = view;
            Subscribe();
            RefreshNow();
        }

        public void SetView(IHudView view)
        {
            _view = view;
            RefreshNow();
        }

        public void RefreshNow()
        {
            if (_disposed || _view == null)
            {
                return;
            }

            if (_dispatching)
            {
                _refreshAgain = true;
                return;
            }

            _dispatching = true;
            int guard = 0;
            try
            {
                do
                {
                    _refreshAgain = false;
                    _view.ApplyHud(HudSnapshotMapper.Map(_session));
                    guard++;
                }
                while (_refreshAgain && guard < 4);
            }
            finally
            {
                _dispatching = false;
            }
        }

        public void Tick(float deltaSeconds)
        {
            if (_disposed)
            {
                return;
            }

            _liveTimer += deltaSeconds;
            if (_liveTimer >= LiveRefreshSeconds)
            {
                _liveTimer = 0f;
                RefreshNow();
            }
        }

        private void Subscribe()
        {
            _session.Merged += OnMerged;
            _session.Levels.LevelChanged += OnLevelChanged;
            _session.Wallet.Changed += OnSimpleChanged;
            _session.Inventory.Changed += OnInventoryChanged;
            _session.Dispenser.Changed += OnSimpleChanged;
            _session.Withdraw.ProgressChanged += OnSimpleChanged;
            _session.Withdraw.MethodChanged += OnSimpleChanged;
            _session.Withdraw.StageChanged += OnStageChanged;
            _session.Withdraw.ReviewSubmitted += OnReviewChanged;
            _session.Withdraw.ReviewFailed += OnReviewChanged;
            _session.Withdraw.ReviewCompleted += OnReviewChanged;
        }

        private void Unsubscribe()
        {
            _session.Merged -= OnMerged;
            _session.Levels.LevelChanged -= OnLevelChanged;
            _session.Wallet.Changed -= OnSimpleChanged;
            _session.Inventory.Changed -= OnInventoryChanged;
            _session.Dispenser.Changed -= OnSimpleChanged;
            _session.Withdraw.ProgressChanged -= OnSimpleChanged;
            _session.Withdraw.MethodChanged -= OnSimpleChanged;
            _session.Withdraw.StageChanged -= OnStageChanged;
            _session.Withdraw.ReviewSubmitted -= OnReviewChanged;
            _session.Withdraw.ReviewFailed -= OnReviewChanged;
            _session.Withdraw.ReviewCompleted -= OnReviewChanged;
        }

        private void OnMerged(MergeReport report) => RefreshNow();
        private void OnLevelChanged(int level) => RefreshNow();
        private void OnInventoryChanged(ItemType item) => RefreshNow();
        private void OnSimpleChanged() => RefreshNow();
        private void OnStageChanged(WithdrawStage from, WithdrawStage to) => RefreshNow();
        private void OnReviewChanged(ReviewEntry entry) => RefreshNow();

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            Unsubscribe();
            _view = null;
        }
    }
}
