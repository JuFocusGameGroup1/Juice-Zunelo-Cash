using System;
using JuiceZuneloCash.Core.GlassSim;
using NUnit.Framework;

namespace JuiceZuneloCash.Tests
{
    [TestFixture]
    public class GlassSimCapsuleTests
    {
        private const float Dt = 1f / 60f;

        private static float PrefabToPhysics(float unityLocal) => unityLocal * (19.005f / 5.6f);

        private static void ConfigurePrefabLikeCapsule(GlassSimulation sim, int handle, float unityScale = 1f)
        {
            // Matches Cup.prefab baseline horizontal capsule size (0.36, 0.22) and centerLocal ≈ (0, 0.115) in world units (k inverse).
            float sizeX = PrefabToPhysics(0.36f) * unityScale;
            float sizeY = PrefabToPhysics(0.22f) * unityScale;
            float offY = PrefabToPhysics(0.115f) * unityScale;
            Assert.IsTrue(sim.ConfigureCapsule(handle, 0f, offY, sizeX, sizeY));
        }

        private static GlassBody BodyWithCapsuleAtCenter(float cx, float cy, float offYPhys, float sxPhys, float syPhys)
        {
            GlassBody b = GlassBody.Create(0, 1, new GlassVec2(cx, cy - offYPhys), default(GlassVec2), 1f);
            return GlassSimulation.ConfigureCapsuleBody(in b, 0f, offYPhys, sxPhys, syPhys);
        }

        [Test]
        public void CapsuleClearanceGeometryCases()
        {
            // Two horizontal capsules stacked vertically, just touching (segY distance 0.4, radiusSum 0.4).
            float clr = FootprintMath.CapsuleClearance(new GlassVec2(0f, 0f), new GlassVec2(0.2f, 0f),
                new GlassVec2(0f, 0.4f), new GlassVec2(0.2f, 0f), 0.4f, out GlassVec2 n);
            Assert.AreEqual(0f, clr, 1e-5f);
            Assert.AreEqual(0f, n.X, 1e-5f);
            Assert.AreEqual(1f, n.Y, 1e-5f, "normal points from A to B");

            // Parallel segments with X offset still overlap -> purely vertical separation normal.
            clr = FootprintMath.CapsuleClearance(new GlassVec2(0f, 0f), new GlassVec2(0.2f, 0f),
                new GlassVec2(0.15f, 0.4f), new GlassVec2(0.2f, 0f), 0.4f, out n);
            Assert.AreEqual(0f, clr, 1e-5f);
            Assert.AreEqual(0f, n.X, 1e-4f, "parallel overlapping segments normal purely vertical");
            Assert.AreEqual(1f, n.Y, 1e-5f);

            // Side-by-side along X with exact segment endpoint gap = radiusSum (0.4): seg 0.2 + 0.2 + gap 0.4 -> center dx 0.8.
            clr = FootprintMath.CapsuleClearance(new GlassVec2(0f, 0f), new GlassVec2(0.2f, 0f),
                new GlassVec2(0.8f, 0f), new GlassVec2(0.2f, 0f), 0.4f, out n);
            Assert.AreEqual(0f, clr, 1e-5f);
            Assert.AreEqual(1f, n.X, 1e-5f);
            Assert.AreEqual(0f, n.Y, 1e-5f);

            // Deep overlap along Y (d = 0.1 vs radiusSum 0.4 -> clearance = -0.3).
            clr = FootprintMath.CapsuleClearance(new GlassVec2(0f, 0f), new GlassVec2(0.2f, 0f),
                new GlassVec2(0f, 0.1f), new GlassVec2(0.2f, 0f), 0.4f, out n);
            Assert.AreEqual(-0.3f, clr, 1e-5f);
            Assert.AreEqual(1f, n.Y, 1e-5f);

            // Fully coincident centers -> fallback normal (0,1), no NaN, clearance = -radiusSum.
            clr = FootprintMath.CapsuleClearance(new GlassVec2(1f, 2f), new GlassVec2(0.2f, 0f),
                new GlassVec2(1f, 2f), new GlassVec2(0.2f, 0f), 0.4f, out n);
            Assert.AreEqual(-0.4f, clr, 1e-5f);
            Assert.IsFalse(float.IsNaN(n.X) || float.IsNaN(n.Y));
            Assert.AreEqual(0f, n.X, 1e-6f);
            Assert.AreEqual(1f, n.Y, 1e-5f);

            // Point-like capsules (segHalf = 0) at distance 0.5 with radiusSum 0.4 -> clearance 0.1.
            clr = FootprintMath.CapsuleClearance(new GlassVec2(0f, 0f), new GlassVec2(0f, 0f),
                new GlassVec2(0.5f, 0f), new GlassVec2(0f, 0f), 0.4f, out n);
            Assert.AreEqual(0.1f, clr, 1e-5f);
            Assert.AreEqual(1f, n.X, 1e-5f);

            // Perpendicular capsules: A=(-0.5..0.5,0), B vertical seg 0.5 centered at (0.2,1.1) -> lower tip (0.2,0.6). Distance 0.6, normal (0,1).
            clr = FootprintMath.CapsuleClearance(new GlassVec2(0f, 0f), new GlassVec2(0.5f, 0f),
                new GlassVec2(0.2f, 1.1f), new GlassVec2(0f, 0.5f), 0.3f, out n);
            Assert.AreEqual(0.3f, clr, 1e-5f);
            Assert.AreEqual(0f, n.X, 1e-5f);
            Assert.AreEqual(1f, n.Y, 1e-5f);
        }

        [Test]
        public void CapsuleModeStackAndBottomEdgeAndDefaultModeUntouched()
        {
            var defaultSim = new GlassSimulation();
            Assert.AreEqual(GlassCollisionMode.PairFootprint, defaultSim.CollisionMode, "default kernel collision mode stays PairFootprint");

            var sim = new GlassSimulation { CollisionMode = GlassCollisionMode.Capsule, SkipRestingSteps = false };
            float offY = PrefabToPhysics(0.115f);
            float sx = PrefabToPhysics(0.36f);
            float sy = PrefabToPhysics(0.22f);
            float r = sy * 0.5f;

            int hA = sim.SpawnGlass(1, new GlassVec2(0f, -1f), default(GlassVec2), 1f);
            int hB = sim.SpawnGlass(1, new GlassVec2(0f, -0.5f), default(GlassVec2), 1f);
            ConfigurePrefabLikeCapsule(sim, hA);
            ConfigurePrefabLikeCapsule(sim, hB);
            sim.GetBodyRef(0).NoFuse = true;
            sim.GetBodyRef(1).NoFuse = true;

            // Place capsule centers vertically separated by 0.85*sy (slight initial overlap) around X=0.
            GlassBody ba = sim.GetBodyAt(0);
            ba.Position = new GlassVec2(0f, -1f - offY);
            sim.SetBodyAt(0, ba);
            GlassBody bb = sim.GetBodyAt(1);
            bb.Position = new GlassVec2(0f, -1f + 0.85f * sy - offY);
            sim.SetBodyAt(1, bb);

            for (int i = 0; i < 120; i++) sim.StepOnce(Dt);

            float clr = sim.MeasurePairClearance(0, 1, out GlassVec2 normal);
            Assert.Greater(clr, -0.001f, "capsule stack must not interpenetrate beyond slop");
            Assert.Less(clr, 0.02f, "capsule stack settled near contact");

            GlassBody afterA = sim.GetBodyAt(0);
            GlassBody afterB = sim.GetBodyAt(1);
            GlassVec2 ca = sim.GetCapsuleCenter(in afterA);
            GlassVec2 cb = sim.GetCapsuleCenter(in afterB);
            Assert.Less(MathF.Abs(cb.Y - ca.Y), sy + 0.01f, "center Y distance should be about sizeY when touching");
            Assert.Greater(cb.Y - ca.Y, sy - 0.01f);

            float expectedBottom = ca.Y - (MathF.Abs(ba.CapsuleHalfSegY * afterA.Growth) + r);
            Assert.AreEqual(expectedBottom, sim.GetBottomEdgeY(in afterA), 1e-4f, "GetBottomEdgeY matches capsule true bottom");
            Assert.Less(sim.GetBottomEdgeY(in afterA), sim.GetBottomEdgeY(in afterB), "lower cup bottom below upper cup bottom");
        }

        [Test]
        public void CapsuleWallSupportMarginMatchesProjectionFormula()
        {
            var sim = new GlassSimulation { CollisionMode = GlassCollisionMode.Capsule };
            float offY = PrefabToPhysics(0.115f);
            float sx = PrefabToPhysics(0.36f);
            float sy = PrefabToPhysics(0.22f);
            float r = sy * 0.5f;
            float segX = (sx - sy) * 0.5f;

            int h = sim.SpawnGlass(1, new GlassVec2(2f, 3f), default(GlassVec2), 1f);
            ConfigurePrefabLikeCapsule(sim, h);
            GlassBody b = sim.GetBodyAt(0);
            b.Position = new GlassVec2(3f, 1f - offY); // capsule center around (3, 1)
            sim.SetBodyAt(0, b);

            b = sim.GetBodyAt(0);
            GlassVec2 center = sim.GetCapsuleCenter(in b);
            float expectedMin = float.MaxValue;
            for (int e = 0; e < 4; e++)
            {
                GlassVec2 n = sim.Table.InwardNormal[e];
                float expectedMargin = r + MathF.Abs(segX * n.X); // segY = 0 for horizontal capsule
                float edgeClear = sim.Table.DepthBehindEdge(center, e) - expectedMargin;
                if (edgeClear < expectedMin) expectedMin = edgeClear;
            }
            Assert.AreEqual(expectedMin, sim.MinTableClearance(in b), 1e-4f, "MinTableClearance uses exact capsule support radius r+|seg·n|");

            // Push near left wall then ClampAllToTable keeps MinTableClearance >= -0.0005.
            b.Position = new GlassVec2(-8f, center.Y - sim.GetCapsuleCenter(in b).Y + b.Position.Y);
            sim.SetBodyAt(0, b);
            b = sim.GetBodyAt(0);
            sim.ClampAllToTable(GlassTuning.Slop);
            b = sim.GetBodyAt(0);
            Assert.GreaterOrEqual(sim.MinTableClearance(in b), -0.001f, "ClampAllToTable keeps capsule inside table walls");
        }

        [Test]
        public void CapsuleFusionUsesOutlineGapAndFuseGapOverride()
        {
            int[] counterIn = { 0 };
            var simIn = CreateCapsuleFusionSim(0.05f, counterIn, out int hInA, out int hInB);
            float sy = PrefabToPhysics(0.22f);
            float offY = PrefabToPhysics(0.115f);
            PlaceTwoCenters(simIn, hInA, hInB, sy + 0.02f, offY);
            Assert.AreEqual(0.02f, simIn.MeasurePairClearance(0, 1, out _), 1e-4f, "outline gap is 0.02");
            simIn.StepOnce(Dt);

            Assert.AreEqual(1, counterIn[0], "pair within FuseGapOverride fuses even though outline gap > Slop");
            Assert.AreEqual(1, simIn.BodyCount);

            int[] counterOut = { 0 };
            var simOut = CreateCapsuleFusionSim(0.05f, counterOut, out int hOutA, out int hOutB);
            PlaceTwoCenters(simOut, hOutA, hOutB, sy + 0.12f, offY);
            Assert.AreEqual(0.12f, simOut.MeasurePairClearance(0, 1, out _), 1e-4f, "outline gap is 0.12");
            for (int i = 0; i < 15; i++) simOut.StepOnce(Dt);
            Assert.AreEqual(0, counterOut[0], "pair outside FuseGapOverride does not fuse");
            Assert.AreEqual(2, simOut.BodyCount);
        }

        [Test]
        public void CapsuleSapAndBruteForceContactsMatch()
        {
            var simSap = new GlassSimulation
            {
                CollisionMode = GlassCollisionMode.Capsule,
                SkipRestingSteps = false,
                FuseGapOverride = 0.06f,
                UseSweepAndPrune = true
            };
            var simBf = new GlassSimulation
            {
                CollisionMode = GlassCollisionMode.Capsule,
                SkipRestingSteps = false,
                FuseGapOverride = 0.06f,
                UseSweepAndPrune = false
            };

            var rng = new Random(20261229);
            for (int i = 0; i < 60; i++)
            {
                int tier = 1 + rng.Next(16);
                float growth = 0.5f + (float)rng.NextDouble() * 0.7f;
                float px = (float)(rng.NextDouble() * 13.0 - 6.5);
                float py = (float)(rng.NextDouble() * 14.0 - 8.0);
                var pos = new GlassVec2(px, py);
                var vel = new GlassVec2((float)(rng.NextDouble() - 0.5) * 2f, (float)(rng.NextDouble() - 0.5) * 2f);
                int hA = simSap.SpawnGlass(tier, pos, vel, growth);
                int hB = simBf.SpawnGlass(tier, pos, vel, growth);

                bool vertical = (i % 3 == 0);
                float sx = PrefabToPhysics(0.22f + (float)rng.NextDouble() * 0.3f) * (vertical ? 0.7f : 1.2f);
                float sy = PrefabToPhysics(0.22f + (float)rng.NextDouble() * 0.3f) * (vertical ? 1.4f : 0.85f);
                float offX = (float)(rng.NextDouble() - 0.5) * 0.25f;
                float offY = PrefabToPhysics(0.115f) + (float)(rng.NextDouble() - 0.5) * 0.2f;
                simSap.ConfigureCapsule(hA, offX, offY, sx, sy);
                simBf.ConfigureCapsule(hB, offX, offY, sx, sy);
                simSap.GetBodyRef(i).NoFuse = (i % 5 == 0);
                simBf.GetBodyRef(i).NoFuse = (i % 5 == 0);
            }

            for (int step = 0; step < 8; step++)
            {
                simSap.CollectRestingContacts(Dt);
                simBf.CollectRestingContacts(Dt);
                AssertRestingContactsEqual(simSap, simBf, step);

                simSap.StepOnce(Dt);
                simBf.StepOnce(Dt);
                Assert.AreEqual(simBf.BodyCount, simSap.BodyCount, "body count after step " + step);
                for (int i = 0; i < simSap.BodyCount; i++)
                {
                    GlassBody a = simSap.GetBodyAt(i);
                    GlassBody b = simBf.GetBodyAt(i);
                    Assert.AreEqual(b.Position.X, a.Position.X, 1e-5f, "position X must not depend on broadphase");
                    Assert.AreEqual(b.Position.Y, a.Position.Y, 1e-5f, "position Y must not depend on broadphase");
                }
            }
        }

        private static void AssertRestingContactsEqual(GlassSimulation sap, GlassSimulation bf, int step)
        {
            Assert.AreEqual(bf.RestingContactCount, sap.RestingContactCount, "RestingContactCount at check " + step);
            for (int i = 0; i < sap.RestingContactCount; i++)
            {
                RestingContact ca = sap.GetRestingContact(i);
                RestingContact cb = bf.GetRestingContact(i);
                Assert.AreEqual(cb.SlotA, ca.SlotA, "contact SlotA at index " + i);
                Assert.AreEqual(cb.SlotB, ca.SlotB, "contact SlotB at index " + i);
                Assert.AreEqual(cb.Key, ca.Key, "contact Key at index " + i);
                Assert.AreEqual(cb.EdgeIndex, ca.EdgeIndex, "contact EdgeIndex at index " + i);
            }
        }

        private static GlassSimulation CreateCapsuleFusionSim(float fuseGapOverride, int[] fusedCounter, out int hAOut, out int hBOut)
        {
            var sim = new GlassSimulation { CollisionMode = GlassCollisionMode.Capsule, SkipRestingSteps = false, FuseGapOverride = fuseGapOverride };
            float offY = PrefabToPhysics(0.115f);
            float sy = PrefabToPhysics(0.22f);
            float sx = PrefabToPhysics(0.36f);
            sim.Fused += delegate (GlassFusionEvent e) { fusedCounter[0]++; };
            hAOut = sim.SpawnGlass(2, new GlassVec2(0f, 0f), default(GlassVec2), 1f);
            hBOut = sim.SpawnGlass(2, new GlassVec2(0f, 2f), default(GlassVec2), 1f);
            sim.ConfigureCapsule(hAOut, 0f, offY, sx, sy);
            sim.ConfigureCapsule(hBOut, 0f, offY, sx, sy);
                        return sim;
        }

        private static void PlaceTwoCenters(GlassSimulation sim, int hA, int hB, float centerYDist, float offY)
        {
            sim.TryGetSlot(hA, out int sa);
            sim.TryGetSlot(hB, out int sb);
            GlassBody a = sim.GetBodyAt(sa);
            GlassBody b = sim.GetBodyAt(sb);
            a.Position = new GlassVec2(0f, -0.5f * centerYDist - offY);
            b.Position = new GlassVec2(0f, 0.5f * centerYDist - offY);
            sim.SetBodyAt(sa, a);
            sim.SetBodyAt(sb, b);
        }
    }
}
