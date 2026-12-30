using System.Collections.Generic;
using JuiceZuneloCash.Core.GlassSim;
using JuiceZuneloCash.Runtime.Board;
using NUnit.Framework;

namespace JuiceZuneloCash.Tests
{
    [TestFixture]
    public class GlassBoardMappingTests
    {
        [Test]
        public void FarAndNearMidpointsMapToTrayTopAndBottomWallAndRoundTrip()
        {
            TableGeometry table = TableGeometry.CreateDefault();
            float topY = (1080f - 330f) / 100f;
            float bottomWallY = (1080f - 890f) / 100f;
            float centerX = (45f + 495f) * 0.5f / 100f;
            GlassBoardMapping mapping = GlassBoardMapping.FromTable(table, topY, bottomWallY, centerX);

            GlassVec2 farMid = (table.Corners[0] + table.Corners[1]) * 0.5f;
            GlassVec2 nearMid = (table.Corners[2] + table.Corners[3]) * 0.5f;
            GlassVec2 mappedFar = mapping.ToUnity(farMid);
            GlassVec2 mappedNear = mapping.ToUnity(nearMid);

            Assert.AreEqual(centerX, mappedFar.X, 1e-5f);
            Assert.AreEqual(topY, mappedFar.Y, 1e-5f);
            Assert.AreEqual(bottomWallY, mappedNear.Y, 1e-4f);
            Assert.AreEqual(5.6f / 19.005f, mapping.UnityPerPhysics, 1e-6f);
            Assert.AreEqual(1f, mapping.UnityPerPhysics * mapping.PhysicsPerUnity, 1e-5f);

            GlassVec2[] probes =
            {
                new GlassVec2(-5f, 7f),
                new GlassVec2(6f, -9f),
                new GlassVec2(0.3f, 0.2f),
                new GlassVec2(-8.9f, -10.4f)
            };
            foreach (GlassVec2 p in probes)
            {
                GlassVec2 roundTrip = mapping.ToPhysics(mapping.ToUnity(p));
                Assert.AreEqual(p.X, roundTrip.X, 1e-5f);
                Assert.AreEqual(p.Y, roundTrip.Y, 1e-5f);
            }
        }

        [Test]
        public void DirectionVectorsScaleOnlyWithoutOffsetTranslation()
        {
            GlassBoardMapping mapping = GlassBoardMapping.CreateDefault();
            GlassVec2 v = new GlassVec2(3f, -4f);
            GlassVec2 uv = mapping.ToUnityDirection(v);
            Assert.AreEqual(v.X * mapping.UnityPerPhysics, uv.X, 1e-6f);
            Assert.AreEqual(v.Y * mapping.UnityPerPhysics, uv.Y, 1e-6f);
            Assert.AreEqual(0f, uv.LengthSquared - v.LengthSquared * mapping.UnityPerPhysics * mapping.UnityPerPhysics, 1e-4f);

            GlassVec2 back = mapping.ToPhysicsDirection(uv);
            Assert.AreEqual(v.X, back.X, 1e-5f);
            Assert.AreEqual(v.Y, back.Y, 1e-5f);
        }

        [Test]
        public void LaunchSpeedSelectionAndFusionBusinessQueueConversion()
        {
            Assert.AreEqual(41.72f, GlassBoardRules.LaunchSpeedForTier(1), 1e-4f);
            Assert.AreEqual(44.08f, GlassBoardRules.LaunchSpeedForTier(2), 1e-4f);
            Assert.AreEqual(44.08f, GlassBoardRules.LaunchSpeedForTier(16), 1e-4f);
            Assert.AreEqual(44.08f, GlassBoardRules.LaunchSpeedForTier(17), 1e-4f);

            var queue = new Queue<GlassFusionEvent>();
            GlassFusionEvent normal = new GlassFusionEvent { SourceTier = 4, ResultTier = 5, ResultHandle = 99 };
            GlassFusionEvent vanish = new GlassFusionEvent { SourceTier = 16, ResultTier = 0, ResultHandle = -1 };
            queue.Enqueue(normal);
            queue.Enqueue(vanish);

            Assert.AreEqual(2, queue.Count);
            GlassFusionEvent first = queue.Dequeue();
            GlassFusionEvent second = queue.Dequeue();
            Assert.IsFalse(GlassBoardRules.IsVanishResult(in first));
            Assert.AreEqual(5, GlassBoardRules.SessionResultingTier(in first));
            Assert.IsTrue(GlassBoardRules.IsVanishResult(in second));
            Assert.AreEqual(17, GlassBoardRules.SessionResultingTier(in second));
        }

        [Test]
        public void DefaultDesignPixelFieldsRoundTripToBaselinePhysicsCorners()
        {
            // Values written in BoardSettings defaults (rounded to 0.1 design pixel).
            GlassVec2 dFL = new GlassVec2(84.4f, 328.8f);
            GlassVec2 dFR = new GlassVec2(455.6f, 331.2f);
            GlassVec2 dNR = new GlassVec2(539.9f, 890.7f);
            GlassVec2 dNL = new GlassVec2(0.7f, 889.3f);

            GlassBoardMapping map = GlassBoardMapping.CreateDefault();
            const float ppu = 100f;
            const float dh = 1080f;
            TableGeometry custom = map.BuildTableFromDesignCorners(dFL, dFR, dNR, dNL, ppu, dh);
            TableGeometry baseline = TableGeometry.CreateDefault();

            Assert.IsTrue(GlassBoardMapping.IsTableQuadValid(custom), "default mapped design corners form a valid quad");
            for (int i = 0; i < 4; i++)
            {
                Assert.AreEqual(baseline.Corners[i].X, custom.Corners[i].X, 0.003f, "corner phys X within rounding tolerance " + i);
                Assert.AreEqual(baseline.Corners[i].Y, custom.Corners[i].Y, 0.003f, "corner phys Y within rounding tolerance " + i);
            }

            // Baseline corners map back to those rounded design pixel literals within 0.05 px rounding.
            for (int i = 0; i < 4; i++)
            {
                GlassVec2 u = map.ToUnity(baseline.Corners[i]);
                GlassVec2 d = GlassBoardMapping.UnityToDesignPx(u, ppu, dh);
                Assert.AreEqual(new[] { dFL.X, dFR.X, dNR.X, dNL.X }[i], d.X, 0.05f, "design X round 0.1 matches " + i);
                Assert.AreEqual(new[] { dFL.Y, dFR.Y, dNR.Y, dNL.Y }[i], d.Y, 0.05f, "design Y round 0.1 matches " + i);
            }
        }

        [Test]
        public void CustomTableEdgesMatchTargetUnityEdgesScaledByOneOverKAndKeepMappingUnchanged()
        {
            GlassBoardMapping map = GlassBoardMapping.CreateDefault();
            float kBefore = map.UnityPerPhysics;
            GlassVec2 offsetBefore = map.Offset;

            GlassVec2 uFL = new GlassVec2(0.8f, 7.4f);
            GlassVec2 uFR = new GlassVec2(4.7f, 7.3f);
            GlassVec2 uNR = new GlassVec2(5.5f, 1.8f);
            GlassVec2 uNL = new GlassVec2(0.1f, 1.85f);

            TableGeometry table = map.BuildTableFromUnityCorners(uFL, uFR, uNR, uNL);
            Assert.IsTrue(GlassBoardMapping.IsTableQuadValid(table));

            GlassVec2[] uCorners = { uFL, uFR, uNR, uNL };
            for (int e = 0; e < 4; e++)
            {
                GlassVec2 targetDir = (uCorners[(e + 1) % 4] - uCorners[e]).Normalize();
                Assert.AreEqual(targetDir.X, table.EdgeDir[e].X, 1e-4f, "edge dir X " + e);
                Assert.AreEqual(targetDir.Y, table.EdgeDir[e].Y, 1e-4f, "edge dir Y " + e);

                float expectedLenPhys = GlassVec2.Distance(uCorners[(e + 1) % 4], uCorners[e]) * map.PhysicsPerUnity;
                Assert.AreEqual(expectedLenPhys, table.EdgeLength[e], 1e-4f, "edge length scaled by 1/k " + e);

                // Round-trip back to Unity corners: mapping scale/offset unchanged.
                GlassVec2 backU = map.ToUnity(table.Corners[e]);
                Assert.AreEqual(uCorners[e].X, backU.X, 1e-4f);
                Assert.AreEqual(uCorners[e].Y, backU.Y, 1e-4f);
            }

            Assert.AreEqual(kBefore, map.UnityPerPhysics, 0f, "k must not change");
            Assert.AreEqual(offsetBefore.X, map.Offset.X, 0f, "offset.X must not change");
            Assert.AreEqual(offsetBefore.Y, map.Offset.Y, 0f, "offset.Y must not change");

            // Baseline corners stay valid; crossed order (swap nearLeft and nearRight) is detected invalid.
            TableGeometry baseline = map.BuildTableFromDesignCorners(new GlassVec2(84.4f, 328.8f), new GlassVec2(455.6f, 331.2f), new GlassVec2(539.9f, 890.7f), new GlassVec2(0.7f, 889.3f), 100f, 1080f);
            Assert.IsTrue(GlassBoardMapping.IsTableQuadValid(baseline));
            TableGeometry crossed = map.BuildTableFromUnityCorners(uFL, uFR, uNL, uNR);
            Assert.IsFalse(GlassBoardMapping.IsTableQuadValid(crossed), "swapped nearLeft/nearRight is caught invalid");
        }

        [Test]
        public void CollisionEllipseCurvePointsHaveZeroKernelClearance()
        {
            int[] tierPairs = { 1, 2, 10, 17, 17, 4 };
            int[] partnerTiers = { 1, 16, 2, 17, 1, 4 };
            float[] growthA = { 1f, 0.5f, 1f, 1f, 0.5f, 0.5f };
            float[] growthB = { 1f, 1f, 0.5f, 1f, 1f, 0.5f };

            for (int caseIdx = 0; caseIdx < tierPairs.Length; caseIdx++)
            {
                GlassBody a = GlassBody.Create(1, tierPairs[caseIdx], new GlassVec2(1.3f, -2.1f), default(GlassVec2), growthA[caseIdx]);
                GlassBody b = GlassBody.Create(2, partnerTiers[caseIdx], new GlassVec2(-0.7f, 0.4f), default(GlassVec2), growthB[caseIdx]);
                PairFootprint fp = PairShape.Compute(in a, in b);

                GlassVec2 fa = a.FootCenter;
                for (int s = 0; s < 32; s++)
                {
                    float theta = (s * (float)System.Math.PI * 2f) / 32f + (s % 2 == 0 ? 0f : 0.13f);
                    GlassVec2 curvePointPhys = JuiceZuneloCash.Runtime.Board.GlassBoardRules.EvaluateCollisionEllipsePoint(fa, in fp, theta);
                    // Curve point is B's FootCenter position; compute dx,dy with the exact kernel formula:
                    // dx = (fcB - fcA) - fp.Shift (GlassSimulation.Contacts.cs:131-132).
                    float dx = (curvePointPhys.X - fa.X) - fp.Shift.X;
                    float dy = (curvePointPhys.Y - fa.Y) - fp.Shift.Y;
                    float clearance = FootprintMath.FootprintClearance(dx, dy, in fp, out _);
                    Assert.Less(System.Math.Abs(clearance), 1e-3f,
                        string.Format("on-ellipse clearance should be 0 for tiers {0}-{1} theta {2}, got {3}", tierPairs[caseIdx], partnerTiers[caseIdx], theta, clearance));
                }
            }

            GlassBody probe = GlassBody.Create(1, 1, new GlassVec2(0f, 0f), default(GlassVec2), 1f);
            Assert.AreEqual(probe.FootCenter.Y - probe.FootDepth, probe.BottomEdgeY, 1e-6f, "BottomEdgeY uses FootDepth (kernel property)");
        }
    }
}
