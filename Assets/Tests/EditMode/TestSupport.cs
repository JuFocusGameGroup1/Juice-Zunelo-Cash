using System;
using System.Collections.Generic;
using JuiceZuneloCash.Core.Configuration;
using JuiceZuneloCash.Core.Random;
using JuiceZuneloCash.Core.Save;
using JuiceZuneloCash.Core.Services;
using NUnit.Framework;

namespace JuiceZuneloCash.Tests
{
    /// <summary>Hand-set clock so countdowns and cooldowns can be fast-forwarded.</summary>
    public sealed class FakeClock : IClock
    {
        public DateTime UtcNow { get; set; } = new DateTime(2026, 12, 22, 12, 0, 0, DateTimeKind.Utc);

        public void Advance(TimeSpan span)
        {
            UtcNow = UtcNow.Add(span);
        }

        public void AdvanceDays(double days)
        {
            Advance(TimeSpan.FromDays(days));
        }
    }

    /// <summary>
    /// Scripted randomness: rolls return queued values in order and every request is recorded,
    /// so tests can assert which range the rules asked for.
    /// </summary>
    public sealed class FakeRandom : IRandom
    {
        private readonly Queue<int> _normal = new Queue<int>();
        private readonly Queue<int> _picks = new Queue<int>();
        private readonly Queue<double> _doubles = new Queue<double>();

        public List<NormalRange> Requests { get; } = new List<NormalRange>();

        public IReadOnlyList<double> LastWeights { get; private set; }

        public void EnqueueNormal(params int[] values)
        {
            foreach (int value in values)
            {
                _normal.Enqueue(value);
            }
        }

        public void EnqueuePicks(params int[] indexes)
        {
            foreach (int index in indexes)
            {
                _picks.Enqueue(index);
            }
        }

        public void EnqueueDoubles(params double[] values)
        {
            foreach (double value in values)
            {
                _doubles.Enqueue(value);
            }
        }

        public int NextInt(int minInclusive, int maxInclusive)
        {
            return _picks.Count > 0 ? _picks.Dequeue() : minInclusive;
        }

        public double NextDouble()
        {
            return _doubles.Count > 0 ? _doubles.Dequeue() : 0.5;
        }

        public int NextNormalInt(NormalRange range)
        {
            Requests.Add(range);
            return _normal.Count > 0 ? _normal.Dequeue() : (int)range.Mean;
        }

        public int PickWeightedIndex(IReadOnlyList<double> weights)
        {
            LastWeights = weights;
            return _picks.Count > 0 ? _picks.Dequeue() : 0;
        }
    }

    public sealed class InMemorySaveRepository : ISaveRepository
    {
        public SaveData Data { get; set; }

        public int SaveCount { get; private set; }

        public int DeleteCount { get; private set; }

        public SaveData Load()
        {
            return Data;
        }

        public void Save(SaveData data)
        {
            Data = data;
            SaveCount++;
        }

        public void Delete()
        {
            Data = null;
            DeleteCount++;
        }
    }

    public sealed class RecordingAnalytics : IAnalytics
    {
        public List<string> Events { get; } = new List<string>();

        public void Track(string eventName, IReadOnlyDictionary<string, object> parameters = null)
        {
            Events.Add(eventName);
        }

        public int Count(string eventName)
        {
            return Events.FindAll(e => e == eventName).Count;
        }
    }

    public static class TestSessions
    {
        public static GameConfig DefaultConfig()
        {
            return GameConfig.CreateDefault();
        }

        public static Core.Session.GameSession Create(
            out FakeRandom random,
            out FakeClock clock,
            out InMemorySaveRepository repository,
            out RecordingAnalytics analytics,
            bool ignoreSave = false)
        {
            random = new FakeRandom();
            clock = new FakeClock();
            repository = new InMemorySaveRepository();
            analytics = new RecordingAnalytics();
            return Core.Session.GameSession.Start(DefaultConfig(), random, clock, repository, analytics, ignoreSave);
        }

        public static Core.Session.GameSession Create()
        {
            return Create(out _, out _, out _, out _);
        }

        /// <summary>Runs the merge count up to <paramref name="target"/> with tier-5 merges.</summary>
        public static void MergeUpTo(Core.Session.GameSession session, int target)
        {
            while (session.Levels.MergeCount < target)
            {
                session.OnMerge(5);
            }
        }

        /// <summary>Cumulative merges needed to reach a real player level under 表3.</summary>
        public static int MergesForLevel(int level)
        {
            if (level <= 1) return 0;
            int[] steps = { 0, 5, 10, 15, 20, 25, 25, 30, 30, 40 };
            int total = 0;
            for (int l = 2; l <= level; l++)
            {
                total += l <= 10 ? steps[l - 1] : 40;
            }

            return total;
        }

        /// <summary>Claims every pending popup with the rewarded-video value.</summary>
        public static void DrainPending(Core.Session.GameSession session)
        {
            while (session.PendingRewardCount > 0)
            {
                session.ClaimPendingReward(true);
            }
        }

        /// <summary> Drives a fresh session into 阶段二 (level requirement met, method filled). </summary>
        public static void ReachEligibility(Core.Session.GameSession session)
        {
            MergeUpTo(session, 1000); // 表1完成条件: 实际等级达到 30 (累计 1000 次合成)
            session.SetWithdrawMethod("PayPal", "Tester", "tester@example.com");
            bool advanced = session.AdvanceWithdrawStage(out string reason);
            Assert.IsTrue(advanced, reason);
            Assert.AreEqual(Core.Withdraw.WithdrawStage.Eligibility, session.Withdraw.Stage);
        }

        /// <summary>
        /// Drives a fresh session into 阶段三 with an empty popup queue, so the test controls
        /// exactly which rewards are counted. The drain itself rolls rewards, so a test that
        /// inspects FakeRandom.Requests should clear the list first.
        /// </summary>
        public static void ReachIdentity(Core.Session.GameSession session)
        {
            ReachEligibility(session);
            DrainPending(session);
            session.AddPlaySeconds(session.Withdraw.RequiredRealSeconds);
            bool advanced = session.AdvanceWithdrawStage(out string reason);
            Assert.IsTrue(advanced, reason);
            Assert.AreEqual(Core.Withdraw.WithdrawStage.IdentityVerification, session.Withdraw.Stage);
            Assert.AreEqual(1000, session.Withdraw.RemainingIdentityAmount, 1e-9);
        }
    }
}
