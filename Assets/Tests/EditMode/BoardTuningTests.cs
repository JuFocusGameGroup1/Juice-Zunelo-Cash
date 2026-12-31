using System.Reflection;
using JuiceZuneloCash.Core.GlassSim;
using JuiceZuneloCash.Core.Items;
using JuiceZuneloCash.Runtime.Art;
using JuiceZuneloCash.Runtime.Board;
using JuiceZuneloCash.Runtime.UI;
using NUnit.Framework;
using UnityEngine;

namespace JuiceZuneloCash.Tests
{
    [TestFixture]
    public class BoardTuningTests
    {
        private GameObject m_BoardObject;
        private BoardController m_Board;
        private GameArt m_Art;
        private Core.Session.GameSession m_Session;

        [SetUp]
        public void SetUp()
        {
            m_Session = TestSessions.Create();
            string[] artGuids = UnityEditor.AssetDatabase.FindAssets("t:GameArt");
            m_Art = UnityEditor.AssetDatabase.LoadAssetAtPath<GameArt>(
                UnityEditor.AssetDatabase.GUIDToAssetPath(artGuids[0]));
            m_BoardObject = new GameObject("BoardTuningTestHost");
            m_Board = m_BoardObject.AddComponent<BoardController>();
            m_Board.CupPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<MergeElement>(
                "Assets/JuiceZuneloCash/ABResources/Board/Cup.prefab");
            var cameraObject = new GameObject("Camera");
            cameraObject.transform.SetParent(m_BoardObject.transform, false);
            Camera camera = cameraObject.AddComponent<Camera>();
            m_Board.Initialize(m_Session, camera, m_Art);
        }

        [TearDown]
        public void TearDown()
        {
            if (m_BoardObject != null)
            {
                Object.DestroyImmediate(m_BoardObject);
            }
        }

        [Test]
        public void GlassSimRunsSinglePathAndLegacyCollidersAreDisabled()
        {
            Assert.IsNotNull(m_Board.Simulation, "BoardController owns a GlassSimulation instance");
            Assert.AreEqual(0.25f, m_Board.Settings.LaunchCooldown, 0.0001f);
            Assert.AreEqual(1.0f, m_Board.Settings.MaxPushTravelTime, 0.0001f);
            Assert.AreEqual(0.1398f, GlassTuning.Slide.DecayBase, 1e-6f);
            Assert.AreEqual(0.15f, GlassTuning.Contact.Grip, 1e-6f);
            Assert.AreEqual(0.17f, GlassTuning.Table.WallGrip, 1e-6f);

            foreach (string wall in new[] { "WallLeft", "WallRight", "Ceiling", "BottomWall" })
            {
                Transform node = m_Board.transform.Find("Table/" + wall);
                Assert.IsNotNull(node, wall + " node kept for hierarchy");
                BoxCollider2D box = node.GetComponent<BoxCollider2D>();
                Assert.IsNotNull(box);
                Assert.IsFalse(box.enabled, wall + " legacy rectangle collider disabled");
            }

            MergeElement cup = m_Board.SpawnElement(1, new Vector2(2.7f, 4f));
            Assert.IsNotNull(cup.Body);
            Assert.IsFalse(cup.Body.simulated, "cup rigidbody not simulated");
            Assert.IsFalse(cup.Body.useAutoMass);
            foreach (Collider2D col in cup.GetComponentsInChildren<Collider2D>(true))
            {
                Assert.IsFalse(col.enabled, "all cup colliders disabled");
            }
        }

        [Test]
        public void TierHeftMatchesCatalogAndSetTierUpdatesKernel()
        {
            float[] expected =
            {
                0.53f, 0.73f, 0.78f, 1.00f, 1.08f, 1.30f, 1.68f, 2.29f,
                3.38f, 6.64f, 7.20f, 7.20f, 7.20f, 7.20f, 7.20f, 7.20f,
            };
            Assert.AreEqual(16, BoardSettings.TierMasses.Length);
            for (int i = 0; i < expected.Length; i++)
            {
                Assert.AreEqual(expected[i], BoardSettings.TierMasses[i], 0.0001f, "legacy mass table matches heft " + i);
                Assert.AreEqual(expected[i], GlassTierCatalog.Get(i + 1).Heft, 0.0001f, "catalog heft tier " + (i + 1));
                MergeElement cup = m_Board.SpawnElement(i + 1, new Vector2(1f + i * 0.01f, 4f));
                Assert.IsTrue(m_Board.Simulation.TryGetBody(cup.PhysicsHandle, out GlassBody b));
                Assert.AreEqual(expected[i], b.Heft, 0.0001f, "kernel body heft tier " + (i + 1));
            }

            m_Board.ClearBoard();
            MergeElement element = m_Board.SpawnElement(5, new Vector2(2f, 4f));
            Assert.IsTrue(m_Board.Simulation.SetTier(element.PhysicsHandle, 12));
            Assert.IsTrue(m_Board.Simulation.TryGetBody(element.PhysicsHandle, out GlassBody up));
            Assert.AreEqual(12, up.Tier);
            Assert.AreEqual(7.2f, up.Heft, 0.0001f);
            Assert.IsFalse(m_Board.Simulation.SetTier(element.PhysicsHandle, 0));
            Assert.IsFalse(m_Board.Simulation.SetTier(element.PhysicsHandle, 18));
        }

        [Test]
        public void KernelSlideDecayAndPauseThroughBoardController()
        {
            MergeElement cup = GlassBoardTestDriver.SpawnAtFootCenter(m_Board, 1, new GlassVec2(0f, 0f));
            const float dt = 1f / 60f;
            GlassBoardTestDriver.SetKernelVelocityPhys(m_Board, cup.PhysicsHandle, new GlassVec2(10f, 0f));

            m_Board.Simulation.StepOnce(dt);
            GlassBoardTestDriver.Drain(m_Board);
            m_Board.Simulation.TryGetBody(cup.PhysicsHandle, out GlassBody b);
            Assert.AreEqual(10f * Mathf.Pow(m_Board.Settings.SlideDecayBase, dt), b.Velocity.X, 1e-3f,
                "kernel applies BoardSettings.SlideDecayBase");
            Assert.AreEqual(0f, b.Velocity.Y, 1e-4f);

            GlassBoardTestDriver.SetKernelVelocityPhys(m_Board, cup.PhysicsHandle, new GlassVec2(m_Board.Settings.RestSpeed * 0.5f, 0f));
            m_Board.Simulation.StepOnce(dt);
            m_Board.Simulation.TryGetBody(cup.PhysicsHandle, out b);
            Assert.AreEqual(0f, b.Velocity.X, 1e-5f, "below kernel restSpeed snaps velocity to zero");

            GlassBoardTestDriver.SetKernelVelocityPhys(m_Board, cup.PhysicsHandle, new GlassVec2(8f, 0f));
            m_Board.SetPaused(true);
            Assert.IsTrue(m_Board.Simulation.Frozen, "SetPaused freezes GlassSimulation");
            m_Board.Simulation.AdvanceFrame(0.5f);
            m_Board.Simulation.TryGetBody(cup.PhysicsHandle, out b);
            Assert.AreEqual(8f, b.Velocity.X, 1e-4f, "frozen simulation does not advance or decay");
            m_Board.SetPaused(false);
            Assert.IsFalse(m_Board.Simulation.Frozen);
        }

        [Test]
        public void FuseGapBandControlsFusionThreshold()
        {
            float effFuse = m_Board.Simulation.EffectiveFuseGap;

            // Outside-fuseGap pair on the left, inside-fuseGap pair on the right, well separated from each other.
            GlassBoardTestDriver.SpawnPairAtClearance(m_Board, 4, effFuse + 0.12f, true, new GlassVec2(-3.5f, 0f), out _, out _);
            GlassBoardTestDriver.SpawnPairAtClearance(m_Board, 4, 0.04f, true, new GlassVec2(3.5f, 0f), out _, out _);

            GlassBoardTestDriver.Step(m_Board, 20);

            Assert.AreEqual(1, m_Session.Levels.MergeCount, "only the pair inside fuseGap merges");
            Assert.AreEqual(3, m_Board.Simulation.BodyCount);
            Assert.AreEqual(2, CountAliveOfTier(4), "outside-fuseGap T4 pair stays two unmerged cups");
            Assert.AreEqual(1, CountAliveOfTier(5), "inside-fuseGap T4 pair becomes one T5");
        }

        [Test]
        public void PairFusesOnlyOnceAcrossMultipleSteps()
        {
            GlassBoardTestDriver.SpawnPairAtClearance(m_Board, 2, 0.03f, true, new GlassVec2(0f, 1f), out _, out _);

            GlassBoardTestDriver.Step(m_Board, 25);

            Assert.AreEqual(1, m_Session.Levels.MergeCount, "pair consumed once without repeat merge events");
            Assert.AreEqual(0, CountAliveOfTier(2));
            Assert.AreEqual(1, CountAliveOfTier(3));
        }

        [Test]
        public void ThreeSameTierCupsFuseAsSinglePairNotAllAtOnce()
        {
            // Three T6 bodies where C sits below the midpoint of A and B with C-A and C-B clearance both 0.04 (inside fuse band).
            GlassBoardTestDriver.SpawnPairAtClearance(m_Board, 6, 0.04f, true, new GlassVec2(0f, 1f), out MergeElement va, out MergeElement vb);
            MergeElement vc = m_Board.SpawnElement(6, new Vector2(0f, 6f));
            GlassSimulation sim = m_Board.Simulation;
            sim.TryGetSlot(va.PhysicsHandle, out int sa);
            sim.TryGetSlot(vb.PhysicsHandle, out int sb);
            sim.TryGetSlot(vc.PhysicsHandle, out int sc);
            GlassVec2 pa = sim.GetBodyAt(sa).Position;
            GlassVec2 pb = sim.GetBodyAt(sb).Position;
            float midX = (pa.X + pb.X) * 0.5f;
            float midY = (pa.Y + pb.Y) * 0.5f;

            float lo = 0.05f, hi = 15f;
            for (int i = 0; i < 50; i++)
            {
                float dy = (lo + hi) * 0.5f;
                GlassBoardTestDriver.SetBodyPositionPhys(m_Board, vc, new GlassVec2(midX, midY - dy));
                float clr = sim.MeasurePairClearance(sc, sa, out _);
                if (clr > 0.04f) hi = dy;
                else lo = dy;
            }
            float finalDy = (lo + hi) * 0.5f;
            GlassBoardTestDriver.SetBodyPositionPhys(m_Board, vc, new GlassVec2(midX, midY - finalDy));
            float clrCA = sim.MeasurePairClearance(sc, sa, out _);
            float clrCB = sim.MeasurePairClearance(sc, sb, out _);
            Assert.AreEqual(0.04f, clrCA, 2e-3f, "C to A in band");
            Assert.AreEqual(0.04f, clrCB, 2e-3f, "C to B in band");
            Assert.Less(clrCA, sim.EffectiveFuseGap);
            Assert.Less(clrCB, sim.EffectiveFuseGap);

            GlassBoardTestDriver.Step(m_Board, 30);

            Assert.AreEqual(1, m_Session.Levels.MergeCount, "three pairwise-fusable cups produce one pair fusion, not three");
            Assert.AreEqual(1, CountAliveOfTier(6), "one T6 remains unmerged");
            Assert.AreEqual(1, CountAliveOfTier(7), "one T7 created (T7 cannot fuse with T6)");
            Assert.AreEqual(2, m_Board.Simulation.BodyCount);
        }

        [Test]
        public void WarningStateMachineNormalApproachCrossingAndRecovery()
        {
            float lineY = m_Board.FloorWorldY;
            m_Board.Settings.WholeItemPastLine = false;
            m_Board.Settings.AlertOnDelay = 0.25f;
            m_Board.Settings.LaunchGraceSeconds = 0.7f;

            MergeElement cup = m_Board.SpawnElement(1, new Vector2(2.7f, 5f));
            GlassBoardTestDriver.SetCupMetricY(m_Board, cup, lineY + m_Board.Settings.WarningDistance + 0.5f, Vector2.zero);
            GlassBoardTestDriver.InvokeFailDetection(m_Board, 1f);
            Assert.AreEqual(FailWarningState.Normal, m_Board.WarningState);
            Assert.IsFalse(m_Board.IsWarning);

            GlassBoardTestDriver.SetCupMetricY(m_Board, cup, lineY + 0.3f, Vector2.zero);
            GlassBoardTestDriver.InvokeFailDetection(m_Board, 0.1f);
            Assert.AreEqual(FailWarningState.Normal, m_Board.WarningState, "near line before AlertOnDelay stays normal");
            Assert.IsFalse(m_Board.IsWarning);

            GlassBoardTestDriver.InvokeFailDetection(m_Board, 0.16f);
            Assert.AreEqual(FailWarningState.Approaching, m_Board.WarningState);
            Assert.IsTrue(m_Board.IsWarning);
            Assert.AreEqual(BoardState.Playing, m_Board.State);

            GlassBoardTestDriver.SetCupMetricY(m_Board, cup, lineY - 0.05f, Vector2.zero);
            GlassBoardTestDriver.InvokeFailDetection(m_Board, 0.2f);
            Assert.AreEqual(FailWarningState.Crossing, m_Board.WarningState, "crossing continues flashing before fail");
            Assert.IsTrue(m_Board.IsWarning);
            Assert.AreEqual(BoardState.Playing, m_Board.State);

            float approachGreen = AverageGreenBlue(FailWarningState.Approaching, true);
            float crossingGreen = AverageGreenBlue(FailWarningState.Crossing, true);
            Assert.Less(crossingGreen, approachGreen, "crossing palette is redder than approaching palette");
            Assert.Greater(ColorDeltaRate(FailWarningState.Crossing), ColorDeltaRate(FailWarningState.Approaching),
                "crossing pulses faster than approaching");
            Color normalColor = BoardController.EvaluateFloorLineColor(FailWarningState.Normal, 1.3f);
            Assert.AreEqual(new Color(1f, 1f, 1f, 0.9f), normalColor);

            GlassBoardTestDriver.SetCupMetricY(m_Board, cup, lineY + 2.5f, Vector2.zero);
            GlassBoardTestDriver.InvokeFailDetection(m_Board, 0.016f);
            Assert.AreEqual(FailWarningState.Normal, m_Board.WarningState, "returning to safe zone recovers to normal");
            Assert.IsFalse(m_Board.IsWarning);
            Assert.AreEqual(BoardState.Playing, m_Board.State);

            GlassBoardTestDriver.SetCupMetricY(m_Board, cup, lineY - 0.05f, Vector2.zero);
            m_Board.Settings.FailStableSeconds = 0.5f;
            GlassBoardTestDriver.InvokeFailDetection(m_Board, 0.3f);
            Assert.AreEqual(BoardState.Playing, m_Board.State);
            GlassBoardTestDriver.InvokeFailDetection(m_Board, 0.25f);
            Assert.AreEqual(BoardState.Failed, m_Board.State, "crossing countdown still fails after FailStableSeconds");
            Assert.IsFalse(m_Board.IsWarning);
        }

        [Test]
        public void WarningLineLaunchGraceProtectsAndWholeItemPastLineUsesTop()
        {
            float lineY = m_Board.FloorWorldY;
            m_Board.Settings.AlertOnDelay = 0.25f;
            m_Board.Settings.LaunchGraceSeconds = 0.7f;
            m_Board.Settings.FailStableSeconds = 0.8f;
            m_Board.Settings.MaxSecondsAboveLine = 6f;

            MergeElement launched = m_Board.SpawnElement(1, new Vector2(2.7f, 5f));
            GlassBoardTestDriver.SetCupMetricY(m_Board, launched, lineY - 0.2f, Vector2.zero);
            launched.MarkLaunched();
            GlassBoardTestDriver.InvokeFailDetection(m_Board, 1f);
            Assert.AreEqual(BoardState.Playing, m_Board.State, "launch grace never fails");
            Assert.AreEqual(FailWarningState.Normal, m_Board.WarningState, "launch grace never warns");

            MergeElement nearLaunched = m_Board.SpawnElement(1, new Vector2(2.4f, 5f));
            GlassBoardTestDriver.SetCupMetricY(m_Board, nearLaunched, lineY + 0.2f, Vector2.zero);
            nearLaunched.MarkLaunched();
            GlassBoardTestDriver.InvokeFailDetection(m_Board, 1f);
            Assert.AreEqual(FailWarningState.Normal, m_Board.WarningState, "freshly launched cup in warning band not warned");

            typeof(MergeElement).GetField("_launchedAt", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(launched, Time.time - m_Board.Settings.LaunchGraceSeconds - 0.05f);
            m_Board.RemoveElement(nearLaunched);
            GlassBoardTestDriver.InvokeFailDetection(m_Board, 0.2f);
            Assert.AreEqual(FailWarningState.Crossing, m_Board.WarningState, "after launch grace crossing state resumes");
            Assert.AreEqual(BoardState.Playing, m_Board.State);

            m_Board.ClearBoard();
            m_Board.Settings.WholeItemPastLine = true;
            MergeElement whole = m_Board.SpawnElement(1, new Vector2(2.7f, 5f));
            GlassBoardTestDriver.SetCupMetricY(m_Board, whole, lineY + 0.02f, Vector2.zero, true);

            float bottomMappedY = GlassBoardTestDriver.MappedMetricY(m_Board, whole, false);
            float topMappedY = GlassBoardTestDriver.MappedMetricY(m_Board, whole, true);
            Assert.Less(bottomMappedY, lineY, "bottom edge metric already below line");
            Assert.Greater(topMappedY, lineY, "top edge metric still above line");

            GlassBoardTestDriver.InvokeFailDetection(m_Board, 0.3f);
            Assert.AreEqual(FailWarningState.Approaching, m_Board.WarningState, "WholeItemPastLine=true warns on top proximity, not bottom crossing");
            Assert.AreEqual(BoardState.Playing, m_Board.State);

            GlassBoardTestDriver.SetCupMetricY(m_Board, whole, lineY - 0.05f, Vector2.zero, true);
            Assert.Less(GlassBoardTestDriver.MappedMetricY(m_Board, whole, true), lineY, "top edge now past line");
            GlassBoardTestDriver.InvokeFailDetection(m_Board, 0.1f);
            Assert.AreEqual(FailWarningState.Crossing, m_Board.WarningState, "WholeItemPastLine=true crossing once whole item passes");
        }

        [Test]
        public void BombClickArmAndCancelDoNotDeductOrRefund()
        {
            GameObject uiObject = new GameObject("TestGameUI");
            try
            {
                GameUI ui = uiObject.AddComponent<GameUI>();
                typeof(GameUI).GetField("_session", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(ui, m_Session);
                typeof(GameUI).GetField("_board", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(ui, m_Board);

                int initial = m_Session.Inventory.GetCount(ItemType.Bomb);
                Assert.Greater(initial, 0);

                ui.OnItemClicked(ItemType.Bomb);
                Assert.IsTrue(m_Board.IsBombArmed, "first click arms bomb");
                Assert.AreEqual(initial, m_Session.Inventory.GetCount(ItemType.Bomb), "arming does not deduct");

                ui.OnItemClicked(ItemType.Bomb);
                Assert.IsFalse(m_Board.IsBombArmed, "second click cancels arming");
                Assert.AreEqual(initial, m_Session.Inventory.GetCount(ItemType.Bomb), "cancelling does not refund or deduct");

                ui.OnItemClicked(ItemType.Bomb);
                Assert.IsTrue(m_Board.IsBombArmed);
                m_Board.ClearBoard();
                Assert.IsFalse(m_Board.IsBombArmed, "ClearBoard disarms bomb");
                Assert.AreEqual(initial, m_Session.Inventory.GetCount(ItemType.Bomb), "ClearBoard does not change bomb inventory");

                ui.OnItemClicked(ItemType.Bomb);
                Assert.IsTrue(m_Board.IsBombArmed);
                GlassBoardTestDriver.InvokeBoardFail(m_Board);
                Assert.AreEqual(BoardState.Failed, m_Board.State);
                Assert.IsFalse(m_Board.IsBombArmed, "Fail disarms bomb");
                Assert.AreEqual(initial, m_Session.Inventory.GetCount(ItemType.Bomb), "Fail does not change bomb inventory");
            }
            finally
            {
                Object.DestroyImmediate(uiObject);
            }
        }

        [Test]
        public void BombLaunchDeductsExactlyOnceAndInsufficientStockSpawnsNothing()
        {
            int initial = m_Session.Inventory.GetCount(ItemType.Bomb);
            Assert.IsTrue(m_Board.ArmBomb());
            m_Board.Launch();

            Assert.AreEqual(initial - 1, m_Session.Inventory.GetCount(ItemType.Bomb), "launch deducts one bomb via session");
            Assert.AreEqual(1, m_Board.AliveBombCount, "one bomb spawned");
            Assert.IsFalse(m_Board.IsBombArmed, "bomb no longer armed after launch");

            BombBehaviour liveBomb = FindActiveBomb();
            Assert.IsNotNull(liveBomb);
            Assert.IsTrue(m_Board.Simulation.TryGetBody(liveBomb.PhysicsHandle, out GlassBody bb));
            Assert.IsTrue(bb.IsBomb && bb.Tier == 17 && bb.InFlight, "bomb is a kernel tier-17 launched body");

            m_Board.ClearBoard();
            Assert.AreEqual(initial - 1, m_Session.Inventory.GetCount(ItemType.Bomb), "clearing launched bomb never refunds");

            while (m_Session.Inventory.TryUse(ItemType.Bomb))
            {
            }

            Assert.IsTrue(m_Board.ArmBomb());
            m_Board.Launch();
            Assert.AreEqual(0, m_Session.Inventory.GetCount(ItemType.Bomb), "inventory never goes negative");
            Assert.AreEqual(0, m_Board.AliveBombCount, "insufficient stock spawns no bomb");
            Assert.IsFalse(m_Board.IsBombArmed);
        }

        [Test]
        public void BombFuseTimerIsFixedDurationWithLeadWindow()
        {
            var fuse = new BombFuseTimer(1.5f, 0.5f);
            Assert.IsFalse(fuse.Tick(0.99f));
            Assert.IsFalse(fuse.InLeadWindow);
            Assert.IsFalse(fuse.Tick(0.02f));
            Assert.IsTrue(fuse.InLeadWindow, "lead window starts at fuse - lead = 1.0s");
            Assert.IsFalse(fuse.Tick(0.48f));
            Assert.IsTrue(fuse.Tick(0.02f), "fuse finishes at 1.5s regardless of collisions");
            Assert.IsTrue(fuse.Finished);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void BombKeepsShooterPoseAndRangeTracksPhysics(bool capsule)
        {
            m_Board.Settings.UseCapsuleCollision = capsule;
            m_Board.Settings.CollisionLiftPixels = 18f;
            m_Board.Settings.CollisionOffsetXPixels = 5f;
            m_Board.ArmBomb();
            Vector3 armed = m_Board.transform.Find("Table/ShooterCup").position;
            m_Board.Launch();
            var bomb = FindActiveBomb();
            Assert.Less(Vector3.Distance(armed, bomb.transform.Find("Visual").position), 0.001f);
            GlassBoardTestDriver.Step(m_Board, 8);
            bomb.TickFuse(1.2f);
            Assert.IsTrue(m_Board.Simulation.TryGetBody(bomb.PhysicsHandle, out GlassBody body));
            GlassVec2 p = m_Board.Mapping.ToUnity(capsule ? body.Position : body.FootCenter);
            Vector2 ground = new Vector2(p.X, p.Y) - (capsule ? Vector2.zero : new Vector2(0.05f, 0.18f));
            Assert.Less(Vector2.Distance(ground, bomb.RangeRenderer.transform.position), 0.001f);
            Assert.Less(Vector2.Distance(ground, m_Board.GetSimUnityPosition(body.Handle, Vector2.zero)), 0.001f);
            Assert.AreEqual(CupLayerManager.ComputeSortingOrder(ground.y),
                bomb.transform.Find("Visual").GetComponent<SpriteRenderer>().sortingOrder);
        }

        [Test]
        public void BombWarningUsesPlayTimeAndStopsWhenBoardIsPaused()
        {
            m_Board.ArmBomb();
            m_Board.Launch();
            BombBehaviour bomb = FindActiveBomb();
            Assert.AreEqual(1.5f, bomb.Fuse.FuseSeconds);
            Assert.IsNotNull(bomb.transform.Find("Shadow").GetComponent<SpriteRenderer>().sprite);
            Assert.Greater(bomb.transform.Find("Visual").GetComponent<SpriteRenderer>().sortingOrder,
                CupLayerManager.MinShadowSortingOrder);
            bomb.TickFuse(0.6f);
            Assert.IsFalse(bomb.RangeRenderer.enabled);
            m_Board.SetPaused(true);
            bomb.TickFuse(3f);
            Assert.AreEqual(0.6f, bomb.Fuse.Elapsed);
            m_Board.SetPaused(false);
            bomb.TickFuse(0.15f);
            Assert.IsTrue(bomb.RangeRenderer.enabled);
            Assert.That(bomb.RangeRenderer.color.a, Is.InRange(0.01f, 0.99f));
            bomb.TickFuse(0.6f);
            Assert.AreEqual(Color.white, bomb.RangeRenderer.color);
            Assert.AreEqual(1, m_Board.AliveBombCount);
            bomb.TickFuse(0.2f);
            Assert.AreEqual(0, m_Board.AliveBombCount);
            Assert.IsFalse(m_Board.transform.Find("Table/Explosion").GetComponent<SpriteRenderer>().enabled,
                "the warning ring must not replay after detonation");
        }

        [Test]
        public void BombAirLaunchExplodesOnFixedFuseAndShowsMatchingRangeRing()
        {
            m_Board.Settings.BombExplosionRadius = 0.85f;
            m_Board.Settings.BombFuseSeconds = 1.5f;
            m_Board.Settings.BombBoomLeadSeconds = 0.5f;
            int bombsBefore = m_Session.Inventory.GetCount(ItemType.Bomb);

            Vector2 blastPosUnity = m_Board.ShooterPosition + Vector2.up * 1.5f;
            MergeElement nearCup = m_Board.SpawnElement(3, blastPosUnity);
            Vector2 nearCupViewPos = nearCup.transform.position;

            m_Board.ArmBomb();
            m_Board.Launch();
            BombBehaviour bomb = FindActiveBomb();
            Assert.IsNotNull(bomb, "launched bomb exists");
            Assert.AreEqual(bombsBefore - 1, m_Session.Inventory.GetCount(ItemType.Bomb));

            // Position the kernel bomb body at the cup so blast center maps onto nearCupViewPos.
            Assert.IsTrue(m_Board.Simulation.TryGetBody(bomb.PhysicsHandle, out GlassBody bombBody));
            m_Board.Simulation.TryGetBody(nearCup.PhysicsHandle, out GlassBody cupBody);
            GlassVec2 bombPosPhys = cupBody.FootCenter - bombBody.FootShift;
            bombBody.Position = bombPosPhys;
            bombBody.Velocity = default(GlassVec2);
            Assert.IsTrue(m_Board.Simulation.TryGetSlot(bomb.PhysicsHandle, out int bSlot));
            m_Board.Simulation.SetBodyAt(bSlot, bombBody);
            GlassBoardTestDriver.Drain(m_Board);
            Assert.Less(Vector2.Distance(nearCupViewPos, bomb.Position), 0.001f, "same footprint, same blast center");

            Assert.IsFalse(bomb.Body.simulated, "bomb Rigidbody2D disabled");
            Assert.IsFalse(bomb.GetComponent<CircleCollider2D>().enabled, "bomb collider disabled");
            Assert.IsNotNull(bomb.RangeRenderer);
            Assert.IsFalse(bomb.RangeRenderer.enabled, "no range ring in flight");
            Assert.AreEqual(Color.white, bomb.RangeRenderer.color, "range ring solid opaque white with original art color, no red flash or alpha fade");

            bomb.TickFuse(0.3f);
            Assert.IsFalse(bomb.RangeRenderer.enabled, "flight remains unobstructed");
            bomb.TickFuse(0.8f);
            Assert.IsTrue(bomb.RangeRenderer.enabled, "range ring visible in lead window as well");
            Assert.AreEqual(GameArt.Explosion, bomb.RangeRenderer.sprite.name, "range ring reuses explosion_range art");
            Vector2 expectedRadii = m_Board.GetExplosionRadii(m_Board.Settings.BombExplosionRadius);
            float ringDiameter = bomb.RangeRenderer.sprite.bounds.size.x * bomb.RangeRenderer.transform.lossyScale.x;
            float ringHeight = bomb.RangeRenderer.sprite.bounds.size.y * bomb.RangeRenderer.transform.lossyScale.y;
            Assert.AreEqual(2f * expectedRadii.x, ringDiameter, 0.001f, "ring horizontal diameter matches 2*rx");
            Assert.AreEqual(2f * expectedRadii.y, ringHeight, 0.001f, "ring vertical diameter matches 2*ry");
            Assert.AreEqual(0.60f, ringHeight / ringDiameter, 0.001f, "ring matches table perspective");
            Assert.AreEqual(Color.white, bomb.RangeRenderer.color, "range ring stays solid opaque white without pulsing");

            int explodedEvents = 0;
            int reportedDestroyed = -1;
            m_Board.BombExploded += count =>
            {
                explodedEvents++;
                reportedDestroyed = count;
            };

            bomb.TickFuse(0.3f);
            Assert.IsFalse(bomb == null, "bomb must not explode before 1.5s");
            bomb.TickFuse(0.11f);
            Assert.AreEqual(1, explodedEvents, "air burst explodes once with no collisions");
            Assert.IsTrue(reportedDestroyed >= 1, "near cup counted in explosion");
            Assert.IsTrue(nearCup == null, "cup inside blast radius was removed");
            m_Board.Simulation.FlushRetired();
            Assert.IsFalse(m_Board.Simulation.TryGetBody(cupBody.Handle, out _), "cup removed from kernel bodies map");
            Assert.IsTrue(bomb == null, "bomb object destroyed after explosion");
            Assert.AreEqual(0, m_Board.AliveBombCount);
        }

        [Test]
        public void BombStrikeClearOnTouchDefaultsOffAndCanBeEnabled()
        {
            m_Board.Settings.BombStrikeClearOnTouch = false;
            MergeElement cup = GlassBoardTestDriver.SpawnAtFootCenter(m_Board, 2, new GlassVec2(1f, 0f));

            m_Board.ArmBomb();
            m_Board.Launch();
            BombBehaviour bomb = FindActiveBomb();
            Assert.IsNotNull(bomb);

            // Move kernel bomb body onto the cup FootCenter, then run the real BoardController touch-clear step.
            GlassVec2 cupFc = GlassBoardTestDriver.FootCenterOf(m_Board, cup);
            Assert.IsTrue(m_Board.Simulation.TryGetBody(bomb.PhysicsHandle, out GlassBody bombBody));
            Assert.IsTrue(m_Board.Simulation.TryGetSlot(bomb.PhysicsHandle, out int slot));
            bombBody.Position = new GlassVec2(cupFc.X - bombBody.FootShift.X, cupFc.Y - bombBody.FootShift.Y);
            bombBody.Velocity = default(GlassVec2);
            m_Board.Simulation.SetBodyAt(slot, bombBody);

            GlassBoardTestDriver.InvokePrivate(m_Board, "UpdateBombTouchClear");
            Assert.IsTrue(cup != null && cup.IsAlive, "with BombStrikeClearOnTouch=false touch does not clear cup");
            Assert.AreEqual(0, m_Session.Levels.MergeCount);

            m_Board.Settings.BombStrikeClearOnTouch = true;
            GlassBoardTestDriver.InvokePrivate(m_Board, "UpdateBombTouchClear");
            Assert.IsTrue(cup == null, "with BombStrikeClearOnTouch=true touch clears cup via kernel RemoveGlass");
            m_Board.Simulation.TryGetBody(bomb.PhysicsHandle, out GlassBody bombAfter);
            Assert.IsFalse(bombAfter.Retired, "touch-clear removes struck cup, bomb stays until fuse explodes");
        }

        [Test]
        public void BombClearsGlassOverlappingTheShortAxisButSparesGlassBeyondIt()
        {
            Vector2 center = new Vector2(2.7f, 5f);
            float radius = m_Board.Settings.BombExplosionRadius;
            float cupRadius = GlassTierCatalog.Get(2).RimRadius * m_Board.Mapping.UnityPerPhysics;
            float edge = radius * m_Board.Settings.BombRangeAspect + cupRadius;
            var overlap = m_Board.SpawnElement(2, center + Vector2.up * (edge - 0.02f));
            var outside = m_Board.SpawnElement(2, center + Vector2.down * (edge + 0.02f));

            m_Board.Explode(center, radius);

            Assert.IsTrue(overlap == null);
            Assert.IsTrue(outside != null && outside.IsAlive);
        }

        [Test]
        public void ExplosionClearsInnerEllipseAndAppliesRadialKernelImpulse()
        {
            float radius = m_Board.Settings.BombExplosionRadius;
            Vector2 radii = m_Board.GetExplosionRadii(radius);
            Assert.Less(radii.y, radii.x, "explosion_range ellipse is wider than tall");

            GlassVec2 cuv = m_Board.Mapping.ToUnity(new GlassVec2(0f, 0f));
            Vector2 center = new Vector2(cuv.X, cuv.Y);
            GlassVec2 centerPhys = m_Board.Mapping.ToPhysics(new GlassVec2(
                center.x + m_Board.Settings.CollisionOffsetXPixels / BoardSettings.PixelsPerUnit,
                center.y + m_Board.Settings.CollisionLiftPixels / BoardSettings.PixelsPerUnit));
            m_Board.Settings.BombBlastForce = 4.5f;

            GlassBody t2t = GlassBody.Create(0, 2, default(GlassVec2), default(GlassVec2), 1f);
            float cupR2U = t2t.RimRadius * m_Board.Mapping.UnityPerPhysics;

            MergeElement innerA = m_Board.SpawnElement(2, center + new Vector2(0.1f, 0f));
            MergeElement innerB = m_Board.SpawnElement(2, center + new Vector2(0f, radii.y + cupR2U - 0.03f));

            // Outer circle used by _sim.ApplyRadialImpulse: radius = max(rx, ry)*2 in Unity mapped to physics.
            float outerRadiusPhys = Mathf.Max(radii.x, radii.y) * 2f * m_Board.Mapping.PhysicsPerUnity;
            GlassBoardMapping map = m_Board.Mapping;
            float heavyRim = GlassTierCatalog.Get(10).RimRadius;
            float heavyShiftX = Mathf.Abs(GlassBody.Create(0, 10, default(GlassVec2), default(GlassVec2), 1f).FootShift.X);
            float innerClearBoundPhys = (radii.x + heavyRim * map.UnityPerPhysics) * map.PhysicsPerUnity + heavyShiftX;
            float dOutPhys = (innerClearBoundPhys + outerRadiusPhys) * 0.5f;

            MergeElement lightOuter = GlassBoardTestDriver.SpawnAtFootCenter(m_Board, 1, centerPhys + new GlassVec2(dOutPhys, 0f));
            MergeElement heavyOuter = GlassBoardTestDriver.SpawnAtFootCenter(m_Board, 10, centerPhys + new GlassVec2(-dOutPhys, 0f));
            MergeElement outsideOuter = GlassBoardTestDriver.SpawnAtFootCenter(
                m_Board, 1, centerPhys + new GlassVec2(outerRadiusPhys + 1f, 0f));

            // Verify placements relative to Explode's inner clear ellipse in mapped Position space.
            AssertOutsideInnerEllipse(m_Board, lightOuter, center, radii);
            AssertOutsideInnerEllipse(m_Board, heavyOuter, center, radii);

            int explodedArgs = -1;
            m_Board.BombExploded += count => explodedArgs = count;
            m_Board.Explode(center, radius);

            Assert.IsTrue(innerA == null, "inner cup A cleared");
            Assert.IsTrue(innerB == null, "inner cup B on vertical ellipse inner boundary cleared");
            Assert.AreEqual(2, explodedArgs, "BombExploded reports inner ellipse destroyed count");
            Assert.IsTrue(lightOuter != null && heavyOuter != null && outsideOuter != null);

            float forcePhys = m_Board.Settings.BombBlastForce * m_Board.Mapping.PhysicsPerUnity;
            AssertRadialVelocityMatches(m_Board, lightOuter, centerPhys, outerRadiusPhys, forcePhys);
            AssertRadialVelocityMatches(m_Board, heavyOuter, centerPhys, outerRadiusPhys, forcePhys);
            AssertRadialVelocityMatches(m_Board, outsideOuter, centerPhys, outerRadiusPhys, forcePhys);

            m_Board.Simulation.TryGetBody(lightOuter.PhysicsHandle, out GlassBody lightBody);
            m_Board.Simulation.TryGetBody(heavyOuter.PhysicsHandle, out GlassBody heavyBody);
            m_Board.Simulation.TryGetBody(outsideOuter.PhysicsHandle, out GlassBody outsideBody);
            Assert.Greater(lightBody.Velocity.Length, 0.1f, "light cup received outward impulse");
            Assert.Greater(lightBody.Velocity.Length, heavyBody.Velocity.Length,
                "at equal FootCenter distance heavier cup accelerates less due to larger Heft");
            Assert.AreEqual(0f, outsideBody.Velocity.Length, 1e-4f, "cup beyond outer circle gets zero push");
        }

        private static void AssertOutsideInnerEllipse(BoardController board, MergeElement cup, Vector2 center, Vector2 radii)
        {
            board.Simulation.TryGetBody(cup.PhysicsHandle, out GlassBody b);
            Vector3 rootPos = cup.transform.position;
            Vector2 posU = new Vector2(rootPos.x, rootPos.y);
            float cupR = b.RimRadius * board.Mapping.UnityPerPhysics;
            float nx = (posU.x - center.x) / (radii.x + cupR);
            float ny = (posU.y - center.y) / (radii.y + cupR);
            Assert.Greater(nx * nx + ny * ny, 1f, "outer cup placed outside its inner clear ellipse");
        }

        [Test]
        public void PairFootprintHighSpeedFlightsKeepViewRootInsideTableEdges()
        {
            m_Board.Settings.UseCapsuleCollision = false;
            MergeElement probe = m_Board.SpawnElement(1, m_Board.ShooterPosition);
            Assert.IsNotNull(probe);
            Assert.AreEqual(GlassCollisionMode.PairFootprint, m_Board.Simulation.CollisionMode);

            int[] tiers = { 1, 5, 10 };
            float[] xOffsets = { -1.2f, 0f, 1.2f };
            var cups = new System.Collections.Generic.List<MergeElement>();
            foreach (int tier in tiers)
            {
                foreach (float xOff in xOffsets)
                {
                    Vector2 spawnPos = m_Board.ShooterPosition + new Vector2(xOff, 1.5f);
                    MergeElement cup = m_Board.SpawnElement(tier, spawnPos);
                    Assert.IsNotNull(cup);
                    m_Board.Simulation.TryGetSlot(cup.PhysicsHandle, out int slot);
                    m_Board.Simulation.GetBodyRef(slot).NoFuse = true;
                    GlassBoardTestDriver.SetKernelVelocityPhys(m_Board, cup.PhysicsHandle,
                        new GlassVec2(xOff * 15f, 44f));
                    cups.Add(cup);
                }
            }

            GlassBoardTestDriver.Step(m_Board, 200);
            TableGeometry table = m_Board.Simulation.Table;
            float farRailUnityY = m_Board.Mapping.ToUnity(table.EdgeStart[0]).Y;

            foreach (MergeElement cup in cups)
            {
                Assert.IsNotNull(cup, "no cup merged away during flight check");
                Vector3 rootPos = cup.transform.position;
                GlassVec2 rootPhys = m_Board.Mapping.ToPhysics(new GlassVec2(rootPos.x, rootPos.y));
                for (int e = 0; e < 4; e++)
                {
                    float depth = table.DepthBehindEdge(rootPhys, e);
                    Assert.GreaterOrEqual(depth, 0f, $"view root (贴图底) inside table edge {e} for tier {cup.Tier}, got {depth}");
                }
                Assert.Less(rootPos.y, farRailUnityY, "view root/贴图底 stays below far rail Unity Y (not over table top edge)");
            }
        }

        [Test]
        public void PairFootprintViewRootMatchesFootCenterAndDoesNotDriftDuringGrowth()
        {
            m_Board.Settings.UseCapsuleCollision = false;
            Vector2[] positions = { new Vector2(1.2f, 3.2f), new Vector2(3.8f, 4.8f), new Vector2(2.0f, 5.8f) };
            int[] tiers = { 1, 5, 10 };
            for (int i = 0; i < tiers.Length; i++)
            {
                MergeElement cup = m_Board.SpawnElement(tiers[i], positions[i]);
                m_Board.Simulation.TryGetSlot(cup.PhysicsHandle, out int slot);
                m_Board.Simulation.GetBodyRef(slot).NoFuse = true;
            }

            for (int i = 0; i < m_Board.Simulation.BodyCount; i++)
            {
                GlassBody b = m_Board.Simulation.GetBodyAt(i);
                MergeElement view = FindCupViewByHandle(b.Handle);
                Assert.IsNotNull(view);
                GlassVec2 expectedU = m_Board.Mapping.ToUnity(b.FootCenter);
                expectedU.X -= m_Board.Settings.CollisionOffsetXPixels / BoardSettings.PixelsPerUnit;
                expectedU.Y -= m_Board.Settings.CollisionLiftPixels / BoardSettings.PixelsPerUnit;
                Assert.Less(Vector2.Distance(positions[i], view.transform.position), 1e-4f);
                Assert.AreEqual(expectedU.X, view.transform.position.x, 1e-4f, "view root X equals FootCenter mapping");
                Assert.AreEqual(expectedU.Y, view.transform.position.y, 1e-4f, "view root Y equals FootCenter mapping");
            }

            for (int i = 0; i < m_Board.Simulation.BodyCount; i++)
            {
                GlassBody b = m_Board.Simulation.GetBodyAt(i);
                b.Growth = 0f;
                b.Velocity = default(GlassVec2);
                m_Board.Simulation.SetBodyAt(i, b);
            }

            Vector3[] startRoots = new Vector3[m_Board.Simulation.BodyCount];
            for (int i = 0; i < m_Board.Simulation.BodyCount; i++)
            {
                startRoots[i] = FindCupViewByHandle(m_Board.Simulation.GetBodyAt(i).Handle).transform.position;
            }

            for (int step = 0; step < 15; step++)
            {
                GlassBoardTestDriver.Step(m_Board, 1);
                for (int i = 0; i < m_Board.Simulation.BodyCount; i++)
                {
                    MergeElement view = FindCupViewByHandle(m_Board.Simulation.GetBodyAt(i).Handle);
                    Vector3 delta = view.transform.position - startRoots[i];
                    Assert.Less(Vector3.Magnitude(delta), 1e-4f, $"view root stationary across Growth 0->1 at step {step}");
                }
            }
        }

        [Test]
        public void PairFootprintLaunchSpawnsAtExpectedPositionWithoutJump()
        {
            m_Board.Settings.UseCapsuleCollision = false;
            m_Board.SpawnElement(4, m_Board.ShooterPosition);
            m_Board.ClearBoard();
            Assert.AreEqual(0, m_Board.AliveCount);

            Vector2 expectedRoot = m_Board.ShooterPosition + Vector2.up * 0.05f;
            m_Board.Launch();

            MergeElement launched = FindOnlyAliveCup();
            Assert.IsNotNull(launched);
            Assert.AreEqual(expectedRoot.x, launched.transform.position.x, 1e-4f, "launched view root X matches expected launch X immediately");
            Assert.AreEqual(expectedRoot.y, launched.transform.position.y, 1e-4f, "launched view root Y matches expected launch Y immediately");
            Assert.AreEqual(m_Board.ShooterPosition.x, launched.transform.position.x, 1e-4f, "launched view X equals ShooterPosition.x");

            m_Board.Simulation.TryGetBody(launched.PhysicsHandle, out GlassBody b);
            Assert.AreEqual(expectedRoot.x, m_Board.Mapping.ToUnity(b.FootCenter).X, 1e-4f, "FootCenter maps to expected launch root X");
            Assert.AreEqual(expectedRoot.y + m_Board.Settings.CollisionLiftPixels / BoardSettings.PixelsPerUnit, m_Board.Mapping.ToUnity(b.FootCenter).Y, 1e-4f, "FootCenter maps to expected launch root Y");
        }

        private MergeElement FindCupViewByHandle(int handle)
        {
            foreach (MergeElement view in m_BoardObject.GetComponentsInChildren<MergeElement>(false))
            {
                if (view != null && view.PhysicsHandle == handle) return view;
            }
            return null;
        }

        private MergeElement FindOnlyAliveCup()
        {
            MergeElement found = null;
            foreach (MergeElement view in m_BoardObject.GetComponentsInChildren<MergeElement>(false))
            {
                if (view == null || !view.IsAlive) continue;
                Assert.IsNull(found, "expected exactly one alive cup");
                found = view;
            }
            return found;
        }

        private static void AssertRadialVelocityMatches(BoardController board, MergeElement cup, GlassVec2 centerPhys, float outerRadiusPhys, float forcePhys)
        {
            board.Simulation.TryGetBody(cup.PhysicsHandle, out GlassBody b);
            GlassVec2 anchor = board.Simulation.CollisionMode == GlassCollisionMode.Capsule
                ? board.Simulation.GetCapsuleCenter(in b)
                : b.FootCenter;
            GlassVec2 d = anchor - centerPhys;
            float dist = d.Length;
            Vector2 expected = Vector2.zero;
            if (dist <= outerRadiusPhys && dist > 1e-5f)
            {
                float mag = (1f - dist / outerRadiusPhys) * forcePhys / b.Heft;
                expected = new Vector2(d.X / dist * mag, d.Y / dist * mag);
            }

            Assert.AreEqual(expected.x, b.Velocity.X, 1e-3f, "kernel impulse dx component");
            Assert.AreEqual(expected.y, b.Velocity.Y, 1e-3f, "kernel impulse dy component");
        }

        private static float AverageGreenBlue(FailWarningState state, bool green)
        {
            float sum = 0f;
            const int steps = 200;
            for (int i = 0; i < steps; i++)
            {
                float t = i * (Mathf.PI * 2f / 8f) / steps;
                Color c = BoardController.EvaluateFloorLineColor(state, t);
                sum += green ? c.g : c.b;
            }

            return sum / steps;
        }

        private static float ColorDeltaRate(FailWarningState state)
        {
            float delta = 0f;
            Color prev = BoardController.EvaluateFloorLineColor(state, 0f);
            for (int i = 1; i <= 200; i++)
            {
                float t = i * 0.01f;
                Color cur = BoardController.EvaluateFloorLineColor(state, t);
                delta += Mathf.Abs(cur.r - prev.r) + Mathf.Abs(cur.g - prev.g) + Mathf.Abs(cur.b - prev.b);
                prev = cur;
            }

            return delta;
        }

        private int CountAliveOfTier(int tier)
        {
            int count = 0;
            foreach (MergeElement e in m_BoardObject.GetComponentsInChildren<MergeElement>())
            {
                if (e != null && e.IsAlive && e.Tier == tier) count++;
            }

            return count;
        }

        private BombBehaviour FindActiveBomb()
        {
            foreach (BombBehaviour b in m_BoardObject.GetComponentsInChildren<BombBehaviour>())
            {
                if (b != null && !b.IsExploded) return b;
            }

            return null;
        }
    }
}
