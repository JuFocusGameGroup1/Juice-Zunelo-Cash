using System;
using System.Collections.Generic;
using JuiceZuneloCash.Core.Ad;
using JuiceZuneloCash.Core.Analytics;
using JuiceZuneloCash.Core.Configuration;
using JuiceZuneloCash.Core.Dispenser;
using JuiceZuneloCash.Core.Economy;
using JuiceZuneloCash.Core.Items;
using JuiceZuneloCash.Core.Progression;
using JuiceZuneloCash.Core.Random;
using JuiceZuneloCash.Core.Save;
using JuiceZuneloCash.Core.Services;
using JuiceZuneloCash.Core.Withdraw;

namespace JuiceZuneloCash.Core.Session
{
    /// <summary>
    /// Use-case facade over the rule objects: the board and the UI only talk to this.
    /// Pure logic — no Unity types — so the whole game can be simulated in tests.
    /// </summary>
    public sealed class GameSession
    {
        private readonly ISaveRepository _repository;
        private readonly IAnalytics _analytics;
        private readonly Queue<PendingReward> _pending = new Queue<PendingReward>();
        private int _reviewFailures;
        private bool _dirty;

        private GameSession(GameConfig config, IRandom random, IClock clock, ISaveRepository repository, IAnalytics analytics)
        {
            Config = config;
            Random = random;
            Clock = clock;
            _repository = repository;
            _analytics = analytics;

            Wallet = new Wallet(config.Economy.CashDecimals);
            Rewards = new RewardCalculator(config, random);
            Levels = new LevelProgress(config.Level);
            Lucky = new LuckyBonusTracker(config.LuckyBonus);
            Chain = new MergeChainState(config.Merge);
            Inventory = new Inventory(config.Items);
            Dispenser = new ElementDispenser(config.Dispenser, random);
            Withdraw = new WithdrawController(config.Withdraw, clock);
            Ads = new AdPolicy(config.Ads, clock);

            // 提取失败: the locked cash goes back to the available balance.
            Withdraw.ReviewFailed += OnReviewFailed;
            Chain.TierUnlocked += tier => _analytics.Track(AnalyticsEvents.TierUnlock, "tier", tier);
            Levels.LevelChanged += _ => SyncAnalyticsContext();
            Withdraw.StageChanged += (_, __) => SyncAnalyticsContext();
        }

        private void SyncAnalyticsContext()
        {
            if (_analytics is IAnalyticsUserContext userContext)
            {
                userContext.UserLevel = Levels.Level;
                userContext.LevelId = GetLevelDisplay().Level;
            }
        }

        public WithdrawAnalyticsState WithdrawAnalytics { get; private set; } = new WithdrawAnalyticsState();

        /// <summary>
        /// Builds a session from the stored save, or a fresh one when there is none (or
        /// <paramref name="ignoreSave"/> is set, which also drops the old save).
        /// </summary>
        public static GameSession Start(
            GameConfig config,
            IRandom random,
            IClock clock,
            ISaveRepository repository,
            IAnalytics analytics,
            bool ignoreSave = false)
        {
            var session = new GameSession(config, random, clock, repository, analytics);

            SaveData data = ignoreSave ? null : repository.Load();
            if (data != null)
            {
                session.Apply(data);
            }
            else
            {
                session.IsFresh = true;
                if (ignoreSave)
                {
                    repository.Delete();
                }
            }

            session.Withdraw.NotifyPlayerLevel(session.Levels.Level);
            session.Dispenser.Refill(false);
            session.SyncAnalyticsContext();
            session._analytics.Track(AnalyticsEvents.GameStart, "fresh", session.IsFresh, "stage", session.Withdraw.Stage.ToString());
            return session;
        }

        public GameConfig Config { get; }

        public IRandom Random { get; }

        public IClock Clock { get; }

        public Wallet Wallet { get; }

        public RewardCalculator Rewards { get; }

        public LevelProgress Levels { get; }

        public LuckyBonusTracker Lucky { get; }

        public MergeChainState Chain { get; }

        public Inventory Inventory { get; }

        public ElementDispenser Dispenser { get; }

        public WithdrawController Withdraw { get; }

        public AdPolicy Ads { get; }

        public SessionSettings Settings { get; private set; } = new SessionSettings();

        /// <summary>教学界面 (Earning Tips) shown at least once.</summary>
        public bool TutorialShown { get; set; }

        /// <summary>True when no save existed when the session started.</summary>
        public bool IsFresh { get; private set; }

        public bool IsDirty => _dirty;

        public int PendingRewardCount => _pending.Count;

        // ---- Events ----------------------------------------------------------

        public event Action<MergeReport> Merged;

        public event Action<int> UpgradedByItem;

        /// <summary>A popup reward is waiting (lucky bonus is queued before the level-up it coincides with).</summary>
        public event Action<PendingReward> PendingRewardAdded;

        /// <summary>The head of the popup queue changed (claimed or amounts rolled).</summary>
        public event Action PendingQueueChanged;

        public event Action<ClaimResult> RewardClaimed;

        public event Action<ItemType> ItemUsed;

        /// <summary>One of the three interstitial scenarios happened; the runtime decides whether to show it.</summary>
        public event Action<InterstitialTrigger> InterstitialTriggered;

        public event Action Revived;

        public event Action<bool> Restarted;

        // ---- Gameplay --------------------------------------------------------

        /// <summary>
        /// Called by the board after two elements merged. <paramref name="resultingTier"/> is the
        /// tier of the created element, or MaxTier + 1 when two max-tier elements vanished.
        /// </summary>
        public MergeReport OnMerge(int resultingTier)
        {
            bool vanished = resultingTier > Config.Merge.MaxTier;
            int rewardedTier = Math.Min(resultingTier, Config.Merge.MaxTier);
            double cashReward = rewardedTier >= Config.Merge.FirstRewardedTier
                ? Rewards.Round(Config.Merge.GetTierReward(rewardedTier))
                : 0;

            int unlockedTier = 0;
            if (!vanished && Chain.Unlock(resultingTier))
            {
                unlockedTier = resultingTier;
            }

            if (cashReward > 0)
            {
                Wallet.Credit(cashReward);
                _analytics.Track(AnalyticsEvents.GameBalanceAdd,
                    "game_free_balance_num", cashReward, "game_free_balance_after", Wallet.Balance,
                    "reason", "merge_cash", "sub_reason", "tier_" + rewardedTier);
            }

            IReadOnlyList<int> levelsGained = Levels.AddMerges(1);
            bool luckyTriggered = Lucky.RegisterMerge(Levels.Level);
            if (levelsGained.Count > 0)
            {
                Lucky.RegisterLevelUp();
                Withdraw.NotifyPlayerLevel(Levels.Level);
            }
            SyncAnalyticsContext();

            // 若与升级结算界面同时触发，先弹幸运加成弹窗，再弹升级结算界面.
            if (luckyTriggered)
            {
                Enqueue(PendingReward.ForLuckyBonus());
            }

            for (int i = 0; i < levelsGained.Count; i++)
            {
                Enqueue(PendingReward.ForLevelUp(levelsGained[i]));
                _analytics.Track(AnalyticsEvents.LevelUp, "level", levelsGained[i], "merges", Levels.MergeCount);
            }

            var report = new MergeReport(
                Levels.MergeCount,
                Levels.Level,
                resultingTier,
                vanished,
                cashReward,
                unlockedTier,
                levelsGained,
                luckyTriggered);

            _analytics.Track(AnalyticsEvents.Merge,
                "tier", resultingTier, "vanished", vanished, "cash", cashReward, "level", Levels.Level);
            MarkDirty();
            Merged?.Invoke(report);
            return report;
        }

        /// <summary>
        /// 升级道具: the element becomes one tier higher. Not a merge — no merge count, no cash —
        /// but the new tier shows up on the board, so the chain unlocks it.
        /// </summary>
        public bool OnUpgradeItem(int fromTier, out int newTier)
        {
            newTier = fromTier + 1;
            if (fromTier < 1 || newTier > Chain.MaxTier)
            {
                return false;
            }

            Chain.Unlock(newTier);
            MarkDirty();
            UpgradedByItem?.Invoke(newTier);
            return true;
        }

        /// <summary>
        /// Head of the popup queue. Amounts are rolled the first time a reward is looked at, using
        /// the identity-verification bands while that stage is running.
        /// </summary>
        public PendingReward PeekPendingReward()
        {
            if (_pending.Count == 0)
            {
                return null;
            }

            PendingReward head = _pending.Peek();
            if (!head.Materialized)
            {
                double adAmount;
                if (Withdraw.Stage == WithdrawStage.IdentityVerification && !Withdraw.IsIdentityMet)
                {
                    adAmount = Rewards.RollIdentityAmount(Withdraw.IdentityProgress);
                }
                else if (head.Kind == PendingRewardKind.LuckyBonus)
                {
                    adAmount = Rewards.RollLuckyBonusAmount();
                }
                else
                {
                    adAmount = Rewards.RollLevelUpAmount(head.Level);
                }

                head.AdAmount = Rewards.Round(adAmount);
                head.NoAdAmount = Rewards.GetNoAdAmount(adAmount);
                head.Materialized = true;
                PendingQueueChanged?.Invoke();
            }

            return head;
        }

        /// <summary>
        /// Claim All (watchAd) or Only Claim (no ad, 1/10). Popping the normal reward on a
        /// settlement screen is one of the three interstitial scenarios.
        /// </summary>
        public ClaimResult ClaimPendingReward(bool watchAd)
        {
            return ClaimPendingReward(PeekPendingReward(), watchAd);
        }

        /// <summary>
        /// 领取指定实例的待领奖励（若已不在队列中则返回 null 不重复发放）。
        /// 弹窗绑定实例领取，避免“关窗先弹下一个、后领钱”造成的队列与弹窗错位。
        /// </summary>
        public ClaimResult ClaimPendingReward(PendingReward target, bool watchAd)
        {
            if (target == null || !_pending.Contains(target))
            {
                return null;
            }

            if (!target.Materialized)
            {
                PeekPendingReward();
            }

            if (ReferenceEquals(PeekPendingReward(), target))
            {
                _pending.Dequeue();
            }
            else
            {
                var remaining = new Queue<PendingReward>();
                foreach (PendingReward item in _pending)
                {
                    if (!ReferenceEquals(item, target))
                    {
                        remaining.Enqueue(item);
                    }
                }

                _pending.Clear();
                foreach (PendingReward item in remaining)
                {
                    _pending.Enqueue(item);
                }
            }

            PendingReward reward = target;

            double amount = Rewards.Round(watchAd ? reward.AdAmount : reward.NoAdAmount);
            Wallet.Credit(amount);
            _analytics.Track(AnalyticsEvents.GameBalanceAdd,
                "game_free_balance_num", amount, "game_free_balance_after", Wallet.Balance,
                "reason", "level_reward", "sub_reason", reward.Kind == PendingRewardKind.LuckyBonus ? "lucky_bonus" : "level_up");
            double counted = Withdraw.RegisterIdentityProgress(amount);

            PendingQueueChanged?.Invoke();
            if (!watchAd)
            {
                InterstitialTriggered?.Invoke(InterstitialTrigger.RewardClaimedWithoutAd);
            }

            var result = new ClaimResult(reward, watchAd, amount, counted);
            _analytics.Track(AnalyticsEvents.RewardClaim,
                "kind", reward.Kind.ToString(), "level", reward.Level, "ad", watchAd, "amount", amount);
            if (reward.Kind == PendingRewardKind.LuckyBonus)
            {
                _analytics.Track(AnalyticsEvents.LuckyBonus, "ad", watchAd, "amount", amount);
            }

            Save();
            RewardClaimed?.Invoke(result);
            return result;
        }

        public bool TryUseItem(ItemType type)
        {
            if (!Inventory.TryUse(type))
            {
                return false;
            }

            _analytics.Track(AnalyticsEvents.ItemUse, "item", type.ToString(), "left", Inventory.GetCount(type));
            Save();
            ItemUsed?.Invoke(type);
            return true;
        }

        /// <summary>用完后可看激励视频获取，每次获取一个.</summary>
        public void GrantItem(ItemType type)
        {
            Inventory.Add(type, Config.Items.RefillPerAd);
            _analytics.Track(AnalyticsEvents.ItemRefill,
                "item", type.ToString(), "num", Config.Items.RefillPerAd, "left", Inventory.GetCount(type));
            Save();
        }

        public void NotifyRevived()
        {
            _analytics.Track(AnalyticsEvents.Revive);
            Revived?.Invoke();
        }

        /// <summary>重新开始会清除桌面所有元素. Both restart paths are interstitial scenarios.</summary>
        public void NotifyRestart(bool afterFail)
        {
            Dispenser.Reset();
            Dispenser.Refill(false);
            _analytics.Track(AnalyticsEvents.Restart, "after_fail", afterFail);
            InterstitialTriggered?.Invoke(afterFail ? InterstitialTrigger.RestartAfterFail : InterstitialTrigger.ManualRestart);
            Save();
            Restarted?.Invoke(afterFail);
        }

        /// <summary>Feeds online play time into 阶段二 (累计在线游玩 60 分钟).</summary>
        public void AddPlaySeconds(double realSeconds)
        {
            Withdraw.AddPlaySeconds(realSeconds);
        }

        /// <summary>Call regularly: expires 7-day reviews. Returns true when a review just failed.</summary>
        public bool Tick()
        {
            int failuresBefore = _reviewFailures;
            Withdraw.Tick(Clock.UtcNow);
            return _reviewFailures != failuresBefore;
        }

        /// <summary>Level requirement / sub-level / 实际等级 numbers for the withdraw UI.</summary>
        public LevelDisplayInfo GetLevelDisplay()
        {
            return LevelDisplayMapper.Compute(Config.Withdraw, Withdraw, Levels);
        }

        // ---- Withdrawal ------------------------------------------------------

        public bool SetWithdrawMethod(string methodType, string accountName, string accountNumber)
        {
            Withdraw.SetMethod(new WithdrawMethod
            {
                MethodType = methodType ?? "",
                AccountName = accountName ?? "",
                AccountNumber = accountNumber ?? "",
            });
            _analytics.Track(AnalyticsEvents.WithdrawMethodSet, "type", methodType ?? "");
            Save();
            return Withdraw.HasWithdrawMethod;
        }

        /// <summary>
        /// Withdraw Now. Advances 阶段一→二 and 二→三; from 阶段三 it submits the whole available
        /// balance for review, which locks it (可用金额扣除提取中).
        /// </summary>
        public bool AdvanceWithdrawStage(out string reason)
        {
            reason = null;
            if (!Withdraw.HasWithdrawMethod)
            {
                reason = "withdraw method required";
                return false;
            }

            if (Withdraw.Stage == WithdrawStage.IdentityVerification)
            {
                double amount = Wallet.Available;
                ReviewEntry entry = Withdraw.SubmitForReview(amount);
                if (entry == null || !Wallet.TryLock(amount))
                {
                    reason = entry == null ? "identity verification not finished" : "no cash available";
                    return false;
                }

                _analytics.Track(AnalyticsEvents.ReviewSubmit, "amount", amount, "round", entry.Round,
                    "order_id", entry.Id, "bank_transfer", Withdraw.Method.MethodType);
                Save();
                return true;
            }

            if (!Withdraw.Advance())
            {
                reason = "stage requirement not met";
                return false;
            }

            _analytics.Track(AnalyticsEvents.WithdrawStageChange, "stage", Withdraw.Stage.ToString());
            Save();
            return true;
        }

        /// <summary>
        /// 原生 Android 回传提走后的最新余额（美元）时直接覆盖本地余额（对齐 Casual TxSuccessCallBack）。
        /// 返回本次减少的金额（正数表示发生了提现扣款，可用于埋点）。
        /// </summary>
        public double ApplyNativeBalanceFromNative(double nativeBalanceUsd)
        {
            double before = Wallet.Balance;
            Wallet.OverwriteFromNative(nativeBalanceUsd);
            double withdrawn = before - Wallet.Balance;
            if (withdrawn > 1e-9)
            {
                _analytics.Track(AnalyticsEvents.GameBalanceUse,
                    "game_free_balance_num", withdrawn, "game_free_balance_after", Wallet.Balance,
                    "reason", "withdraw", "sub_reason", "withdraw_success");
            }

            Save();
            return withdrawn;
        }

        /// <summary>提取界面按钮变更为看激励视频按钮: shortens the wait by 5 real minutes.</summary>
        public double ReduceEligibilityByAd()
        {
            double removed = Withdraw.ApplyRewardedTimeReduction();
            if (removed > 0)
            {
                _analytics.Track(AnalyticsEvents.WithdrawTimeReduce, "seconds", removed);
                Save();
            }

            return removed;
        }

        /// <summary>可点击记录继续提取审核: starts another 7-day countdown as a new history row.</summary>
        public bool ResubmitReview(string entryId)
        {
            if (!Withdraw.CanResubmit(entryId) || !Withdraw.TryGetEntry(entryId, out ReviewEntry failed))
            {
                return false;
            }

            if (!Wallet.TryLock(failed.Amount))
            {
                return false;
            }

            ReviewEntry entry = Withdraw.Resubmit(entryId);
            if (entry == null)
            {
                Wallet.Release(failed.Amount);
                return false;
            }

            _analytics.Track(AnalyticsEvents.ReviewResubmit, "amount", entry.Amount, "round", entry.Round,
                "order_id", entry.Id, "bank_transfer", Withdraw.Method.MethodType);
            Save();
            return true;
        }

        /// <summary>Future server hook; the documented flow never completes a review on its own.</summary>
        public bool CompleteReview(string entryId)
        {
            if (!Withdraw.TryGetEntry(entryId, out ReviewEntry entry) || entry.Status != ReviewStatus.Extracting)
            {
                return false;
            }

            if (!Withdraw.CompleteReview(entryId))
            {
                return false;
            }

            Wallet.ConfirmExtracted(entry.Amount);
            _analytics.Track(AnalyticsEvents.GameBalanceUse,
                "game_free_balance_num", entry.Amount, "game_free_balance_after", Wallet.Balance,
                "reason", "withdraw", "sub_reason", "withdraw_success");
            Withdraw.NotifyPlayerLevel(Levels.Level);
            _analytics.Track(AnalyticsEvents.ReviewSuccess, "amount", entry.Amount, "order_id", entry.Id);
            Save();
            return true;
        }

        private void OnReviewFailed(ReviewEntry entry)
        {
            _reviewFailures++;
            Wallet.Release(entry.Amount);
            _analytics.Track(AnalyticsEvents.ReviewFailed, "amount", entry.Amount, "round", entry.Round,
                "order_id", entry.Id, "bank_transfer", Withdraw.Method.MethodType);
            Save();
        }

        // ---- Settings / save -------------------------------------------------

        public void UpdateSettings(SessionSettings settings)
        {
            Settings.CopyFrom(settings);
            Save();
        }

        public void MarkCompleteTutorial()
        {
            if (TutorialShown)
            {
                return;
            }

            TutorialShown = true;
            _analytics.Track(AnalyticsEvents.TutorialComplete);
            Save();
        }

        public void MarkDirty()
        {
            _dirty = true;
        }

        public void Save()
        {
            _repository.Save(Capture());
            _dirty = false;
        }

        public void DeleteSave()
        {
            _repository.Delete();
        }

        private void Enqueue(PendingReward reward)
        {
            _pending.Enqueue(reward);
            MarkDirty();
            PendingRewardAdded?.Invoke(reward);
        }

        private SaveData Capture()
        {
            return new SaveData
            {
                SavedUtcTicks = Clock.UtcNow.Ticks,
                Balance = Wallet.Balance,
                Extracting = Wallet.Extracting,
                LifetimeEarned = Wallet.LifetimeEarned,
                MergeCount = Levels.MergeCount,
                LuckyMergesSinceTrigger = Lucky.MergesSinceLastTrigger,
                LuckyHasTriggered = Lucky.HasTriggered,
                UnlockedTiers = Chain.GetState(),
                PendingRewards = new List<PendingReward>(_pending),
                ItemCounts = Inventory.GetCounts(),
                DispenserQueue = Dispenser.GetQueue(),
                DispenserRecent = Dispenser.GetRecentTiers(),
                WithdrawStage = (int)Withdraw.Stage,
                WithdrawNativeModelVersion = 1,
                CompletedWithdrawCycles = Withdraw.CompletedCycles,
                IsFirstWithdrawal = Withdraw.IsFirstWithdrawal,
                CompletedWithdrawals = Withdraw.CompletedWithdrawals,
                TargetLevel = Withdraw.TargetLevel,
                LevelStageStartActualLevel = Withdraw.LevelStageStartActualLevel,
                LevelStageStartBigLevel = Withdraw.LevelStageStartBigLevel,
                RealSecondsAccumulated = Withdraw.RealSecondsAccumulated,
                RemainingIdentityAmount = Withdraw.RemainingIdentityAmount,
                WithdrawMethod = Withdraw.Method.Clone(),
                ReviewHistory = new List<ReviewEntry>(Withdraw.History),
                WithdrawAnalytics = WithdrawAnalytics.Clone(),
                LastAdShownUtcTicks = Ads.LastAdShownUtcTicks,
                TutorialShown = TutorialShown,
                Settings = Settings.Clone(),
            };
        }

        private void Apply(SaveData data)
        {
            IsFresh = false;
            Wallet.SetState(data.Balance, data.Extracting, data.LifetimeEarned);
            Levels.SetState(data.MergeCount);
            SyncAnalyticsContext();
            Lucky.SetState(data.LuckyMergesSinceTrigger, data.LuckyHasTriggered);
            Chain.SetState(data.UnlockedTiers);

            _pending.Clear();
            if (data.PendingRewards != null)
            {
                foreach (PendingReward reward in data.PendingRewards)
                {
                    _pending.Enqueue(reward);
                }
            }

            Inventory.SetCounts(data.ItemCounts);
            Dispenser.SetState(data.DispenserQueue, data.DispenserRecent);

            int startBigLevel = data.LevelStageStartBigLevel > 0
                ? data.LevelStageStartBigLevel
                : Config.Withdraw.LevelRequirement.FirstWithdrawalTargetLevel;
            int savedStage = data.WithdrawStage;
            if (data.WithdrawNativeModelVersion < 1)
            {
                // 旧存档阶段编号 0/1/2（等级/资格/身份）及旧 3（本地审核）迁移到原生协议 1/2/3；旧本地审核直接回新一轮等级要求。
                savedStage = savedStage <= 2 ? savedStage + 1 : 1;
            }
            if (savedStage < 1 || savedStage > 3) savedStage = 1;

            Withdraw.SetState(
                (WithdrawStage)savedStage,
                data.IsFirstWithdrawal,
                data.CompletedWithdrawals,
                data.LevelStageStartActualLevel,
                startBigLevel,
                data.RealSecondsAccumulated,
                data.RemainingIdentityAmount,
                data.WithdrawMethod,
                data.ReviewHistory,
                data.CompletedWithdrawCycles);

            Ads.SetState(data.LastAdShownUtcTicks);
            TutorialShown = data.TutorialShown;
            Settings = (data.Settings ?? new SessionSettings()).Clone();
            WithdrawAnalytics = data.WithdrawAnalytics?.Clone() ?? new WithdrawAnalyticsState();
            SyncAnalyticsContext();
            _dirty = false;
        }
    }
}
