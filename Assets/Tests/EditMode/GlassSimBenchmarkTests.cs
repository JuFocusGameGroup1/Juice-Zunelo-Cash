using System;
using System.Diagnostics;
using JuiceZuneloCash.Core.GlassSim;
using NUnit.Framework;

namespace JuiceZuneloCash.Tests
{
    /// <summary>
    /// Pure C# benchmarks (no UnityEngine) runnable under Mono or EditMode Test Runner.
    /// Measured loops call StepOnce (never rest-skip) and reuse all kernel buffers.
    /// </summary>
    [TestFixture]
    public class GlassSimBenchmarkTests
    {
        private const int Steps = 1000;
        private const float Dt = 1f / 60f;
        private const double MaxMsFor256ScenarioA = 2500.0;
        private const long MaxAllocPerStepBytes = 1024;

        [Test]
        public void ScenarioA_StackingSliding_64Bodies()
        {
            RunScenarioA(64, 6401, assertTimeBudget: false);
        }

        [Test]
        public void ScenarioA_StackingSliding_150Bodies()
        {
            RunScenarioA(150, 15001, assertTimeBudget: false);
        }

        [Test]
        public void ScenarioA_StackingSliding_256Bodies()
        {
            RunScenarioA(256, 25601, assertTimeBudget: true);
        }

        [Test]
        public void ScenarioB_ChainFusionPressure_1000Steps()
        {
            var sim = new GlassSimulation { SkipRestingSteps = false, MaxTierVanishes = true };

            // Seed nearby higher-tier anchors so low-tier pairs chain into them.
            for (int i = 0; i < 8; i++)
            {
                float x = -4f + (i % 4) * 2.6f;
                float y = -3f + (i / 4) * 3.2f;
                sim.SpawnGlass(2 + (i % 2), new GlassVec2(x, y), new GlassVec2(0f, 0f));
            }

            GlassVec2[] feedCenters =
            {
                new GlassVec2(-3.8f, -2.8f), new GlassVec2(0.8f, -2.8f),
                new GlassVec2(-3.8f, 0.4f), new GlassVec2(0.8f, 0.4f),
                new GlassVec2(-2.5f, 2.5f), new GlassVec2(1.8f, 1.8f)
            };
            int[] feedTiers = { 1, 1, 2, 1, 2, 3 };

            for (int step = 0; step < 200; step++)
            {
                FeedFusionPair(sim, step, feedCenters, feedTiers);
                sim.StepOnce(Dt);
            }

            int bodiesAtMeasureStartB = sim.BodyCount;
            long beforeAlloc, afterAlloc;
            Stopwatch sw = StartMeasured(out beforeAlloc);

            for (int step = 0; step < Steps; step++)
            {
                FeedFusionPair(sim, 200 + step, feedCenters, feedTiers);
                sim.StepOnce(Dt);
            }

            long elapsedTicks = sw.ElapsedTicks;
            afterAlloc = AllocMeter.ReadBytes();
            Report("B_chain_fusion", bodiesAtMeasureStartB, elapsedTicks, afterAlloc - beforeAlloc, -1, out _);

            AssertAllocation("B_chain_fusion", afterAlloc - beforeAlloc, Steps);
        }

        [Test]
        public void ScenarioC_FlightRicochetRadialImpulse_1000Steps()
        {
            var sim = new GlassSimulation { SkipRestingSteps = false, MaxTierVanishes = true };
            var rng = new Random(998877);
            for (int i = 0; i < 36; i++)
            {
                int tier = 1 + (i % 6);
                float angle = (float)(rng.NextDouble() * Math.PI * 2.0);
                float speed = 28f + (float)rng.NextDouble() * 16f;
                GlassVec2 pos = new GlassVec2(-3f + (i % 6) * 1.2f, -5f + (i / 6) * 1.8f);
                sim.Launch(tier, pos, new GlassVec2((float)Math.Cos(angle) * speed, (float)Math.Sin(angle) * speed));
            }
            for (int i = 0; i < 10; i++)
            {
                sim.SpawnGlass(7, new GlassVec2(-4f + i * 0.9f, 3f), new GlassVec2(0f, 0f));
            }

            GlassVec2[] impulseCenters =
            {
                new GlassVec2(-4f, -2f), new GlassVec2(4f, 2f), new GlassVec2(0f, -4f), new GlassVec2(0f, 4f)
            };

            Action<int> tick = delegate (int step)
            {
                if (step % 10 == 0)
                {
                    GlassVec2 center = impulseCenters[(step / 10) % impulseCenters.Length];
                    sim.ApplyRadialImpulse(center, 8f, 22f);
                }
                if (step % 100 == 0 && step > 0)
                {
                    sim.Launch(2, new GlassVec2(0f, -8f), new GlassVec2(12f, 40f));
                }
                sim.StepOnce(Dt);
            };

            for (int i = 0; i < 150; i++) tick(i);

            int bodiesAtMeasureStart = sim.BodyCount;
            long beforeAlloc, afterAlloc;
            Stopwatch sw = StartMeasured(out beforeAlloc);

            for (int step = 0; step < Steps; step++)
            {
                int globalStep = 150 + step;
                if (globalStep % 10 == 0)
                {
                    GlassVec2 center = impulseCenters[(globalStep / 10) % impulseCenters.Length];
                    sim.ApplyRadialImpulse(center, 8f, 22f);
                }
                if (globalStep % 100 == 0 && step > 0)
                {
                    sim.Launch(2, new GlassVec2(0f, -8f), new GlassVec2(12f, 40f));
                }
                sim.StepOnce(Dt);
            }

            long elapsedTicks = sw.ElapsedTicks;
            afterAlloc = AllocMeter.ReadBytes();
            Report("C_flight_ricochet_impulse", bodiesAtMeasureStart, elapsedTicks, afterAlloc - beforeAlloc, -1, out _);

            AssertAllocation("C_flight_ricochet_impulse", afterAlloc - beforeAlloc, Steps);
        }

        private static void RunScenarioA(int bodies, int seed, bool assertTimeBudget)
        {
            var sim = new GlassSimulation { SkipRestingSteps = false, MaxTierVanishes = true };
            var rng = new Random(seed);

            // Jittered grid of mixed tiers 1..4 across the table interior; settles into a realistic stack.
            int cols = Math.Min(10, Math.Max(4, (int)Math.Ceiling(Math.Sqrt(bodies))));
            int rows = (bodies + cols - 1) / cols;
            for (int i = 0; i < bodies; i++)
            {
                int cx = i % cols;
                int cy = i / cols;
                float x = -6f + 12f * (cx + 0.5f) / cols + (float)(rng.NextDouble() - 0.5) * 0.2f;
                float y = -8f + 16f * (cy + 0.5f) / rows + (float)(rng.NextDouble() - 0.5) * 0.2f;
                int tier = 1 + (i % 4);
                float vx = (float)(rng.NextDouble() * 12.0 - 6.0);
                float vy = (float)(rng.NextDouble() * 12.0 - 6.0);
                int handle = sim.SpawnGlass(tier, new GlassVec2(x, y), new GlassVec2(vx, vy));
                // Partial NoFuse: 3/4 inert to fusion, 1/4 allowed to fuse so fusion code stays exercised.
                sim.TryGetSlot(handle, out int slot);
                GlassBody b = sim.GetBodyAt(slot);
                b.NoFuse = (i % 4 != 0);
                sim.SetBodyAt(slot, b);
            }

            for (int step = 0; step < 120; step++) sim.StepOnce(Dt);

            // Re-seed moderate velocities just before measuring so initial measured steps include active sliding.
            for (int slot = 0; slot < sim.BodyCount; slot++)
            {
                GlassBody b = sim.GetBodyAt(slot);
                b.Velocity = new GlassVec2((float)(rng.NextDouble() * 16.0 - 8.0), (float)(rng.NextDouble() * 16.0 - 8.0));
                sim.SetBodyAt(slot, b);
            }

            long beforeAlloc, afterAlloc;
            Stopwatch sw = StartMeasured(out beforeAlloc);

            long contactSum = 0;
            for (int step = 0; step < Steps; step++)
            {
                sim.StepOnce(Dt);
                contactSum += sim.RestingContactCount;
            }

            long elapsedTicks = sw.ElapsedTicks;
            afterAlloc = AllocMeter.ReadBytes();

            double totalMs = elapsedTicks * 1000.0 / Stopwatch.Frequency;
            Report("A_stacking_sliding_" + bodies, bodies, elapsedTicks, afterAlloc - beforeAlloc, (double)contactSum / Steps, out double usPerStep);
            AssertAllocation("A_" + bodies, afterAlloc - beforeAlloc, Steps);
            if (assertTimeBudget)
            {
                Assert.LessOrEqual(totalMs, MaxMsFor256ScenarioA, "N=256 scenario A must stay within 2.5s per 1000 steps (measured " + totalMs.ToString("F2") + " ms)");
            }
        }

        private static void FeedFusionPair(GlassSimulation sim, int step, GlassVec2[] centers, int[] tiers)
        {
            if (step % 8 != 0) return;
            int idx = (step / 8) % centers.Length;
            GlassVec2 c = centers[idx];
            int tier = tiers[idx];
            // Two same-tier cups offset by a small amount so their pairContact ellipse clearance is inside fuseGap.
            float sep = tier == 1 ? 1.62f : (tier == 2 ? 1.80f : 1.95f);
            sim.SpawnGlass(tier, new GlassVec2(c.X - sep * 0.5f, c.Y - 0.68f), new GlassVec2(0f, 0f));
            sim.SpawnGlass(tier, new GlassVec2(c.X + sep * 0.5f, c.Y - 0.68f), new GlassVec2(0f, 0f));
        }

        private static Stopwatch StartMeasured(out long beforeAlloc)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            beforeAlloc = AllocMeter.ReadBytes();
            return Stopwatch.StartNew();
        }

        private static void Report(string scenario, int bodies, long elapsedTicks, long allocBytes, double avgContacts, out double usPerStep)
        {
            double totalMs = elapsedTicks * 1000.0 / Stopwatch.Frequency;
            usPerStep = totalMs * 1000.0 / Steps;
            string extra = avgContacts >= 0 ? " avgContacts=" + avgContacts.ToString("F0", System.Globalization.CultureInfo.InvariantCulture) : "";
            Console.WriteLine(string.Format(
                System.Globalization.CultureInfo.InvariantCulture,
                "[GlassSimBenchmark] scenario={0} bodies={1} steps={2} totalMs={3:F3} usPerStep={4:F2} allocBytes={5}" + extra,
                scenario, bodies, Steps, totalMs, usPerStep, allocBytes));
        }

        private static void AssertAllocation(string scenario, long allocBytes, int steps)
        {
            double perStep = (double)allocBytes / steps;
            Assert.LessOrEqual(perStep, MaxAllocPerStepBytes, scenario + " steady-state allocation per step must be <= 1KB (actual " + perStep + " B/step)");
        }
    }
}
