using System;
using JuiceZuneloCash.Core.GlassSim;
using NUnit.Framework;

namespace JuiceZuneloCash.Tests
{
    [TestFixture]
    public class GlassSimImpactTests
    {
        private const float Dt = 1f / 60f;

        [Test]
        public void CoincidentMatchingCupsFuseExactlyOnce()
        {
            var sim = new GlassSimulation();
            sim.SpawnGlass(2, default, default);
            sim.SpawnGlass(2, default, default);
            int merges = 0;
            sim.Fused += e => merges++;
            for (int i = 0; i < 12; i++) sim.Step(Dt);
            Assert.AreEqual(1, merges);
            Assert.AreEqual(1, sim.BodyCount);
            Assert.AreEqual(3, sim.GetBodyAt(0).Tier);
        }

        [Test]
        public void CoincidentDifferentCupsSeparateWithoutAddingEnergy()
        {
            var sim = new GlassSimulation { PairHeightScale = 0.6f };
            sim.SpawnGlass(2, default, default);
            sim.SpawnGlass(5, default, default);
            GlassBody a = sim.GetBodyAt(0), b = sim.GetBodyAt(1);
            PairFootprint fp = PairShape.Compute(in a, in b, 1f, 0.6f);
            sim.GetBodyRef(0).Position = -a.FootShift;
            sim.GetBodyRef(1).Position = fp.Shift - b.FootShift;
            for (int i = 0; i < 12; i++) sim.Step(Dt);
            Assert.AreEqual(2, sim.BodyCount);
            Assert.Greater(sim.MeasurePairClearance(0, 1, out _), -0.002f);
            Assert.AreEqual(0f, sim.GetBodyAt(0).Velocity.LengthSquared);
            Assert.AreEqual(0f, sim.GetBodyAt(1).Velocity.LengthSquared);
        }

        [TestCase(0f, 1)]
        [TestCase(0.75f, 1)]
        [TestCase(0f, 17)]
        [TestCase(0.75f, 17)]
        public void FastShotResolvesThinEllipseOnTheImpactFrame(float offset, int tier)
        {
            var sim = new GlassSimulation { PairHeightScale = 0.6f, LandingSpeedCap = 12f };
            int shot = sim.Launch(tier, default, new GlassVec2(0f, 44f));
            int target = sim.SpawnGlass(2, default, default);
            GlassBody a = sim.GetBodyAt(0), b = sim.GetBodyAt(1);
            PairFootprint fp = PairShape.Compute(in a, in b, 1f, 0.6f);
            sim.GetBodyRef(0).Position = new GlassVec2(offset, -fp.Radius - 0.14f) - a.FootShift;
            sim.GetBodyRef(1).Position = -b.FootShift;
            int impacts = 0;
            GlassVec2 hitNormal = default;
            sim.CupImpact += (_, __, normal, speed) =>
            {
                hitNormal = normal;
                impacts++;
            };
            sim.Step(Dt);
            Assert.IsTrue(sim.TryGetBody(shot, out GlassBody landed));
            Assert.IsFalse(landed.InFlight);
            Assert.AreEqual(1, impacts, "first contact should be reported during the impact step");
            // Bombs retain their sideways slide on a glancing hit. Only the approach speed is capped.
            float cappedSpeed = landed.IsBomb
                ? System.Math.Abs(GlassVec2.Dot(landed.Velocity, hitNormal))
                : landed.Velocity.Length;
            Assert.LessOrEqual(cappedSpeed, sim.LandingSpeedCap + 0.001f);
            if (landed.IsBomb && offset > 0f) Assert.Greater(landed.Velocity.X, 0f);
            Assert.IsTrue(sim.TryGetBody(target, out GlassBody pushed));
            Assert.Greater(pushed.Velocity.Y, 0f);
            Assert.Greater(sim.MeasurePairClearance(0, 1, out _), -0.002f);
            for (int i = 0; i < 8; i++) sim.Step(Dt);
            Assert.AreEqual(1, impacts);
        }

        [Test]
        public void GlancingImpactPreservesApproachDirectionAndTransfersOnlyNormalRebound()
        {
            var sim = new GlassSimulation { LandingSpeedCap = 12f, LandingBounce = 0.16f };
            int target = sim.SpawnGlass(5, default, default);
            int shot = sim.Launch(2, default, default);
            PlacePairAlongY(sim, shot, target, -0.01f);
            sim.MeasurePairClearance(0, 1, out GlassVec2 n);
            var tangent = new GlassVec2(-n.Y, n.X);
            sim.GetBodyRef(1).Velocity = -n * 32f + tangent * 24f;
            sim.CollectRestingContacts(Dt);

            GlassVec2 incoming = sim.GetBodyAt(1).Velocity;
            Assert.AreEqual(-9.6f, GlassVec2.Dot(incoming, n), 1e-4f);
            Assert.AreEqual(7.2f, GlassVec2.Dot(incoming, tangent), 1e-4f);
            Assert.AreEqual(0f, sim.GetBodyAt(0).Velocity.Length, 1e-5f);
            sim.SolveContactVelocities();
            GlassVec2 relative = sim.GetBodyAt(1).Velocity - sim.GetBodyAt(0).Velocity;
            Assert.AreEqual(9.6f * sim.LandingBounce, GlassVec2.Dot(relative, n), 1e-4f);
            Assert.That(GlassVec2.Dot(relative, tangent), Is.InRange(0.01f, 7.2f));
        }

        [Test]
        public void DirectMergeKeepsBoundedMomentumAndGrowsOncePerTick()
        {
            var sim = new GlassSimulation { PairHeightScale = 0.6f, LandingSpeedCap = 12f };
            sim.Launch(2, new GlassVec2(0, -1.2f), new GlassVec2(0, 44f));
            sim.SpawnGlass(2, default, default);
            int merges = 0;
            sim.Fused += e => merges++;
            sim.Step(Dt);
            Assert.AreEqual(1, merges);
            GlassBody result = sim.GetBodyAt(0);
            Assert.AreEqual(3, result.Tier);
            Assert.That(result.Velocity.Y, Is.InRange(5.5f, 6.001f));
            Assert.AreEqual(0f, result.Growth);
            sim.Step(Dt);
            Assert.AreEqual(0.1f, sim.GetBodyAt(0).Growth, 1e-5f);
        }

        private static float PrefabToPhysics(float unityLocal) => unityLocal * (19.005f / 5.6f);

        private static void PlacePairAlongY(GlassSimulation sim, int hA, int hB, float targetClearance)
        {
            sim.TryGetSlot(hA, out int sa);
            sim.TryGetSlot(hB, out int sb);
            GlassBody b = sim.GetBodyAt(sb);
            float bx = b.Position.X;
            float by = b.Position.Y;

            // Bracket the outer monotonic branch by finding the first crossing from <target to >=target.
            float lo = -1f, hi = -1f, prevSep = 0.05f;
            GlassBody a = sim.GetBodyAt(sa);
            a.Position = new GlassVec2(bx, by - prevSep);
            sim.SetBodyAt(sa, a);
            float prevClr = sim.MeasurePairClearance(sa, sb, out _);
            for (float sep = 0.1f; sep <= 40f; sep += 0.05f)
            {
                a = sim.GetBodyAt(sa);
                a.Position = new GlassVec2(bx, by - sep);
                sim.SetBodyAt(sa, a);
                float clr = sim.MeasurePairClearance(sa, sb, out _);
                if (prevClr < targetClearance && clr >= targetClearance) { lo = prevSep; hi = sep; break; }
                prevSep = sep;
                prevClr = clr;
            }
            Assert.Greater(hi, 0f, "found outer bracket for target clearance");

            for (int i = 0; i < 50; i++)
            {
                float sep = (lo + hi) * 0.5f;
                a = sim.GetBodyAt(sa);
                a.Position = new GlassVec2(bx, by - sep);
                sim.SetBodyAt(sa, a);
                float clr = sim.MeasurePairClearance(sa, sb, out _);
                if (clr < targetClearance) lo = sep;
                else hi = sep;
            }
            a = sim.GetBodyAt(sa);
            a.Position = new GlassVec2(bx, by - (lo + hi) * 0.5f);
            sim.SetBodyAt(sa, a);
            Assert.AreEqual(targetClearance, sim.MeasurePairClearance(sa, sb, out _), 2e-3f);
        }

        // Sets vA = vB + n*impactSpeed so dot(vB - vA, n) == -impactSpeed along the actual contact normal.
        private static void SetApproachVelocity(GlassSimulation sim, int hA, int hB, float impactSpeed)
        {
            sim.TryGetSlot(hA, out int sa);
            sim.TryGetSlot(hB, out int sb);
            sim.MeasurePairClearance(sa, sb, out GlassVec2 n);
            GlassVec2 vb = sim.GetBodyAt(sb).Velocity;
            GlassBody a = sim.GetBodyAt(sa);
            a.Velocity = new GlassVec2(vb.X + n.X * impactSpeed, vb.Y + n.Y * impactSpeed);
            sim.SetBodyAt(sa, a);
        }

        private static RestingContact FindPairContact(GlassSimulation sim)
        {
            for (int i = 0; i < sim.RestingContactCount; i++)
            {
                RestingContact c = sim.GetRestingContact(i);
                if (c.SlotB >= 0) return c;
            }
            Assert.Fail("expected a pair resting contact");
            return default(RestingContact);
        }

        private static float RelativeNormalSpeed(GlassSimulation sim, in RestingContact c)
        {
            GlassVec2 va = sim.GetBodyAt(c.SlotA).Velocity;
            GlassVec2 vb = c.SlotB >= 0 ? sim.GetBodyAt(c.SlotB).Velocity : default(GlassVec2);
            return c.Normal.X * (vb.X - va.X) + c.Normal.Y * (vb.Y - va.Y);
        }

        [Test]
        public void CapLandingApproachLimitsApproachAndZeroDisablesIt()
        {
            var sim = new GlassSimulation
            {
                SkipRestingSteps = false,
                LandingSpeedCap = 16f,
                LandingBounce = 0f
            };
            int hB = sim.SpawnGlass(4, new GlassVec2(0f, 0f), new GlassVec2(0f, 0f), 1f);
            int hA = sim.Launch(1, new GlassVec2(-3f, -3f), new GlassVec2(0f, 40f));
            sim.GetBodyRef(0).NoFuse = true;
            sim.GetBodyRef(1).NoFuse = true;
            PlacePairAlongY(sim, hA, hB, -0.05f);
            SetApproachVelocity(sim, hA, hB, 40f);

            sim.CollectRestingContacts(Dt);
            RestingContact contact = FindPairContact(sim);
            float vnCapped = RelativeNormalSpeed(sim, in contact);
            Assert.AreEqual(-16f, vnCapped, 1e-3f, "vn after CapLandingApproach must equal -LandingSpeedCap (-16)");
            Assert.IsTrue(sim.TryGetBody(hA, out GlassBody afterA));
            Assert.Less(GlassVec2.Dot(afterA.Velocity, contact.Normal), 40f - 1f, "flying A slows along normal during cap");
            Assert.IsTrue(sim.TryGetBody(hB, out GlassBody afterB));
            Assert.Less(afterB.Velocity.Length, 1e-4f, "stationary non-flight B takes zero share of cap delta");

            // Both flying share half of the velocity delta.
            var simBoth = new GlassSimulation { SkipRestingSteps = false, LandingSpeedCap = 16f, LandingBounce = 0f };
            int b1 = simBoth.Launch(1, new GlassVec2(0f, -3f), new GlassVec2(0f, 20f));
            int b2 = simBoth.Launch(1, new GlassVec2(0f, 3f), new GlassVec2(0f, -20f));
            simBoth.GetBodyRef(0).NoFuse = true;
            simBoth.GetBodyRef(1).NoFuse = true;
            PlacePairAlongY(simBoth, b1, b2, -0.05f);
            SetApproachVelocity(simBoth, b1, b2, 20f);
            simBoth.TryGetSlot(b2, out int sbBoth);
            simBoth.MeasurePairClearance(0, sbBoth, out GlassVec2 nBoth);
            GlassBody bB = simBoth.GetBodyAt(sbBoth);
            bB.Velocity = new GlassVec2(-nBoth.X * 20f, -nBoth.Y * 20f);
            simBoth.SetBodyAt(sbBoth, bB);
            simBoth.CollectRestingContacts(Dt);
            RestingContact cBoth = FindPairContact(simBoth);
            Assert.AreEqual(-16f, RelativeNormalSpeed(simBoth, in cBoth), 1e-3f, "both-flight cap also yields vn = -16");
            Assert.Less(GlassVec2.Dot(simBoth.GetBodyAt(cBoth.SlotA).Velocity, cBoth.Normal), 20f - 1f, "A normal speed reduced");
            Assert.Greater(GlassVec2.Dot(simBoth.GetBodyAt(cBoth.SlotB).Velocity, cBoth.Normal), -20f + 1f, "B approach speed reduced");

            // Two normal (non-flight, non-Ending2) bodies are not capped by CapLandingApproach (solver handles them).
            var simNormal = new GlassSimulation { SkipRestingSteps = false, LandingSpeedCap = 16f, LandingBounce = 0f };
            simNormal.SpawnGlass(4, new GlassVec2(0f, 0f), new GlassVec2(0f, 0f), 1f);
            simNormal.SpawnGlass(2, new GlassVec2(0f, -3f), new GlassVec2(0f, 40f), 1f);
            simNormal.GetBodyRef(0).NoFuse = true;
            simNormal.GetBodyRef(1).NoFuse = true;
            PlacePairAlongY(simNormal, 1, 2, -0.05f);
            SetApproachVelocity(simNormal, 1, 2, 40f);
            simNormal.CollectRestingContacts(Dt);
            RestingContact cNormal = FindPairContact(simNormal);
            Assert.AreEqual(-40f, RelativeNormalSpeed(simNormal, in cNormal), 1e-2f, "normal pair vn untouched before solver");

            // LandingSpeedCap = 0 disables cap on a fresh landing pair.
            var simNoCap = new GlassSimulation { SkipRestingSteps = false, LandingSpeedCap = 0f, LandingBounce = 0f };
            simNoCap.SpawnGlass(4, new GlassVec2(0f, 0f), default(GlassVec2), 1f);
            int hNoCap = simNoCap.Launch(1, new GlassVec2(0f, -3f), new GlassVec2(0f, 40f));
            simNoCap.GetBodyRef(0).NoFuse = true;
            simNoCap.GetBodyRef(1).NoFuse = true;
            PlacePairAlongY(simNoCap, hNoCap, 1, -0.05f);
            SetApproachVelocity(simNoCap, hNoCap, 1, 40f);
            simNoCap.CollectRestingContacts(Dt);
            RestingContact cNoCap = FindPairContact(simNoCap);
            Assert.AreEqual(-40f, RelativeNormalSpeed(simNoCap, in cNoCap), 1e-2f, "LandingSpeedCap=0 disables approach cap");

            for (int i = 0; i < 10; i++) simNoCap.StepOnce(Dt);
            for (int i = 0; i < simNoCap.BodyCount; i++)
            {
                GlassBody b = simNoCap.GetBodyAt(i);
                Assert.IsFalse(float.IsNaN(b.Position.X) || float.IsNaN(b.Velocity.X) || float.IsInfinity(b.Velocity.X));
                Assert.Less(b.Velocity.Length, 60f, "no velocity explosion after uncapped impact");
            }

            // Also verify Capsule collision mode directly.
            var simCap = new GlassSimulation
            {
                CollisionMode = GlassCollisionMode.Capsule,
                SkipRestingSteps = false,
                LandingSpeedCap = 16f,
                LandingBounce = 0.1f
            };
            int hcB = simCap.SpawnGlass(4, new GlassVec2(0f, 0f), default(GlassVec2), 1f);
            int hcA = simCap.Launch(1, new GlassVec2(0f, -3f), new GlassVec2(0f, 40f));
            simCap.ConfigureCapsule(hcB, 0f, PrefabToPhysics(0.115f), PrefabToPhysics(0.36f), PrefabToPhysics(0.22f));
            simCap.ConfigureCapsule(hcA, 0f, PrefabToPhysics(0.115f), PrefabToPhysics(0.36f), PrefabToPhysics(0.22f));
            simCap.GetBodyRef(0).NoFuse = true;
            simCap.GetBodyRef(1).NoFuse = true;
            PlacePairAlongY(simCap, hcA, hcB, -0.05f);
            SetApproachVelocity(simCap, hcA, hcB, 40f);
            simCap.CollectRestingContacts(Dt);
            RestingContact cCap = FindPairContact(simCap);
            Assert.AreEqual(-16f, RelativeNormalSpeed(simCap, in cCap), 1e-3f, "Capsule mode CapLandingApproach gives vn = -16");
            Assert.AreEqual(1.6f, cCap.Target, 1e-3f, "Capsule mode bounce Target = 0.1*16 = 1.6");
        }

        [Test]
        public void LandingBounceAppliesAboveThresholdAndZeroIsInelastic()
        {
            float vnBounce0 = RunHeadOnPostSolveVn(20f, 0f, 0f, out float target0);
            float vnBounce01 = RunHeadOnPostSolveVn(20f, 0.1f, 0f, out float target01);
            float vnBounce05 = RunHeadOnPostSolveVn(20f, 0.5f, 0f, out float target05);

            Assert.AreEqual(0f, target0, 1e-4f);
            Assert.AreEqual(2f, target01, 1e-3f, "Target = -LandingBounce * vnCapped = -0.1*(-20) = 2");
            Assert.Less(MathF.Abs(vnBounce0), 0.05f, "LandingBounce=0 is inelastic (no rebound)");
            Assert.Greater(vnBounce01, 1.2f, "LandingBounce=0.1 produces positive separation velocity");
            Assert.Less(vnBounce01, 3.5f, "capped by cap 0 with moderate bounce stays well below huge rebound");
            Assert.Greater(vnBounce05, vnBounce01 + 2f, "larger bounce gives larger separation speed");

            // With LandingSpeedCap=12 and impact 40, vn is first capped to -12 then bounce=0.25 targets +3.
            float vnCappedBounce = RunHeadOnPostSolveVn(40f, 0.25f, 12f, out float targetCapped);
            Assert.AreEqual(3f, targetCapped, 1e-3f, "Target uses vn AFTER cap (-12), not raw -40");
            Assert.Greater(vnCappedBounce, 2.5f);
            Assert.Less(vnCappedBounce, 3.5f);

            // Impact speed 0.5 below RestitutionThreshold (0.9756) must not produce bounce target.
            float vnLow = RunHeadOnPostSolveVn(0.5f, 0.5f, 0f, out float targetLow);
            Assert.AreEqual(0f, targetLow, 1e-5f, "below 0.9756 threshold bounce is not armed");
            Assert.Less(MathF.Abs(vnLow), 0.05f, "slow impact settles without rebound");
        }

        private static float RunHeadOnPostSolveVn(float impactSpeed, float bounce, float speedCap, out float target)
        {
            var sim = new GlassSimulation
            {
                SkipRestingSteps = false,
                LandingBounce = bounce,
                LandingSpeedCap = speedCap
            };
            sim.SpawnGlass(4, new GlassVec2(0f, 0f), default(GlassVec2), 1f);
            int hA = sim.Launch(1, new GlassVec2(0f, -3f), new GlassVec2(0f, impactSpeed));
            sim.GetBodyRef(0).NoFuse = true;
            sim.GetBodyRef(1).NoFuse = true;
            PlacePairAlongY(sim, hA, 1, -0.05f);
            SetApproachVelocity(sim, hA, 1, impactSpeed);

            sim.CollectRestingContacts(Dt);
            RestingContact c = FindPairContact(sim);
            target = c.Target;
            sim.SolveContactVelocities();
            RestingContact after = sim.GetRestingContact(IndexOfContact(sim, c.Key));
            return RelativeNormalSpeed(sim, in after);
        }

        private static int IndexOfContact(GlassSimulation sim, long key)
        {
            for (int i = 0; i < sim.RestingContactCount; i++)
            {
                if (sim.GetRestingContact(i).Key == key) return i;
            }
            Assert.Fail("contact key not found after SolveContactVelocities");
            return 0;
        }

        [Test]
        public void LandingGripAppliedOnFlightContactAndNormalGripOnResting()
        {
            var sim = new GlassSimulation { SkipRestingSteps = false, LandingGrip = 0.33f };

            sim.SpawnGlass(4, new GlassVec2(0f, 0f), default(GlassVec2), 1f);
            int hA = sim.Launch(1, new GlassVec2(0f, -3f), new GlassVec2(0f, 10f));
            sim.GetBodyRef(0).NoFuse = true;
            sim.GetBodyRef(1).NoFuse = true;
            PlacePairAlongY(sim, hA, 1, -0.02f);
            sim.CollectRestingContacts(Dt);
            RestingContact flightC = FindPairContact(sim);
            Assert.IsFalse(flightC.Fuses);
            Assert.AreEqual(0.33f, flightC.Friction, 1e-5f, "flight/landing contact uses LandingGrip");

            var normalSim = new GlassSimulation { SkipRestingSteps = false, LandingGrip = 0.33f };
            int n0 = normalSim.SpawnGlass(2, new GlassVec2(0f, 0f), default(GlassVec2), 1f);
            int n1 = normalSim.SpawnGlass(4, new GlassVec2(0f, -3f), default(GlassVec2), 1f);
            normalSim.GetBodyRef(0).NoFuse = true;
            normalSim.GetBodyRef(1).NoFuse = true;
            PlacePairAlongY(normalSim, n0, n1, -0.02f);
            normalSim.CollectRestingContacts(Dt);
            RestingContact normalC = FindPairContact(normalSim);
            Assert.AreEqual(GlassTuning.Contact.Grip, normalC.Friction, 1e-5f, "normal contact uses GlassTuning.Contact.Grip (0.15)");

            var fuseSim = new GlassSimulation { SkipRestingSteps = false, LandingGrip = 0.33f };
            int f0 = fuseSim.SpawnGlass(2, new GlassVec2(0f, 0f), default(GlassVec2), 1f);
            int f1 = fuseSim.SpawnGlass(2, new GlassVec2(-3f, 0f), default(GlassVec2), 1f);
            PlacePairAlongY(fuseSim, f0, f1, GlassTuning.Fusion.FuseGap * 0.5f);
            fuseSim.CollectRestingContacts(Dt);
            bool foundFuse = false;
            for (int i = 0; i < fuseSim.RestingContactCount; i++)
            {
                RestingContact fc = fuseSim.GetRestingContact(i);
                if (fc.SlotB >= 0 && fc.Fuses)
                {
                    foundFuse = true;
                    Assert.AreEqual(GlassTuning.Contact.Grip, fc.Friction, 1e-5f, "Fuses contact keeps normal Grip");
                    float clrF = fuseSim.MeasurePairClearance(fc.SlotA, fc.SlotB, out _);
                    float expectedTarget = clrF > 0f ? -(clrF * (1f / Dt)) : 0f;
                    Assert.AreEqual(expectedTarget, fc.Target, 1e-3f, "Fuses contact Target follows MakeContact formula (not forced 0)");
                }
            }
            Assert.IsTrue(foundFuse, "fuse-band pair produced a Fuses contact");
        }

        [Test]
        public void RicochetKeepPropertiesScaleBounceVelocityAndMaxRicochetsWired()
        {
            var sim = new GlassSimulation();
            Assert.AreEqual(0.25f, sim.LandingBounce, 1e-6f, "kernel default LandingBounce = Juice ImpactBounce");
            Assert.AreEqual(16f, sim.LandingSpeedCap, 1e-6f, "kernel default LandingSpeedCap = Juice ImpactSpeedCap");
            Assert.AreEqual(0.1f, sim.LandingGrip, 1e-6f, "kernel default LandingGrip = Juice ImpactGrip");

            int edge = 3;
            GlassVec2 n = sim.Table.InwardNormal[edge];
            GlassVec2 v = new GlassVec2(-n.X * 30f, -n.Y * 30f); // pure head-on into side rail
            float rvDefault = sim.RicochetVelocity(v, edge).Length;
            sim.RicochetKeepHeadOn = 0.3f;
            float rvHead = sim.RicochetVelocity(v, edge).Length;
            Assert.AreEqual(18f, rvDefault, 1e-3f, "default head-on keep 0.6 -> 30*0.6");
            Assert.AreEqual(9f, rvHead, 1e-3f, "head-on keep 0.3 -> 30*0.3");
            Assert.AreEqual(0.5f, rvHead / rvDefault, 1e-4f);

            sim.RicochetKeepGlancing = 0.4f;
            Assert.AreEqual(0.4f, sim.RicochetKeepGlancing, 1e-6f);

            sim.MaxRicochets = 2;
            int h = sim.Launch(2, new GlassVec2(0f, -4f), new GlassVec2(0f, 30f));
            sim.TryGetBody(h, out GlassBody launched);
            Assert.AreEqual(2, launched.RicochetsLeft, "Launch uses sim.MaxRicochets for RicochetsLeft");

            var defaultSim = new GlassSimulation();
            int hd = defaultSim.Launch(2, new GlassVec2(0f, -4f), new GlassVec2(0f, 30f));
            defaultSim.TryGetBody(hd, out GlassBody ld);
            Assert.AreEqual(4, ld.RicochetsLeft);
        }

        [Test]
        public void ImpactQuantitativeComparison_BoundedAcrossThreeProfiles()
        {
            RunImpactPileScenario("Scene1_Cap0_Bounce0", 0f, 0f, 0.1f);
            RunImpactPileScenario("Scene2_JuiceOriginal_Cap16_Bounce0.25", 16f, 0.25f, 0.1f);
            RunImpactPileScenario("Scene3_Recommended_Cap12_Bounce0.05", 12f, 0.05f, 0.1f);
        }

        private static void RunImpactPileScenario(string label, float cap, float bounce, float grip)
        {
            var sim = new GlassSimulation
            {
                CollisionMode = GlassCollisionMode.Capsule,
                SkipRestingSteps = false,
                LandingSpeedCap = cap,
                LandingBounce = bounce,
                LandingGrip = grip,
                FuseGapOverride = 0.05f
            };

            float sx = PrefabToPhysics(0.36f);
            float sy = PrefabToPhysics(0.22f);
            float offY = PrefabToPhysics(0.115f);

            var positions = new (float x, float y, int tier)[]
            {
                (0f, 0f, 4),
                (-1.6f, 0.05f, 3), (1.6f, 0.05f, 3),
                (-1.5f, 0.95f, 3), (1.5f, 0.95f, 3),
                (-2.9f, 0.2f, 4), (2.9f, 0.2f, 4),
            };
            for (int i = 0; i < positions.Length; i++)
            {
                var p = positions[i];
                int h = sim.SpawnGlass(p.tier, new GlassVec2(p.x, p.y - offY), default(GlassVec2), 1f);
                sim.ConfigureCapsule(h, 0f, offY, sx, sy);
                sim.GetBodyRef(i).NoFuse = true;
            }
            for (int i = 0; i < positions.Length; i++)
            {
                for (int j = i + 1; j < positions.Length; j++)
                {
                    Assert.Greater(sim.MeasurePairClearance(i, j, out _), 0.05f, "initial pile cups must not overlap");
                }
            }

            int hShooter = sim.Launch(2, new GlassVec2(0f, -5.5f - offY), new GlassVec2(0f, 44f));
            sim.ConfigureCapsule(hShooter, 0f, offY, sx, sy);
            sim.TryGetSlot(hShooter, out int shooterSlot);

            var startPos = new GlassVec2[sim.BodyCount];
            for (int i = 0; i < sim.BodyCount; i++) startPos[i] = sim.GetBodyAt(i).Position;

            float maxBystanderSpeedAfterContact = 0f;
            float maxBySpeedFirstImpactWindow = 0f;
            int contactStep = -1;
            float maxOverlap = 0f;
            float maxByDisplacement = 0f;

            for (int step = 0; step < 60; step++)
            {
                sim.StepOnce(Dt);
                if (contactStep < 0)
                {
                    for (int i = 0; i < positions.Length; i++)
                    {
                        if (sim.MeasurePairClearance(shooterSlot, i, out _) <= 0.05f) { contactStep = step; break; }
                    }
                }
                if (contactStep < 0) continue;

                if (step <= contactStep + 20)
                {
                    for (int i = 0; i < positions.Length; i++)
                    {
                        float sp = sim.GetBodyAt(i).Velocity.Length;
                        if (sp > maxBySpeedFirstImpactWindow) maxBySpeedFirstImpactWindow = sp;
                    }
                }

                if (step >= contactStep + 1 && step <= contactStep + 20)
                {
                    for (int i = 0; i < positions.Length; i++)
                    {
                        float sp = sim.GetBodyAt(i).Velocity.Length;
                        if (sp > maxBystanderSpeedAfterContact) maxBystanderSpeedAfterContact = sp;
                    }
                }

                if (contactStep >= 0 && step >= contactStep + 1 && step <= contactStep + 20)
                {
                    for (int i = 1; i < sim.BodyCount; i++)
                    {
                        float sp = sim.GetBodyAt(i).Velocity.Length;
                        if (sp > maxBystanderSpeedAfterContact) maxBystanderSpeedAfterContact = sp;
                    }
                }

                if (step <= contactStep + 6)
                {
                    for (int i = 0; i < sim.BodyCount; i++)
                    {
                        for (int j = i + 1; j < sim.BodyCount; j++)
                        {
                            float clr = sim.MeasurePairClearance(i, j, out _);
                            float ov = -clr;
                            if (ov > maxOverlap) maxOverlap = ov;
                        }
                    }
                }

                for (int i = 0; i < positions.Length; i++)
                {
                    GlassVec2 p = sim.GetBodyAt(i).Position;
                    GlassVec2 d = p - startPos[i];
                    if (d.Length > maxByDisplacement) maxByDisplacement = d.Length;
                }

                for (int i = 0; i < sim.BodyCount; i++)
                {
                    GlassBody b = sim.GetBodyAt(i);
                    Assert.IsFalse(float.IsNaN(b.Position.X) || float.IsNaN(b.Velocity.X) || float.IsInfinity(b.Position.X));
                    Assert.Less(b.Velocity.Length, 80f, "no runaway velocity in " + label);
                }
            }

            sim.TryGetSlot(hShooter, out int slotShooter);
            GlassBody shooter = sim.GetBodyAt(slotShooter);
            Console.WriteLine(string.Format(
                "[ImpactCompare] {0}: contactStep={1} maxBystanderSpeed(0-20 from contact)={2:F3} maxBystanderSpeed(1-20 after contact)={3:F3} maxBystanderDisp60={4:F3} maxOverlap(first6)={5:F4} finalShooterSpeed={6:F3}",
                label, contactStep, maxBySpeedFirstImpactWindow, maxBystanderSpeedAfterContact, maxByDisplacement, maxOverlap, shooter.Velocity.Length));

            Assert.Less(maxOverlap, 1.5f, "no explosive deep interpenetration in " + label);
            Assert.Less(maxBystanderSpeedAfterContact, 45f, "bystander speeds stay bounded in " + label);
        }
    }
}
