using JuiceZuneloCash.Core.GlassSim;
using NUnit.Framework;

namespace JuiceZuneloCash.Tests
{
    [TestFixture]
    public class GlassSimGeometryTests
    {
        private const float Tol = 1e-4f;

        [Test]
        public void TableGeometry_DefaultEdgesHaveExpectedOrderAndInwardNormals()
        {
            TableGeometry table = TableGeometry.CreateDefault();
            Assert.AreEqual(0, table.FarEdge);
            Assert.AreEqual(2, table.NearEdge);
            Assert.IsTrue(table.IsDepthEdge(0) && table.IsDepthEdge(2));
            Assert.IsTrue(table.IsSideRail(1) && table.IsSideRail(3));
            Assert.Less(table.InwardNormal[table.FarEdge].Y, 0f, "far edge normal points into the table (downward)");
            Assert.Greater(table.InwardNormal[table.NearEdge].Y, 0f, "near edge normal points into the table (upward)");

            for (int e = 0; e < 4; e++)
            {
                Assert.AreEqual(1f, table.InwardNormal[e].Length, Tol, "unit inward normal edge " + e);
                Assert.Greater(table.DepthBehindEdge(new GlassVec2(0f, 0f), e), 0f, "center depth edge " + e);
            }
        }

        [Test]
        public void TableGeometry_PushInsideAndMinClearance()
        {
            TableGeometry table = TableGeometry.CreateDefault();
            GlassVec2 outside = new GlassVec2(0f, 9.5f);
            Assert.Less(table.MinClearance(outside, 0.1f, 0.1f, 0.1f), 0f);
            Assert.Greater(table.MinClearance(new GlassVec2(0f, 0f), 0.1f, 0.1f, 0.1f), 0f);

            GlassVec2 pushed = table.PushInside(outside, 0.1f, 0.1f, 0.1f);
            for (int e = 0; e < 4; e++)
            {
                Assert.GreaterOrEqual(table.DepthBehindEdge(pushed, e), 0.1f - 1e-4f, "pushed depth edge " + e);
            }
            Assert.GreaterOrEqual(table.MinClearance(pushed, 0.1f, 0.1f, 0.1f), -1e-4f);
        }

        [Test]
        public void TableGeometry_SegmentCornerAndEdgeRimHelpers()
        {
            TableGeometry table = TableGeometry.CreateDefault();
            GlassVec2 midFar = (table.Corners[0] + table.Corners[1]) * 0.5f;
            Assert.AreEqual(table.EdgeLength[0] * 0.5f, table.ProjectOnEdge(midFar, 0), Tol);
            Assert.IsTrue(table.OnEdgeSegment(midFar, 0));
            Assert.IsFalse(table.OnEdgeSegment(new GlassVec2(50f, 8.5f), 0));
            Assert.IsTrue(table.NearAnyCorner(table.Corners[0], 0.1f));
            Assert.IsFalse(table.NearAnyCorner(new GlassVec2(0f, 0f), 0.8f));

            GlassBody b = GlassBody.Create(1, 1, new GlassVec2(0f, 0f), new GlassVec2(0f, 0f), 1f);
            Assert.AreEqual(b.EdgeReach, table.EdgeRim(in b, 1), Tol);
            Assert.AreEqual(b.FarReach, table.EdgeRim(in b, table.FarEdge), Tol);
        }

        [Test]
        public void EllipseClearance_DegeneratesToCircleAndHandlesCenter()
        {
            float r = 0.5f;
            float c = FootprintMath.EllipseClearance(r, 0f, r, r, out GlassVec2 n);
            Assert.AreEqual(0f, c, 1e-5f);
            Assert.AreEqual(1f, n.X, 1e-5f);
            Assert.AreEqual(0f, n.Y, 1e-5f);

            // First-order f/|grad f| approximation: at d=2r it evaluates to (4-1)r/4 = 3r/4 (exact on the surface d=r).
            c = FootprintMath.EllipseClearance(2f * r, 0f, r, r, out n);
            Assert.AreEqual(0.75f * r, c, 1e-5f);
            Assert.AreEqual(1f, n.X, 1e-5f);

            c = FootprintMath.EllipseClearance(0f, 0f, 0.8f, r, out n);
            Assert.AreEqual(-r, c, 1e-5f);
            Assert.AreEqual(0f, n.X, 1e-5f);
            Assert.AreEqual(0f, n.Y, 1e-5f);
        }

        [Test]
        public void CapsuleClearance_AxisAndEndpointCases()
        {
            const float halfLen = 1f;
            const float radius = 0.5f;

            Assert.AreEqual(-radius, FootprintMath.CapsuleClearance(0f, 0f, halfLen, radius, out GlassVec2 n), 1e-5f);
            Assert.AreEqual(0f, n.X, 1e-5f);
            Assert.AreEqual(0f, n.Y, 1e-5f);

            Assert.AreEqual(-0.25f, FootprintMath.CapsuleClearance(0.5f, 0.25f, halfLen, radius, out n), 1e-5f);
            Assert.AreEqual(0f, n.X, 1e-5f);
            Assert.AreEqual(1f, n.Y, 1e-5f);

            Assert.AreEqual(1.5f, FootprintMath.CapsuleClearance(3f, 0f, halfLen, radius, out n), 1e-5f);
            Assert.AreEqual(1f, n.X, 1e-5f);

            Assert.AreEqual(1.5f, FootprintMath.CapsuleClearance(-3f, 0f, halfLen, radius, out n), 1e-5f);
            Assert.AreEqual(-1f, n.X, 1e-5f);

            var fp = new PairFootprint { HalfLength = 0.5f, Radius = 0.5f, PolarAB = -1, PolarBA = -1 };
            Assert.IsFalse(fp.HasPolar);
            Assert.AreEqual(0f, FootprintMath.FootprintClearance(1f, 0f, in fp, out n), 1e-5f);
            fp.PolarAB = 0;
            fp.PolarBA = 0;
            Assert.IsTrue(fp.HasPolar);
        }

        [Test]
        public void GlassBodyCreate_BaseValuesAndGrowthDerivation()
        {
            GlassTierDefinition d1 = GlassTierCatalog.Get(1);
            GlassBody t1 = GlassBody.Create(7, 1, new GlassVec2(1f, 2f), new GlassVec2(0f, -3f), 1f);
            Assert.AreEqual((d1.MeasuredBaked ? d1.MeasuredBodyRadius : d1.BodyRadius) * GlassTuning.Fusion.BodyRadiusBoost, t1.BaseBodyRadius, Tol);
            Assert.AreEqual((d1.MeasuredBaked ? d1.MeasuredRimRadius : d1.RimRadius) * GlassTuning.Fusion.RimRadiusBoost, t1.BaseRimRadius, Tol);
            Assert.AreEqual(ExpectedFootDepth(d1), t1.BaseFootDepth, Tol);
            Assert.AreEqual(t1.BaseFootDepth * GlassTuning.Fusion.FootDepthBoost * d1.PackDepthScale, t1.BasePackDepth, Tol);
            Assert.AreEqual(d1.Heft, t1.Heft, Tol);
            Assert.AreEqual(1f, t1.Size, Tol);
            Assert.AreEqual(4, t1.RicochetsLeft);
            Assert.IsFalse(t1.IsBomb);
            GlassVec2 expectedShift1 = d1.MeasuredBaked ? d1.MeasuredFootShift : d1.FootShift;
            Assert.AreEqual(expectedShift1.X, t1.FootShift.X, Tol);
            Assert.AreEqual(expectedShift1.Y, t1.FootShift.Y, Tol);

            GlassTierDefinition d10 = GlassTierCatalog.Get(10);
            GlassBody t10 = GlassBody.Create(10, 10, new GlassVec2(0f, 0f), new GlassVec2(0f, 0f), 1f);
            Assert.AreEqual(ExpectedFootDepth(d10), t10.BaseFootDepth, Tol, "T10 footDepth follows Measured (when baked) or override fallback rule");

            GlassTierDefinition d9 = GlassTierCatalog.Get(9);
            GlassBody t9 = GlassBody.Create(9, 9, new GlassVec2(0f, 0f), new GlassVec2(0f, 0f), 1f);
            Assert.Greater(d9.PackDepthScale, 0f);
            Assert.AreEqual(t9.BaseFootDepth * GlassTuning.Fusion.FootDepthBoost * d9.PackDepthScale, t9.BasePackDepth, Tol);

            GlassBody bomb = GlassBody.Create(17, 17, new GlassVec2(0f, 0f), new GlassVec2(0f, 0f), 1f);
            Assert.IsTrue(bomb.IsBomb);

            GlassBody half = GlassBody.Create(8, 1, new GlassVec2(1f, 2f), new GlassVec2(0f, 0f), 0.5f);
            Assert.AreEqual(t1.BaseBodyRadius * 0.5f, half.BodyRadius, Tol);
            Assert.AreEqual(t1.BaseRimRadius * 0.5f, half.RimRadius, Tol);
            Assert.AreEqual(t1.BaseFootDepth * 0.5f, half.FootDepth, Tol);
            Assert.AreEqual(t1.BasePackDepth * 0.5f, half.PackDepth, Tol);
            Assert.AreEqual(t1.BaseEdgeReach * 0.5f, half.EdgeReach, Tol);
            Assert.AreEqual(t1.BaseFarReach * 0.5f, half.FarReach, Tol);
            Assert.AreEqual(half.Position.X + half.FootShift.X, half.FootCenter.X, Tol);
            Assert.AreEqual(half.FootCenter.Y - half.FootDepth, half.BottomEdgeY, Tol);
            Assert.AreEqual(half.FootCenter.Y + half.FootDepth, half.TopEdgeY, Tol);
        }

        [Test]
        public void PairShape_SymmetricFullGrowthAndZeroGrowth()
        {
            GlassBody a = GlassBody.Create(1, 1, new GlassVec2(0f, 0f), new GlassVec2(0f, 0f), 1f);
            GlassBody b = GlassBody.Create(2, 1, new GlassVec2(0f, 0f), new GlassVec2(0f, 0f), 1f);
            PairFootprint fp = PairShape.Compute(in a, in b);

            GlassVec2 reach = GlassTierCatalog.ActivePairContact[0];
            float w1 = a.Growth * a.Size * reach.X + b.Growth * b.Size * reach.Y;
            float w2 = b.Growth * b.Size * reach.X + a.Growth * a.Size * reach.Y;
            float mid = (w1 + w2) * 0.5f;
            float expectedRadius = a.PackDepth + b.PackDepth;
            Assert.AreEqual(expectedRadius, fp.Radius, Tol);
            Assert.AreEqual(mid - fp.Radius, fp.HalfLength, Tol);
            Assert.AreEqual(mid, fp.HalfLength + fp.Radius, Tol);
            Assert.AreEqual((w1 - w2) * 0.5f, fp.Shift.X, Tol);
            Assert.AreEqual(0f, fp.Shift.Y, Tol);
            Assert.AreEqual(-1, fp.PolarAB);
            Assert.AreEqual(-1, fp.PolarBA);
            Assert.AreEqual(1f, fp.PolarScale, Tol);
            Assert.IsFalse(fp.HasPolar);

            GlassBody a0 = GlassBody.Create(3, 1, new GlassVec2(0f, 0f), new GlassVec2(0f, 0f), 0f);
            GlassBody b0 = GlassBody.Create(4, 1, new GlassVec2(0f, 0f), new GlassVec2(0f, 0f), 0f);
            PairFootprint fp0 = PairShape.Compute(in a0, in b0);
            Assert.AreEqual(0f, fp0.HalfLength, Tol);
        }

        [Test]
        public void PairShape_AsymmetricWeightsMatchVerifiedFormula()
        {
            GlassBody a = GlassBody.Create(1, 1, new GlassVec2(0f, 0f), new GlassVec2(0f, 0f), 1f);
            GlassBody b = GlassBody.Create(2, 2, new GlassVec2(0f, 0f), new GlassVec2(0f, 0f), 1f);
            PairFootprint fp = PairShape.Compute(in a, in b);

            GlassVec2 reachAB = GlassTierCatalog.ActivePairContact[1];
            GlassVec2 reachBA = GlassTierCatalog.ActivePairContact[17];
            float w1 = a.Growth * a.Size * reachAB.X + b.Growth * b.Size * reachAB.Y;
            float w2 = b.Growth * b.Size * reachBA.X + a.Growth * a.Size * reachBA.Y;
            float mid = (w1 + w2) * 0.5f;
            Assert.AreEqual(a.PackDepth + b.PackDepth, fp.Radius, Tol);
            Assert.AreEqual(mid, fp.HalfLength + fp.Radius, Tol);
            Assert.AreEqual((w1 - w2) * 0.5f, fp.Shift.X, Tol);
        }

        [Test]
        public void GlassTierCatalog_DataIntegrity()
        {
            Assert.AreEqual(17, GlassTierCatalog.Definitions.Length);
            Assert.AreEqual(289, GlassTierCatalog.PairContact.Length);
            Assert.AreEqual(17, GlassTierCatalog.PairContactTiers);
            Assert.IsTrue(GlassTierCatalog.OwnArtFootprints);
            Assert.IsNotNull(GlassTierCatalog.MeasuredPairContact);
            Assert.AreEqual(289, GlassTierCatalog.MeasuredPairContact.Length);
            Assert.AreSame(GlassTierCatalog.MeasuredPairContact, GlassTierCatalog.ActivePairContact);
            Assert.IsTrue(GlassTierCatalog.Get(1).MeasuredBaked);
            Assert.AreEqual(0.53f, GlassTierCatalog.Definitions[0].Heft, Tol);
            Assert.AreEqual(0.7968f, GlassTierCatalog.PairContact[0].X, Tol);
            Assert.AreEqual(1, GlassTierCatalog.Get(1).Tier);
            Assert.AreEqual(17, GlassTierCatalog.Get(17).Tier);
        }

        private static float ExpectedFootDepth(GlassTierDefinition def)
        {
            if (def.MeasuredBaked && def.MeasuredFootDepth > 0f) return def.MeasuredFootDepth;
            return def.FootDepthOverride > 0f ? def.FootDepthOverride : def.FootDepth * GlassTuning.Table.FarEdgeDepthScale;
        }
    }
}
