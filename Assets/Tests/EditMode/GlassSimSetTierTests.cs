using JuiceZuneloCash.Core.GlassSim;
using NUnit.Framework;

namespace JuiceZuneloCash.Tests
{
    [TestFixture]
    public class GlassSimSetTierTests
    {
        [Test]
        public void SetTierUpdatesBaseRadiiHeftFootShiftAndKeepsHandleAndGrowth()
        {
            var sim = new GlassSimulation();
            int h = sim.SpawnGlass(1, new GlassVec2(1f, -2f), new GlassVec2(0.5f, -0.3f), 1f);
            GlassBody before = sim.GetBodyAt(0);
            int versionBefore = sim.StateVersion;

            Assert.IsTrue(sim.SetTier(h, 9));
            GlassBody after = sim.GetBodyAt(0);
            GlassBody expected = GlassBody.Create(h, 9, before.Position, before.Velocity, before.Growth);

            Assert.AreEqual(9, after.Tier);
            Assert.AreEqual(h, after.Handle);
            Assert.AreEqual(before.Position.X, after.Position.X, 1e-5f);
            Assert.AreEqual(before.Growth, after.Growth, 1e-5f);
            Assert.AreEqual(expected.BaseBodyRadius, after.BaseBodyRadius, 1e-5f);
            Assert.AreEqual(expected.BaseRimRadius, after.BaseRimRadius, 1e-5f);
            Assert.AreEqual(expected.BaseFootDepth, after.BaseFootDepth, 1e-5f);
            Assert.AreEqual(expected.BasePackDepth, after.BasePackDepth, 1e-5f);
            Assert.AreEqual(expected.BaseEdgeReach, after.BaseEdgeReach, 1e-5f);
            Assert.AreEqual(expected.Heft, after.Heft, 1e-5f);
            Assert.AreEqual(expected.FootShift.X, after.FootShift.X, 1e-5f);
            Assert.AreEqual(expected.FootShift.Y, after.FootShift.Y, 1e-5f);
            Assert.Greater(sim.StateVersion, versionBefore);

            Assert.IsTrue(sim.SetTier(h, 10));
            GlassBody expected10 = GlassBody.Create(0, 10, default(GlassVec2), default(GlassVec2), 1f);
            Assert.AreEqual(expected10.BaseFootDepth, sim.GetBodyAt(0).BaseFootDepth, 1e-4f);

            Assert.IsTrue(sim.SetTier(h, 17));
            Assert.IsTrue(sim.GetBodyAt(0).IsBomb);

            Assert.IsFalse(sim.SetTier(99999, 3));
            Assert.IsFalse(sim.SetTier(h, 0));
            Assert.IsFalse(sim.SetTier(h, 18));
        }

        [Test]
        public void ClearRemovesAllBodiesAndAllowsFreshSpawns()
        {
            var sim = new GlassSimulation();
            sim.SpawnGlass(1, new GlassVec2(0f, 0f), new GlassVec2(1f, 0f));
            int h2 = sim.SpawnGlass(2, new GlassVec2(2f, 0f), new GlassVec2(0f, 1f));
            sim.Clear();

            Assert.AreEqual(0, sim.BodyCount);
            Assert.IsFalse(sim.TryGetBody(h2, out _));
            int fresh = sim.SpawnGlass(3, new GlassVec2(0f, 0f), new GlassVec2(0f, 0f));
            Assert.AreEqual(1, sim.BodyCount);
            Assert.IsTrue(sim.TryGetBody(fresh, out GlassBody b));
            Assert.AreEqual(3, b.Tier);
        }
    }
}
