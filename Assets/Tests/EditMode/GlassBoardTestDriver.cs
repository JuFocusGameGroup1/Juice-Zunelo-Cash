using System;
using System.Reflection;
using JuiceZuneloCash.Core.GlassSim;
using JuiceZuneloCash.Runtime.Board;
using NUnit.Framework;
using UnityEngine;

namespace JuiceZuneloCash.Tests
{
    /// <summary>
    /// Drives BoardController + GlassSimulation integration deterministically in EditMode without
    /// touching Rigidbody2D positions/velocities or Unity Physics2D.
    /// </summary>
    internal static class GlassBoardTestDriver
    {
        public const float Dt = 1f / 60f;

        private static readonly MethodInfo ProcessMergeQueueMethod = typeof(BoardController)
            .GetMethod("ProcessMergeQueue", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly MethodInfo TickFeedbackMethod = typeof(BoardController)
            .GetMethod("TickCupFeedback", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly MethodInfo SyncViewsMethod = typeof(BoardController)
            .GetMethod("SyncViews", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly MethodInfo UpdateFailDetectionMethod = typeof(BoardController)
            .GetMethod("UpdateFailDetection", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly MethodInfo UpdateAimMethod = typeof(BoardController)
            .GetMethod("UpdateAim", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly MethodInfo FailMethod = typeof(BoardController)
            .GetMethod("Fail", BindingFlags.Instance | BindingFlags.NonPublic);

        public static void Step(BoardController board, int steps = 1, float dt = Dt)
        {
            for (int i = 0; i < steps; i++)
            {
                TickFeedbackMethod.Invoke(board, new object[] { dt });
                board.Simulation.Step(dt);
                Drain(board);
            }
        }

        public static void StepOnce(BoardController board, int steps = 1, float dt = Dt)
        {
            for (int i = 0; i < steps; i++)
            {
                TickFeedbackMethod.Invoke(board, new object[] { dt });
                board.Simulation.StepOnce(dt);
                Drain(board);
            }
        }

        public static void Drain(BoardController board)
        {
            Assert.IsNotNull(ProcessMergeQueueMethod);
            Assert.IsNotNull(SyncViewsMethod);
            ProcessMergeQueueMethod.Invoke(board, null);
            SyncViewsMethod.Invoke(board, null);
        }

        public static void InvokeFailDetection(BoardController board, float deltaTime)
        {
            Assert.IsNotNull(UpdateFailDetectionMethod);
            UpdateFailDetectionMethod.Invoke(board, new object[] { deltaTime });
        }

        public static void InvokeUpdateAim(BoardController board, Vector3 screenPoint)
        {
            Assert.IsNotNull(UpdateAimMethod);
            UpdateAimMethod.Invoke(board, new object[] { screenPoint });
        }

        public static void InvokeBoardFail(BoardController board)
        {
            Assert.IsNotNull(FailMethod);
            FailMethod.Invoke(board, null);
        }

        public static void InvokePrivate(BoardController board, string methodName)
        {
            MethodInfo method = typeof(BoardController).GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(method, methodName);
            method.Invoke(board, null);
        }

        public static MergeElement FindViewByHandle(GameObject boardObject, int handle)
        {
            foreach (MergeElement view in boardObject.GetComponentsInChildren<MergeElement>(false))
            {
                if (view != null && view.PhysicsHandle == handle) return view;
            }
            return null;
        }

        public static MergeElement SpawnAtFootCenter(BoardController board, int tier, GlassVec2 footCenterPhys)
        {
            GlassVec2 viewRootPhys = board.Simulation.CollisionMode == GlassCollisionMode.Capsule
                ? footCenterPhys - GlassBody.Create(0, tier, default(GlassVec2), default(GlassVec2), 1f).FootShift
                : footCenterPhys;
            GlassVec2 unityPos = board.Mapping.ToUnity(viewRootPhys);
            return board.SpawnElement(tier, new Vector2(unityPos.X, unityPos.Y));
        }

        public static void MoveKernelBodyByHandle(BoardController board, int handle, Vector2 unityRootPosition, Vector2 unityVelocity)
        {
            GlassSimulation sim = board.Simulation;
            Assert.IsTrue(sim.TryGetSlot(handle, out int slot), "slot for handle " + handle);
            GlassBody b = sim.GetBodyAt(slot);
            b.Position = board.Mapping.ToPhysics(new GlassVec2(unityRootPosition.x, unityRootPosition.y));
            b.Velocity = board.Mapping.ToPhysicsDirection(new GlassVec2(unityVelocity.x, unityVelocity.y));
            sim.SetBodyAt(slot, b);
            SyncViewsMethod.Invoke(board, null);
        }

        public static void MoveKernelBody(BoardController board, MergeElement cup, Vector2 unityRootPosition, Vector2 unityVelocity)
        {
            MoveKernelBodyByHandle(board, cup.PhysicsHandle, unityRootPosition, unityVelocity);
        }

        public static void SetKernelVelocityPhys(BoardController board, int handle, GlassVec2 velocityPhys)
        {
            GlassSimulation sim = board.Simulation;
            Assert.IsTrue(sim.TryGetSlot(handle, out int slot));
            GlassBody b = sim.GetBodyAt(slot);
            b.Velocity = velocityPhys;
            sim.SetBodyAt(slot, b);
        }

        public static void SetCupMetricY(BoardController board, MergeElement cup, float metricUnityY, Vector2 unityVelocity, bool useTop = false)
        {
            GlassSimulation sim = board.Simulation;
            Assert.IsTrue(sim.TryGetSlot(cup.PhysicsHandle, out int slot));
            GlassBody b = sim.GetBodyAt(slot);
            float metricPhys = (metricUnityY - board.Mapping.Offset.Y) * board.Mapping.PhysicsPerUnity;
            b.Growth = 1f;
            float currentMetricPhys = MetricY(board, in b, useTop);
            b.Position = new GlassVec2(b.Position.X, b.Position.Y + (metricPhys - currentMetricPhys));
            b.Velocity = board.Mapping.ToPhysicsDirection(new GlassVec2(unityVelocity.x, unityVelocity.y));
            sim.SetBodyAt(slot, b);
            SyncViewsMethod.Invoke(board, null);

            Assert.AreEqual(metricUnityY, MappedMetricY(board, cup, useTop), 1e-3f, "kernel metric placement");
        }

        public static float MappedMetricY(BoardController board, MergeElement cup, bool useTop)
        {
            GlassSimulation sim = board.Simulation;
            sim.TryGetBody(cup.PhysicsHandle, out GlassBody b);
            float physY = MetricY(board, in b, useTop);
            return board.Mapping.ToUnity(new GlassVec2(0f, physY)).Y;
        }

        private static float MetricY(BoardController board, in GlassBody body, bool useTop)
        {
            if (board.Simulation.CollisionMode == GlassCollisionMode.Capsule)
                return useTop ? board.Simulation.GetTopEdgeY(in body) : board.Simulation.GetBottomEdgeY(in body);
            float lift = board.Settings.CollisionLiftPixels / BoardSettings.PixelsPerUnit;
            return (useTop ? body.TopEdgeY : body.FootCenter.Y) - lift * board.Mapping.PhysicsPerUnity;
        }

        public static void SpawnPairAtClearance(BoardController board, int tier, float targetClearance, bool alongX, GlassVec2 centerHintPhys, out MergeElement a, out MergeElement b)
        {
            // Spawn two bodies of the same tier near the hint position and bisect exact separation via _sim.MeasurePairClearance.
            Vector2 u1 = ToUnityVec(board, new GlassVec2(centerHintPhys.X - 2f, centerHintPhys.Y));
            Vector2 u2 = ToUnityVec(board, new GlassVec2(centerHintPhys.X + 2f, centerHintPhys.Y));
            a = board.SpawnElement(tier, u1);
            b = board.SpawnElement(tier, u2);
            PlacePairAtClearance(board, a, b, targetClearance, alongX);

            // Re-center the pair's Position midpoint onto centerHintPhys (pure translation, keeps clearance unchanged).
            GlassSimulation sim = board.Simulation;
            sim.TryGetSlot(a.PhysicsHandle, out int sa);
            sim.TryGetSlot(b.PhysicsHandle, out int sb);
            GlassBody ba = sim.GetBodyAt(sa);
            GlassBody bb = sim.GetBodyAt(sb);
            float dx = centerHintPhys.X - (ba.Position.X + bb.Position.X) * 0.5f;
            float dy = centerHintPhys.Y - (ba.Position.Y + bb.Position.Y) * 0.5f;
            ba.Position = new GlassVec2(ba.Position.X + dx, ba.Position.Y + dy);
            bb.Position = new GlassVec2(bb.Position.X + dx, bb.Position.Y + dy);
            sim.SetBodyAt(sa, ba);
            sim.SetBodyAt(sb, bb);
            SyncViewsMethod.Invoke(board, null);
        }

        public static void PlacePairAtClearance(BoardController board, MergeElement a, MergeElement b, float targetClearance, bool alongX)
        {
            GlassSimulation sim = board.Simulation;
            Assert.IsTrue(sim.TryGetSlot(a.PhysicsHandle, out int sa), "slot for pair A");
            Assert.IsTrue(sim.TryGetSlot(b.PhysicsHandle, out int sb), "slot for pair B");

            GlassBody pbBody = sim.GetBodyAt(sb);
            GlassVec2 pb = pbBody.Position;

            float lo = -1f, hi = -1f, prevSep = 0.05f;
            GlassBody ba0 = sim.GetBodyAt(sa);
            ba0.Position = alongX ? new GlassVec2(pb.X - prevSep, pb.Y) : new GlassVec2(pb.X, pb.Y - prevSep);
            sim.SetBodyAt(sa, ba0);
            float prevClr = sim.MeasurePairClearance(sa, sb, out _);
            for (float sep = 0.1f; sep <= 40f; sep += 0.05f)
            {
                GlassBody baScan = sim.GetBodyAt(sa);
                baScan.Position = alongX ? new GlassVec2(pb.X - sep, pb.Y) : new GlassVec2(pb.X, pb.Y - sep);
                sim.SetBodyAt(sa, baScan);
                float clr = sim.MeasurePairClearance(sa, sb, out _);
                if (prevClr < targetClearance && clr >= targetClearance) { lo = prevSep; hi = sep; break; }
                prevSep = sep;
                prevClr = clr;
            }
            Assert.Greater(hi, 0f, "bracket found for target clearance " + targetClearance);

            for (int i = 0; i < 50; i++)
            {
                float sep = (lo + hi) * 0.5f;
                GlassBody ba = sim.GetBodyAt(sa);
                ba.Position = alongX ? new GlassVec2(pb.X - sep, pb.Y) : new GlassVec2(pb.X, pb.Y - sep);
                sim.SetBodyAt(sa, ba);
                float clr = sim.MeasurePairClearance(sa, sb, out _);
                if (clr < targetClearance) lo = sep;
                else hi = sep;
            }

            float finalSep = (lo + hi) * 0.5f;
            GlassBody finalA = sim.GetBodyAt(sa);
            finalA.Position = alongX ? new GlassVec2(pb.X - finalSep, pb.Y) : new GlassVec2(pb.X, pb.Y - finalSep);
            sim.SetBodyAt(sa, finalA);
            SyncViewsMethod.Invoke(board, null);

            float actualClr = sim.MeasurePairClearance(sa, sb, out _);
            Assert.AreEqual(targetClearance, actualClr, 0.003f, "pair placed at target clearance via MeasurePairClearance");
        }

        public static void SetBodyPositionPhys(BoardController board, MergeElement view, GlassVec2 positionPhys)
        {
            GlassSimulation sim = board.Simulation;
            Assert.IsTrue(sim.TryGetSlot(view.PhysicsHandle, out int slot));
            GlassBody b = sim.GetBodyAt(slot);
            b.Position = positionPhys;
            sim.SetBodyAt(slot, b);
            SyncViewsMethod.Invoke(board, null);
        }

        private static Vector2 ToUnityVec(BoardController board, GlassVec2 physPos)
        {
            GlassVec2 u = board.Mapping.ToUnity(physPos);
            return new Vector2(u.X, u.Y);
        }

        public static GlassVec2 FootCenterOf(BoardController board, MergeElement view)
        {
            board.Simulation.TryGetBody(view.PhysicsHandle, out GlassBody b);
            return b.FootCenter;
        }
    }
}
