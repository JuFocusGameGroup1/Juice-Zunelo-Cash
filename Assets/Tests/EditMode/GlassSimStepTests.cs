using System;
using System.Reflection;
using JuiceZuneloCash.Core.GlassSim;
using NUnit.Framework;

namespace JuiceZuneloCash.Tests
{
    internal static class AllocMeter
    {
        private static readonly MethodInfo GcAllocMethod =
            typeof(GC).GetMethod("GetTotalAllocatedBytes", BindingFlags.Public | BindingFlags.Static, null, Type.EmptyTypes, null);

        private static readonly MethodInfo ProfilerUsedMethod = ResolveProfilerMethod();

        private static MethodInfo ResolveProfilerMethod()
        {
            try
            {
                Type t = Type.GetType("UnityEngine.Profiling.Profiler, UnityEngine.CoreModule");
                if (t == null) t = Type.GetType("UnityEngine.Profiling.Profiler, UnityEngine");
                return t?.GetMethod("GetMonoUsedSize", BindingFlags.Public | BindingFlags.Static);
            }
            catch
            {
                return null;
            }
        }

        public static long ReadBytes()
        {
            if (GcAllocMethod != null) return Convert.ToInt64(GcAllocMethod.Invoke(null, null));
            if (ProfilerUsedMethod != null) return Convert.ToInt64(ProfilerUsedMethod.Invoke(null, null));
            return GC.GetTotalMemory(false);
        }
    }

    [TestFixture]
    public class GlassSimStepTests
    {
        private const float Dt = 1f / 60f;

        [Test]
        public void StackedPair_SettlesWithoutPenetrationAndSkipsRestingSteps()
        {
            var sim = new GlassSimulation();
            sim.SpawnGlass(1, new GlassVec2(0f, -0.2f), new GlassVec2(0f, 0f));
            sim.SpawnGlass(1, new GlassVec2(0f, 0.2f), new GlassVec2(0f, 0f));
            sim.GetBodyRef(0).NoFuse = true;
            sim.GetBodyRef(1).NoFuse = true;

            for (int i = 0; i < 120; i++) sim.Step(Dt);

            Assert.AreEqual(2, sim.BodyCount);
            float clr = sim.MeasurePairClearance(0, 1, out GlassVec2 n);
            Assert.Greater(clr, -0.001f, "stack pair clearance " + clr + " normal " + n);

            GlassBody a = sim.GetBodyAt(0);
            GlassBody b = sim.GetBodyAt(1);
            Assert.Less(a.Velocity.Length, 0.02f, "body A speed");
            Assert.Less(b.Velocity.Length, 0.02f, "body B speed");
            Assert.GreaterOrEqual(sim.MinTableClearance(in a), -1e-3f);
            Assert.GreaterOrEqual(sim.MinTableClearance(in b), -1e-3f);

            int skippedBefore = sim.RestingStepsSkipped;
            for (int i = 0; i < 20; i++) sim.Step(Dt);
            Assert.Greater(sim.RestingStepsSkipped, skippedBefore, "resting steps should be skipped once settled");
        }

        [Test]
        public void HorizontalCollision_TransfersMotionWithoutPenetrationAndSettles()
        {
            var sim = new GlassSimulation();
            sim.SpawnGlass(1, new GlassVec2(-2.5f, 0f), new GlassVec2(6f, 0f));
            sim.SpawnGlass(2, new GlassVec2(0f, 0f), new GlassVec2(0f, 0f));

            bool bAccelerated = false;
            float initialForwardMomentum = 6f * sim.GetBodyAt(0).Heft;
            float minTransientClearance = float.MaxValue;
            float minSettledClearance = float.MaxValue;

            for (int i = 0; i < 360; i++)
            {
                sim.Step(Dt);
                GlassBody a = sim.GetBodyAt(0);
                GlassBody b = sim.GetBodyAt(1);
                if (b.Velocity.X > 1f) bAccelerated = true;
                Assert.LessOrEqual(a.Velocity.X * a.Heft + b.Velocity.X * b.Heft, initialForwardMomentum + 0.05f,
                    "inelastic horizontal impact should not create forward momentum");

                if (i < 120)
                {
                    float clr = sim.MeasurePairClearance(0, 1, out _);
                    if (clr < minTransientClearance) minTransientClearance = clr;
                    if (i >= 20 && clr < minSettledClearance) minSettledClearance = clr;
                    Assert.Less(MathF.Abs(a.Velocity.X), 6.5f, "A speed should stay bounded after inelastic hit");
                    Assert.IsFalse(float.IsNaN(b.Velocity.X));
                }
            }

            Assert.IsTrue(bAccelerated, "stationary body B should have been struck and moved right");
            // Shipped pipeline collects contacts before position integration and does no body-body TOI,
            // so at most one pre-contact frame of overlap occurs before the next step separates them.
            Assert.Greater(minTransientClearance, -0.08f, "transient impact overlap stays bounded");
            Assert.Greater(minSettledClearance, -0.001f, "pair stays non-penetrating once contact is tracked");

            GlassBody fa = sim.GetBodyAt(0);
            GlassBody fb = sim.GetBodyAt(1);
            Assert.Less(fa.Velocity.Length, 0.01f, "A should stop");
            Assert.Less(fb.Velocity.Length, 0.01f, "B should stop");
            Assert.Greater(sim.GetBodyAt(1).Position.X, sim.GetBodyAt(0).Position.X - 0.2f);
        }

        [Test]
        public void LaunchDecay_MatchesAnalyticCurveAndEventuallyStops()
        {
            var sim = new GlassSimulation();
            sim.SpawnGlass(1, new GlassVec2(0f, -9f), new GlassVec2(0f, 44.08f));

            float decay = MathF.Pow(GlassTuning.Slide.DecayBase, Dt);
            float expected = 44.08f;
            for (int step = 1; step <= 25; step++)
            {
                sim.Step(Dt);
                expected *= decay;
                GlassBody b = sim.GetBodyAt(0);
                Assert.AreEqual(expected, b.Velocity.Y, 1e-3f, "analytic velocity after step " + step);
                Assert.AreEqual(0f, b.Velocity.X, 1e-5f);
            }

            int guard = 0;
            while (sim.GetBodyAt(0).Velocity.Length > 0f && guard < 600)
            {
                sim.Step(Dt);
                guard++;
            }
            Assert.AreEqual(0f, sim.GetBodyAt(0).Velocity.Length, "velocity must snap to exact zero below restSpeed");
            GlassBody finalBody = sim.GetBodyAt(0);
            Assert.GreaterOrEqual(sim.MinTableClearance(in finalBody), -1e-3f);
        }

        [Test]
        public void SideRail_HighSpeedDiagonalStaysInsideWithoutWallBounce()
        {
            var sim = new GlassSimulation();
            int wallHits = 0;
            int leftEdgeHits = 0;
            sim.Contact = delegate (GlassContactEvent e)
            {
                wallHits++;
                if (e.EdgeIndex == 3) leftEdgeHits++;
            };

            sim.SpawnGlass(3, new GlassVec2(-4.5f, 0f), new GlassVec2(-35f, 14f));

            bool sawTangentCut = false;
            for (int i = 0; i < 180; i++)
            {
                GlassVec2 preV = sim.GetBodyAt(0).Velocity;
                sim.Step(Dt);
                GlassBody b = sim.GetBodyAt(0);
                Assert.GreaterOrEqual(sim.MinTableClearance(in b), -1e-3f, "body must stay inside table at step " + i);
                float depthLeft = sim.Table.DepthBehindEdge(b.FootCenter, 3);
                Assert.Greater(depthLeft, b.RimRadius * 0.5f, "FootCenter must remain well inside left rail");

                if (preV.X < -5f && b.Velocity.X > preV.X + 1f)
                {
                    GlassVec2 n = sim.Table.InwardNormal[3];
                    float preVn = GlassVec2.Dot(preV, n);
                    float postVn = GlassVec2.Dot(b.Velocity, n);
                    Assert.Less(postVn, -preVn * 0.05f + 1f, "wallBounce=0 should remove normal approach speed");
                    if (postVn > -0.5f && preVn < -10f)
                    {
                        float preVt = (preV - n * preVn).Length;
                        float postVt = (b.Velocity - n * postVn).Length;
                        Assert.Less(postVt, preVt, "wallGrip must reduce tangential speed");
                        sawTangentCut = true;
                    }
                }
            }

            Assert.Greater(wallHits, 0, "wall hit callback should fire");
            Assert.Greater(leftEdgeHits, 0, "left rail (edge 3) should have been struck");
            Assert.IsTrue(sawTangentCut, "observed a wall impact with tangential friction reduction");
        }

        [Test]
        public void BroadphaseSap_MatchesBruteForceOnRandom50Bodies()
        {
            var sap = new GlassSimulation { UseSweepAndPrune = true, SkipRestingSteps = false };
            var brute = new GlassSimulation { UseSweepAndPrune = false, SkipRestingSteps = false };
            var rng = new Random(12345);

            for (int i = 0; i < 50; i++)
            {
                int tier = 1 + (i % 16);
                float x = (float)(rng.NextDouble() * 6.0 - 3.0);
                float y = (float)(rng.NextDouble() * 6.0 - 3.0);
                float vx = (float)(rng.NextDouble() * 8.0 - 4.0);
                float vy = (float)(rng.NextDouble() * 8.0 - 4.0);
                var pos = new GlassVec2(x, y);
                var vel = new GlassVec2(vx, vy);
                sap.SpawnGlass(tier, pos, vel);
                brute.SpawnGlass(tier, pos, vel);
                sap.GetBodyRef(i).NoFuse = true;
                brute.GetBodyRef(i).NoFuse = true;
            }

            int totalContacts = 0;
            for (int step = 0; step < 12; step++)
            {
                sap.StepOnce(Dt);
                brute.StepOnce(Dt);
                Assert.AreEqual(brute.RestingContactCount, sap.RestingContactCount, "contact count step " + step);
                for (int k = 0; k < sap.RestingContactCount; k++)
                {
                    RestingContact cs = sap.GetRestingContact(k);
                    RestingContact cb = brute.GetRestingContact(k);
                    Assert.AreEqual(cb.SlotA, cs.SlotA);
                    Assert.AreEqual(cb.SlotB, cs.SlotB);
                    Assert.AreEqual(cb.Key, cs.Key);
                    Assert.AreEqual(cb.Normal.X, cs.Normal.X, 1e-5f);
                    Assert.AreEqual(cb.Normal.Y, cs.Normal.Y, 1e-5f);
                }
                for (int b = 0; b < 50; b++)
                {
                    GlassBody bs = sap.GetBodyAt(b);
                    GlassBody bb = brute.GetBodyAt(b);
                    Assert.AreEqual(bb.Position.X, bs.Position.X, 1e-4f, "SAP changed trajectory body " + b);
                    Assert.AreEqual(bb.Position.Y, bs.Position.Y, 1e-4f);
                }
                totalContacts += sap.RestingContactCount;
            }
            Assert.Greater(totalContacts, 0, "random cluster must produce contacts");
        }

        [Test]
        public void SteadyState_ZeroAllocationOver100Steps()
        {
            var sim = new GlassSimulation { SkipRestingSteps = false };
            var rng = new Random(777);
            for (int i = 0; i < 24; i++)
            {
                int tier = 1 + (i % 8);
                float x = (float)(rng.NextDouble() * 5.0 - 2.5);
                float y = (float)(rng.NextDouble() * 5.0 - 2.5);
                float vx = (float)(rng.NextDouble() * 4.0 - 2.0);
                float vy = (float)(rng.NextDouble() * 4.0 - 2.0);
                sim.SpawnGlass(tier, new GlassVec2(x, y), new GlassVec2(vx, vy));
                sim.GetBodyRef(i).NoFuse = true;
            }

            for (int i = 0; i < 120; i++) sim.StepOnce(Dt);

            GC.Collect();
            long before = AllocMeter.ReadBytes();
            for (int i = 0; i < 100; i++) sim.StepOnce(Dt);
            long allocated = AllocMeter.ReadBytes() - before;

            Assert.AreEqual(0L, allocated, "steady-state 100 steps must not allocate GC bytes");
        }

        [Test]
        public void LifecycleAndAdvanceFrame_MaxTwoStepsAndSwapBackRemoval()
        {
            var sim = new GlassSimulation();
            sim.SkipRestingSteps = false;
            int h0 = sim.SpawnGlass(1, new GlassVec2(0f, 0f), new GlassVec2(1f, 0f));
            int h1 = sim.SpawnGlass(2, new GlassVec2(5f, 0f), new GlassVec2(0f, 1f));
            int h2 = sim.SpawnGlass(3, new GlassVec2(-5f, 0f), new GlassVec2(0f, 0f));
            sim.RemoveGlass(h1);
            Assert.IsTrue(sim.GetBodyAt(1).Retired);
            sim.FlushRetired();
            Assert.AreEqual(2, sim.BodyCount);
            Assert.IsFalse(sim.TryGetSlot(h1, out _));
            Assert.IsTrue(sim.TryGetBody(h2, out GlassBody g2));
            Assert.AreEqual(3, g2.Tier);
            Assert.AreEqual(h2, sim.GetBodyAt(1).Handle, "swap-back moved slot 2 into slot 1");
            Assert.IsTrue(sim.TryGetSlot(h0, out int slot0));
            Assert.AreEqual(0, slot0);

            var advanced = new GlassSimulation { SkipRestingSteps = false };
            var manual = new GlassSimulation { SkipRestingSteps = false };
            advanced.SpawnGlass(1, new GlassVec2(0f, -2f), new GlassVec2(3f, 4f));
            manual.SpawnGlass(1, new GlassVec2(0f, -2f), new GlassVec2(3f, 4f));

            advanced.AdvanceFrame(0.5f);
            for (int i = 0; i < GlassTuning.MaxStepsPerFrame; i++) manual.Step(manual.StepDuration);
            Assert.AreEqual(manual.GetBodyAt(0).Position.X, advanced.GetBodyAt(0).Position.X, 1e-5f);
            Assert.AreEqual(manual.GetBodyAt(0).Position.Y, advanced.GetBodyAt(0).Position.Y, 1e-5f);

            advanced.Frozen = true;
            GlassVec2 frozenPos = advanced.GetBodyAt(0).Position;
            advanced.AdvanceFrame(0.5f);
            Assert.AreEqual(frozenPos.X, advanced.GetBodyAt(0).Position.X, 1e-6f);
            Assert.AreEqual(frozenPos.Y, advanced.GetBodyAt(0).Position.Y, 1e-6f);
        }
    }
}
