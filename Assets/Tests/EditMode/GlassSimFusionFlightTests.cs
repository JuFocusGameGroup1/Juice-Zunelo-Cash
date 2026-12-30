using System;
using System.Reflection;
using JuiceZuneloCash.Core.GlassSim;
using NUnit.Framework;

namespace JuiceZuneloCash.Tests
{
    [TestFixture]
    public class GlassSimFusionFlightTests
    {
        private const float Dt = 1f / 60f;
        private const float Tol = 1e-4f;

        private static float SeparationForClearance(in PairFootprint fp, float targetClearance, bool alongX)
        {
            float a = fp.HalfLength + fp.Radius;
            float b = fp.Radius;
            float lo = 0f;
            float hi = MathF.Max(a, b) * 3f;
            for (int i = 0; i < 50; i++)
            {
                float mid = (lo + hi) * 0.5f;
                float dx = alongX ? mid : 0f;
                float dy = alongX ? 0f : mid;
                float clr = FootprintMath.EllipseClearance(dx, dy, a, b, out _);
                if (clr < targetClearance) lo = mid;
                else hi = mid;
            }
            return (lo + hi) * 0.5f;
        }

        private static GlassBody WithFootCenter(int handle, int tier, GlassVec2 footCenter)
        {
            GlassBody b = GlassBody.Create(handle, tier, footCenter, new GlassVec2(0f, 0f), 1f);
            b.Position = new GlassVec2(footCenter.X - b.FootShift.X, footCenter.Y - b.FootShift.Y);
            return b;
        }

        [Test]
        public void Fusion_InFuseGapBand_CreatesNextTierAtMidpointAndGrowsInTenSteps()
        {
            var sim = new GlassSimulation();
            int fusedCount = 0;
            GlassFusionEvent lastFused = default(GlassFusionEvent);
            sim.Fused = delegate (GlassFusionEvent e)
            {
                fusedCount++;
                lastFused = e;
            };

            GlassBody templateA = GlassBody.Create(0, 1, new GlassVec2(0f, 0f), new GlassVec2(0f, 0f), 1f);
            GlassBody templateB = GlassBody.Create(0, 1, new GlassVec2(0f, 0f), new GlassVec2(0f, 0f), 1f);
            PairFootprint fp = PairShape.Compute(in templateA, in templateB);
            float sep = SeparationForClearance(in fp, 0.05f, true);

            GlassVec2 fcA = new GlassVec2(0f, -1f);
            GlassVec2 fcB = new GlassVec2(sep, -1f);
            GlassVec2 posA = new GlassVec2(fcA.X - templateA.FootShift.X, fcA.Y - templateA.FootShift.Y);
            GlassVec2 posB = new GlassVec2(fcB.X - templateB.FootShift.X, fcB.Y - templateB.FootShift.Y);

            int hA = sim.SpawnGlass(1, posA, new GlassVec2(0f, 0f));
            int hB = sim.SpawnGlass(1, posB, new GlassVec2(0f, 0f));
            float clrBefore = sim.MeasurePairClearance(0, 1, out _);
            Assert.Greater(clrBefore, GlassTuning.Slop);
            Assert.LessOrEqual(clrBefore, GlassTuning.Fusion.FuseGap);

            GlassVec2 expectedPoint = new GlassVec2((fcA.X + fcB.X) * 0.5f, (fcA.Y + fcB.Y) * 0.5f);
            sim.Step(Dt);

            Assert.AreEqual(1, fusedCount, "Fused must fire exactly once");
            Assert.AreEqual(1, lastFused.SourceTier);
            Assert.AreEqual(2, lastFused.ResultTier);
            Assert.Greater(lastFused.ResultHandle, 0);
            Assert.AreEqual(hA, lastFused.HandleA);
            Assert.AreEqual(hB, lastFused.HandleB);
            Assert.AreEqual(expectedPoint.X, lastFused.Point.X, Tol);
            Assert.AreEqual(expectedPoint.Y, lastFused.Point.Y, Tol);
            Assert.AreEqual(1, sim.BodyCount, "two parents removed and one result spawned");
            Assert.IsFalse(sim.TryGetBody(hA, out _));
            Assert.IsFalse(sim.TryGetBody(hB, out _));

            Assert.IsTrue(sim.TryGetBody(lastFused.ResultHandle, out GlassBody result));
            Assert.AreEqual(2, result.Tier);
            Assert.AreEqual(expectedPoint.X, result.Position.X, Tol, "result Position at FusionPoint");
            Assert.AreEqual(expectedPoint.Y, result.Position.Y, Tol);
            Assert.AreEqual(0f, result.Growth, Tol, "growth starts at 0 on fusion step");
            Assert.AreEqual(0f, result.BodyRadius, Tol);

            float prevRadius = result.BodyRadius;
            sim.Step(Dt);
            sim.TryGetBody(lastFused.ResultHandle, out result);
            Assert.AreEqual(0.1f, result.Growth, 1e-4f);
            Assert.AreEqual(result.BaseBodyRadius * result.Growth, result.BodyRadius, Tol);
            Assert.Greater(result.BodyRadius, prevRadius, "radius grows with Growth");
            prevRadius = result.BodyRadius;

            for (int i = 0; i < 4; i++)
            {
                sim.Step(Dt);
                sim.TryGetBody(lastFused.ResultHandle, out result);
                Assert.Greater(result.BodyRadius, prevRadius, "radius monotonically grows during animation");
                prevRadius = result.BodyRadius;
            }
            Assert.Less(result.Growth, 1f, "not yet full after 6 growth ticks");

            for (int i = 0; i < 6; i++) sim.Step(Dt);
            sim.TryGetBody(lastFused.ResultHandle, out result);
            Assert.AreEqual(1f, result.Growth, 1e-5f, "Growth reaches 1 in about 10 ticks (1/6 s)");
            Assert.AreEqual(result.BaseBodyRadius, result.BodyRadius, Tol);
        }

        [Test]
        public void Fusion_RestrictionsAndMaxTierRules()
        {
            var sim = new GlassSimulation();
            int fusedCount = 0;
            sim.Fused = delegate (GlassFusionEvent e) { fusedCount++; };

            sim.SpawnGlass(1, new GlassVec2(-0.3f, 0f), new GlassVec2(0f, 0f));
            sim.SpawnGlass(2, new GlassVec2(0.3f, 0f), new GlassVec2(0f, 0f));
            for (int i = 0; i < 10; i++) sim.Step(Dt);
            Assert.AreEqual(0, fusedCount, "different tiers never fuse");
            Assert.AreEqual(2, sim.BodyCount);

            var bombSim = new GlassSimulation();
            int bombFused = 0;
            bombSim.Fused = delegate (GlassFusionEvent e) { bombFused++; };
            bombSim.SpawnGlass(17, new GlassVec2(-0.4f, 0f), new GlassVec2(0f, 0f));
            bombSim.SpawnGlass(17, new GlassVec2(0.4f, 0f), new GlassVec2(0f, 0f));
            for (int i = 0; i < 10; i++) bombSim.Step(Dt);
            Assert.AreEqual(0, bombFused, "bombs never fuse");
            Assert.AreEqual(2, bombSim.BodyCount);

            var simOff = new GlassSimulation { MaxTierVanishes = false };
            int offFused = 0;
            simOff.Fused = delegate (GlassFusionEvent e) { offFused++; };
            PlacePairInFuseBand(simOff, 16, out _, out _);
            for (int i = 0; i < 10; i++) simOff.Step(Dt);
            Assert.AreEqual(0, offFused, "when MaxTierVanishes=false T16 stays unfused");
            Assert.AreEqual(2, simOff.BodyCount);

            var vanishSim = new GlassSimulation { MaxTierVanishes = true };
            int vanishFused = 0;
            int spawnedAfterStart = 0;
            GlassFusionEvent vanishEvt = default(GlassFusionEvent);
            vanishSim.Fused = delegate (GlassFusionEvent e)
            {
                vanishFused++;
                vanishEvt = e;
            };
            vanishSim.Spawned = delegate (GlassSpawnEvent e) { spawnedAfterStart++; };
            int t16a, t16b;
            PlacePairInFuseBand(vanishSim, 16, out t16a, out t16b);
            spawnedAfterStart = 0;
            vanishSim.Step(Dt);

            Assert.AreEqual(0, vanishSim.BodyCount, "two T16 vanish with no result cup");
            Assert.AreEqual(1, vanishFused);
            Assert.AreEqual(16, vanishEvt.SourceTier);
            Assert.AreEqual(0, vanishEvt.ResultTier);
            Assert.AreEqual(-1, vanishEvt.ResultHandle);
            Assert.AreEqual(0, spawnedAfterStart, "no Spawned for a vanish result");
            Assert.IsFalse(vanishSim.TryGetBody(t16a, out _));
            Assert.IsFalse(vanishSim.TryGetBody(t16b, out _));
        }

        private static void PlacePairInFuseBand(GlassSimulation sim, int tier, out int hA, out int hB)
        {
            GlassBody ta = GlassBody.Create(0, tier, new GlassVec2(0f, 0f), new GlassVec2(0f, 0f), 1f);
            GlassBody tb = GlassBody.Create(0, tier, new GlassVec2(0f, 0f), new GlassVec2(0f, 0f), 1f);
            PairFootprint fp = PairShape.Compute(in ta, in tb);
            float sep = SeparationForClearance(in fp, 0.05f, true);
            GlassVec2 fa = new GlassVec2(0f, -1f);
            GlassVec2 fb = new GlassVec2(sep, -1f);
            hA = sim.SpawnGlass(tier, new GlassVec2(fa.X - ta.FootShift.X, fa.Y - ta.FootShift.Y), new GlassVec2(0f, 0f));
            hB = sim.SpawnGlass(tier, new GlassVec2(fb.X - tb.FootShift.X, fb.Y - tb.FootShift.Y), new GlassVec2(0f, 0f));
        }

        [Test]
        public void ChainFusion_T1PairIntoExistingT2_ProducesT3WithoutDuplicateEvents()
        {
            var sim = new GlassSimulation();
            GlassFusionEvent[] events = new GlassFusionEvent[8];
            int fusedCount = 0;
            sim.Fused = delegate (GlassFusionEvent e)
            {
                if (fusedCount < events.Length) events[fusedCount] = e;
                fusedCount++;
            };

            GlassBody t1a = GlassBody.Create(0, 1, new GlassVec2(0f, 0f), new GlassVec2(0f, 0f), 1f);
            GlassBody t1b = GlassBody.Create(0, 1, new GlassVec2(0f, 0f), new GlassVec2(0f, 0f), 1f);
            PairFootprint fp11 = PairShape.Compute(in t1a, in t1b);
            float sep11 = SeparationForClearance(in fp11, 0.04f, true);

            GlassVec2 fusionTarget = new GlassVec2(0f, -1f);
            GlassVec2 fcA = new GlassVec2(-sep11 * 0.5f, -1f);
            GlassVec2 fcB = new GlassVec2(sep11 * 0.5f, -1f);
            int hA = sim.SpawnGlass(1, new GlassVec2(fcA.X - t1a.FootShift.X, fcA.Y - t1a.FootShift.Y), new GlassVec2(0f, 0f));
            int hB = sim.SpawnGlass(1, new GlassVec2(fcB.X - t1b.FootShift.X, fcB.Y - t1b.FootShift.Y), new GlassVec2(0f, 0f));

            GlassBody t2sample = GlassBody.Create(0, 2, new GlassVec2(0f, 0f), new GlassVec2(0f, 0f), 1f);
            PairFootprint fp22 = PairShape.Compute(in t2sample, in t2sample);
            float sepY22 = SeparationForClearance(in fp22, 0.04f, false);

            // New T2 spawns at FusionPoint; place existing T2 below its FootCenter so it never overlaps the T1 line.
            GlassVec2 newT2Foot = new GlassVec2(fusionTarget.X + t2sample.FootShift.X, fusionTarget.Y + t2sample.FootShift.Y);
            GlassVec2 bFoot = new GlassVec2(newT2Foot.X, newT2Foot.Y - sepY22);
            GlassVec2 bPos = new GlassVec2(bFoot.X - t2sample.FootShift.X, bFoot.Y - t2sample.FootShift.Y);
            int hExistingT2 = sim.SpawnGlass(2, bPos, new GlassVec2(0f, 0f));

            Assert.AreEqual(0.04f, sim.MeasurePairClearance(0, 1, out _), 1e-3f, "T1 pair within fuse band");
            Assert.Greater(sim.MeasurePairClearance(0, 2, out _), 0.05f, "existing T2 clear of T1 A initially");
            Assert.Greater(sim.MeasurePairClearance(1, 2, out _), 0.05f, "existing T2 clear of T1 B initially");

            // Wave 1 fuses immediately; wave 2 chains as soon as the Growth=0 result's footprint reaches fuseGap
            // (same step via AppendWaveFusionContacts if already in band, or over the following growth steps).
            int guard = 0;
            while (sim.BodyCount > 1 && guard < 25)
            {
                sim.Step(Dt);
                guard++;
            }

            Assert.AreEqual(2, fusedCount, "two fusion events: T1->T2 then T2+T2->T3, no duplicates");
            Assert.AreEqual(1, events[0].SourceTier);
            Assert.AreEqual(2, events[0].ResultTier);
            Assert.AreEqual(2, events[1].SourceTier);
            Assert.AreEqual(3, events[1].ResultTier);
            Assert.AreEqual(hA, events[0].HandleA);
            Assert.AreEqual(hB, events[0].HandleB);
            bool firstMatchedExisting =
                (events[1].HandleA == events[0].ResultHandle && events[1].HandleB == hExistingT2) ||
                (events[1].HandleB == events[0].ResultHandle && events[1].HandleA == hExistingT2);
            Assert.IsTrue(firstMatchedExisting, "second fusion combines wave-1 result handle with existing T2 handle");

            Assert.AreEqual(1, sim.BodyCount, "chain collapses to a single T3 body");
            Assert.IsTrue(sim.TryGetBody(events[1].ResultHandle, out GlassBody t3));
            Assert.AreEqual(3, t3.Tier);
            Assert.IsFalse(t3.Retired);
            Assert.AreEqual(0, t3.ChainHop, "Juice ExecuteFusion inherits parent ChainHop (both parents 0 -> result 0, no synthetic seed)");

            for (int i = 0; i < 20; i++) sim.Step(Dt);
            Assert.AreEqual(2, fusedCount, "no duplicate fusion events after chain completes");
            Assert.AreEqual(1, sim.BodyCount);
        }

        [Test]
        public void LaunchFlight_UsesFlightDecayAndLandsOnCupCollision()
        {
            var sim = new GlassSimulation { SkipRestingSteps = false };
            int h = sim.Launch(1, new GlassVec2(0f, -9f), new GlassVec2(0f, 44.08f));
            Assert.IsTrue(sim.TryGetBody(h, out GlassBody b0));
            Assert.IsTrue(b0.InFlight);
            Assert.IsTrue(b0.FromLauncher);
            Assert.AreEqual(4, b0.RicochetsLeft);
            Assert.AreEqual(0, b0.Ending);

            float flightDecay = MathF.Pow(GlassTuning.Shooter.FlightDecayBase, Dt);
            float expectedV = 44.08f;
            for (int step = 1; step <= 15; step++)
            {
                sim.StepOnce(Dt);
                expectedV *= flightDecay;
                GlassBody b = sim.GetBodyAt(0);
                Assert.IsTrue(b.InFlight);
                Assert.AreEqual(expectedV, b.Velocity.Y, 1e-3f, "flight decay analytic velocity step " + step);
            }

            // Land onto a stationary non-matching cup (T2 vs T1: no fusion).
            var landSim = new GlassSimulation { SkipRestingSteps = false };
            landSim.SpawnGlass(2, new GlassVec2(0f, 1.2f), new GlassVec2(0f, 0f));
            int launched = landSim.Launch(1, new GlassVec2(0f, -1.2f), new GlassVec2(0f, 14f));
            int guard = 0;
            bool sawInFlightBeforeImpact = landSim.GetBodyRef(1).InFlight;
            while (guard < 90)
            {
                landSim.StepOnce(Dt);
                guard++;
                landSim.TryGetBody(launched, out GlassBody lb);
                if (!lb.InFlight) break;
            }
            Assert.IsTrue(sawInFlightBeforeImpact);
            Assert.Less(guard, 90, "launched cup must hit target cup within 90 steps");
            landSim.TryGetBody(launched, out GlassBody landed);
            Assert.IsFalse(landed.InFlight, "InFlight cleared after hitting cup");
            Assert.AreEqual(0, landed.Ending, "Ending settled back to 0 at end of step");
            Assert.AreEqual(GlassTierCatalog.Get(1).Heft, landed.Heft, 1e-5f);

            // Relocate to clear space with a known non-zero velocity and confirm 0.1398 slide decay resumes.
            landed.Position = new GlassVec2(0f, 0f);
            landed.Velocity = new GlassVec2(10f, 0f);
            landSim.SetBodyAt(GetSlot(landSim, launched), landed);
            float slideDecay = MathF.Pow(GlassTuning.Slide.DecayBase, Dt);
            float expectedSlide = 10f;
            for (int step = 1; step <= 5; step++)
            {
                landSim.StepOnce(Dt);
                expectedSlide *= slideDecay;
                landSim.TryGetBody(launched, out GlassBody sb);
                Assert.AreEqual(expectedSlide, sb.Velocity.X, 1e-3f, "slide decay 0.1398 after landing step " + step);
                Assert.IsFalse(sb.InFlight);
            }
        }

        private static int GetSlot(GlassSimulation sim, int handle)
        {
            Assert.IsTrue(sim.TryGetSlot(handle, out int slot));
            return slot;
        }

        [Test]
        public void ChainHopInheritanceExponentAndSettleClearingMatchJuiceOriginal()
        {
            // ExecuteFusion hop inheritance: non-zero min, non-zero kept when the other is 0.
            int[,] cases = { { 0, 0 }, { 0, 3 }, { 2, 0 }, { 3, 5 }, { 4, 2 } };
            int[] expected = { 0, 3, 2, 3, 2 };
            for (int c = 0; c < cases.GetLength(0); c++)
            {
                var sim = new GlassSimulation();
                int hA = sim.SpawnGlass(2, new GlassVec2(-2f, 0f), new GlassVec2(0f, 0f), 1f);
                int hB = sim.SpawnGlass(2, new GlassVec2(2f, 0f), new GlassVec2(0f, 0f), 1f);
                sim.GetBodyRef(0).ChainHop = cases[c, 0];
                sim.GetBodyRef(1).ChainHop = cases[c, 1];
                int resultHandle = 0;
                sim.Fused += delegate (GlassFusionEvent e) { resultHandle = e.ResultHandle; };
                Assert.IsTrue(sim.ExecuteFusion(hA, hB));
                sim.TryGetBody(resultHandle, out GlassBody result);
                Assert.AreEqual(expected[c], result.ChainHop, "fusion ChainHop inheritance case " + c);
            }

            // PropagateChain exponent exp = hop - freeHops - 1 (freeHops=1): hop=2 gives exp=0 (no boost).
            var simLow = new GlassSimulation { SkipRestingSteps = false, CollisionMode = GlassCollisionMode.PairFootprint };
            int lowA = simLow.SpawnGlass(4, new GlassVec2(0f, 1f), default(GlassVec2), 1f);
            int lowB = simLow.SpawnGlass(6, new GlassVec2(0f, -3f), default(GlassVec2), 1f);
            simLow.GetBodyRef(0).NoFuse = true;
            simLow.GetBodyRef(1).NoFuse = true;
            PlacePairAtExactClearance(simLow, lowA, lowB, -0.05f);
            simLow.GetBodyRef(0).ChainHop = 2;
            simLow.GetBodyRef(1).ChainHop = 2;
            simLow.CollectRestingContacts(Dt);
            simLow.PropagateChain();
            Assert.IsFalse(simLow.ChainActive, "hop <= freeHops+1 (hop=2, freeHops=1) must not trigger chain mass boost");
            Assert.AreEqual(2, simLow.GetBodyAt(1).ChainHop, "BFS keeps equal hop neighbors unchanged");

            var simBoost = new GlassSimulation { SkipRestingSteps = false, CollisionMode = GlassCollisionMode.PairFootprint };
            int bA = simBoost.SpawnGlass(4, new GlassVec2(0f, 1f), default(GlassVec2), 1f);
            int bB = simBoost.SpawnGlass(6, new GlassVec2(0f, -3f), default(GlassVec2), 1f);
            simBoost.GetBodyRef(0).NoFuse = true;
            simBoost.GetBodyRef(1).NoFuse = true;
            PlacePairAtExactClearance(simBoost, bA, bB, -0.05f);
            simBoost.CollectRestingContacts(Dt);
            simBoost.PropagateChain();
            float baseInvSum = PairInvHeftSum(simBoost);

            simBoost.GetBodyRef(0).ChainHop = 4;
            simBoost.CollectRestingContacts(Dt);
            simBoost.PropagateChain();
            Assert.IsTrue(simBoost.ChainActive, "hop=4 (exp=2) activates chain mass boost");
            Assert.GreaterOrEqual(simBoost.GetBodyAt(1).ChainHop, 3, "BFS propagates hop to neighbor");
            Assert.Less(PairInvHeftSum(simBoost), baseInvSum * 0.7f, "chain mass boost lowers InvHeftSum");

            // ForgetSettledChains clears low-speed ChainHop even while Growth < 1 (no Growth>=1 restriction).
            var simSolo = new GlassSimulation { SkipRestingSteps = false };
            simSolo.SpawnGlass(4, new GlassVec2(0f, 0f), default(GlassVec2), 0.3f);
            simSolo.GetBodyRef(0).ChainHop = 6;
            simSolo.StepOnce(Dt);
            Assert.AreEqual(0, simSolo.GetBodyAt(0).ChainHop, "settled ChainHop cleared regardless of Growth");
        }

        private static void PlacePairAtExactClearance(GlassSimulation sim, int hA, int hB, float targetClearance)
        {
            sim.TryGetSlot(hA, out int sa);
            sim.TryGetSlot(hB, out int sb);
            GlassBody b = sim.GetBodyAt(sb);
            float bx = b.Position.X, by = b.Position.Y;
            float lo = 0f, hi = 20f;
            for (int i = 0; i < 50; i++)
            {
                float sep = (lo + hi) * 0.5f;
                GlassBody a = sim.GetBodyAt(sa);
                a.Position = new GlassVec2(bx, by - sep);
                sim.SetBodyAt(sa, a);
                float clr = sim.MeasurePairClearance(sa, sb, out _);
                if (clr < targetClearance) lo = sep;
                else hi = sep;
            }
            GlassBody fa = sim.GetBodyAt(sa);
            fa.Position = new GlassVec2(bx, by - (lo + hi) * 0.5f);
            sim.SetBodyAt(sa, fa);
            Assert.AreEqual(targetClearance, sim.MeasurePairClearance(sa, sb, out _), 2e-3f);
        }

        private static float PairInvHeftSum(GlassSimulation sim)
        {
            for (int i = 0; i < sim.RestingContactCount; i++)
            {
                if (sim.GetRestingContact(i).SlotB >= 0) return sim.GetRestingContact(i).InvHeftSum;
            }
            Assert.Fail("pair contact expected");
            return 0f;
        }

        [Test]
        public void RicochetFormulaAndRailBounces_DecrementRicochetsThenNormalWall()
        {
            var sim = new GlassSimulation();
            GlassVec2 n = sim.Table.InwardNormal[3];
            GlassVec2 v = new GlassVec2(-30f, 10f);
            GlassVec2 rv = sim.RicochetVelocity(v, 3);
            float speed = v.Length;
            float cos = MathF.Abs(GlassVec2.Dot(v, n)) / speed;
            float sin = MathF.Sqrt(MathF.Max(0f, 1f - cos * cos));
            float keep = MathF.Sqrt(0.36f * cos * cos + 0.81f * sin * sin);
            Assert.AreEqual(speed * keep, rv.Length, 1e-3f, "ricochet speed scaled by keep");
            float vnAfter = GlassVec2.Dot(rv, n);
            Assert.Greater(vnAfter, 0f, "normal component reversed to point inward");
            Assert.AreEqual(-GlassVec2.Dot(v, n) * keep, vnAfter, 1e-3f, "mirrored normal component scaled by keep");

            var flightSim = new GlassSimulation { SkipRestingSteps = false };
            int h = flightSim.Launch(2, new GlassVec2(-3f, 4f), new GlassVec2(-42f, 20f));
            int prevLeft = 4;
            int transitions = 0;

            for (int step = 0; step < 220; step++)
            {
                flightSim.Step(Dt);
                GlassBody after = flightSim.GetBodyAt(GetSlot(flightSim, h));
                Assert.GreaterOrEqual(flightSim.MinTableClearance(in after), -1e-3f, "stays inside table step " + step);
                Assert.LessOrEqual(after.RicochetsLeft, prevLeft, "RicochetsLeft never increases");
                Assert.GreaterOrEqual(after.RicochetsLeft, 0);

                if (after.RicochetsLeft < prevLeft)
                {
                    Assert.AreEqual(prevLeft - 1, after.RicochetsLeft, "decrement by exactly one per rail hit");
                    transitions++;
                }
                prevLeft = after.RicochetsLeft;
                if (prevLeft == 0) break;
            }

            Assert.AreEqual(4, transitions, "all four ricochets consumed");
            Assert.AreEqual(0, flightSim.GetBodyAt(GetSlot(flightSim, h)).RicochetsLeft);

            for (int step = 0; step < 120; step++)
            {
                flightSim.Step(Dt);
                GlassBody b = flightSim.GetBodyAt(GetSlot(flightSim, h));
                Assert.AreEqual(0, b.RicochetsLeft);
                Assert.GreaterOrEqual(flightSim.MinTableClearance(in b), -1e-3f, "clamped inside after ricochets exhausted");
            }
        }

        [Test]
        public void ApplyRadialImpulse_DistanceFalloffHeftDivisionAndGuards()
        {
            var sim = new GlassSimulation();
            float radius = 4f;
            float force = 10f;
            GlassVec2 center = new GlassVec2(1f, -2f);

            GlassVec2 dir1 = new GlassVec2(0.6f, 0.8f);
            int h0 = sim.SpawnGlass(2, WithFootCenter(0, 2, center).Position, new GlassVec2(0f, 0f));
            GlassBody atHalf = WithFootCenter(0, 2, center + dir1 * (radius * 0.5f));
            int h1 = sim.SpawnGlass(2, atHalf.Position, new GlassVec2(0f, 0f));
            GlassBody outside = WithFootCenter(0, 2, center + new GlassVec2(radius * 2f, 0f));
            int h2 = sim.SpawnGlass(2, outside.Position, new GlassVec2(0f, 0f));

            float heft = GlassTierCatalog.Get(2).Heft;
            int stateBefore = sim.StateVersion;
            sim.ApplyRadialImpulse(center, 0f, force);
            sim.ApplyRadialImpulse(center, radius, 0f);
            Assert.AreEqual(stateBefore, sim.StateVersion, "non-positive radius/force is a no-op");

            sim.ApplyRadialImpulse(center, radius, force);

            sim.TryGetBody(h0, out GlassBody b0);
            Assert.IsFalse(float.IsNaN(b0.Velocity.X) || float.IsNaN(b0.Velocity.Y));
            Assert.AreEqual(force / heft, b0.Velocity.X, 1e-3f, "dist=0 fallback direction is +X with full magnitude");
            Assert.AreEqual(0f, b0.Velocity.Y, 1e-4f);

            sim.TryGetBody(h1, out GlassBody b1);
            float expectedHalf = 0.5f * force / heft;
            Assert.AreEqual(dir1.X * expectedHalf, b1.Velocity.X, 1e-3f);
            Assert.AreEqual(dir1.Y * expectedHalf, b1.Velocity.Y, 1e-3f);

            sim.TryGetBody(h2, out GlassBody b2);
            Assert.AreEqual(0f, b2.Velocity.Length, 1e-5f, "body outside radius unaffected");
        }

        [Test]
        public void FusionAndFlight_SteadyStateZeroAllocationWithSubscribers()
        {
            var sim = new GlassSimulation { SkipRestingSteps = false };
            int[] counters = new int[4];
            sim.Fused = delegate (GlassFusionEvent e) { counters[0]++; };
            sim.Spawned = delegate (GlassSpawnEvent e) { counters[1]++; };
            sim.Removed = delegate (GlassRemoveEvent e) { counters[2]++; };
            sim.Contact = delegate (GlassContactEvent e) { counters[3]++; };

            Action cycle = delegate
            {
                PlacePairInFuseBand(sim, 1, out _, out _);
                for (int i = 0; i < 5; i++) sim.StepOnce(Dt);
            };

            // Warm up fusion spawn/remove/dictionary free-list reuse and flight paths.
            for (int w = 0; w < 20; w++) cycle();
            for (int i = 0; i < 6; i++)
            {
                float x = -4f + i * 1.6f;
                sim.Launch(2, new GlassVec2(x, -2f), new GlassVec2(-30f + i * 10f, 5f));
            }
            for (int i = 0; i < 90; i++) sim.StepOnce(Dt);

            GC.Collect();
            long before = AllocMeter.ReadBytes();
            for (int step = 0; step < 100; step++)
            {
                if (step % 10 == 0) PlacePairInFuseBand(sim, 1, out _, out _);
                sim.StepOnce(Dt);
            }
            long allocated = AllocMeter.ReadBytes() - before;

            Assert.Greater(counters[0], 0, "fusion events fired during warmup");
            Assert.AreEqual(0L, allocated, "100 steps of fusion/flight must allocate zero GC bytes");
        }
    }
}
