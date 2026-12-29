using System.Reflection;
using JuiceZuneloCash.Core.Items;
using JuiceZuneloCash.Runtime.Art;
using JuiceZuneloCash.Runtime.Board;
using JuiceZuneloCash.Runtime.UI;
using NUnit.Framework;
using UnityEngine;

namespace JuiceZuneloCash.Tests
{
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
            m_Board.Settings.MergeOnlyAtCell = false;
        }

        [TearDown]
        public void TearDown()
        {
            if (m_BoardObject != null)
            {
                Object.DestroyImmediate(m_BoardObject);
            }

            Physics2D.simulationMode = SimulationMode2D.FixedUpdate;
        }

        [Test]
        public void PhysicsMaterialsIterationsAndWallFrictionAreConfigured()
        {
            Assert.AreEqual(10, Physics2D.velocityIterations);
            Assert.AreEqual(10, Physics2D.positionIterations);
            Assert.AreEqual(0.02f, m_Board.Settings.ElementBounciness, 0.0001f);
            Assert.AreEqual(0.15f, m_Board.Settings.ElementFriction, 0.0001f);
            Assert.AreEqual(0.17f, m_Board.Settings.WallFriction, 0.0001f);
            Assert.AreEqual(0.25f, m_Board.Settings.LaunchCooldown, 0.0001f);
            Assert.AreEqual(1.0f, m_Board.Settings.MaxPushTravelTime, 0.0001f);

            PhysicsMaterial2D elementMat = m_Board.PhysicsMaterial;
            Assert.IsNotNull(elementMat);
            Assert.AreEqual(0.02f, elementMat.bounciness, 0.0001f);
            Assert.AreEqual(0.15f, elementMat.friction, 0.0001f);

            PhysicsMaterial2D wallMat = m_Board.WallPhysicsMaterial;
            Assert.IsNotNull(wallMat);
            Assert.AreEqual(0.17f, wallMat.friction, 0.0001f);
            foreach (string wall in new[] { "WallLeft", "WallRight", "Ceiling", "BottomWall" })
            {
                BoxCollider2D box = m_Board.transform.Find("Table/" + wall).GetComponent<BoxCollider2D>();
                Assert.AreSame(wallMat, box.sharedMaterial, wall + " uses wall physics material");
            }

            MergeElement cup = m_Board.SpawnElement(1, new Vector2(1f, 2f));
            Assert.AreSame(elementMat, cup.Collider.sharedMaterial, "cup collider keeps element material, not wall material");
            Assert.AreEqual(0f, cup.Body.drag, 0.0001f, "cup linear drag is cleared to avoid double damping");
        }

        [Test]
        public void TierMassTableMatchesAndClampsOutOfRange()
        {
            float[] expected =
            {
                0.53f, 0.73f, 0.78f, 1.00f, 1.08f, 1.30f, 1.68f, 2.29f,
                3.38f, 6.64f, 7.20f, 7.20f, 7.20f, 7.20f, 7.20f, 7.20f,
            };
            Assert.AreEqual(16, BoardSettings.TierMasses.Length);
            for (int i = 0; i < expected.Length; i++)
            {
                Assert.AreEqual(expected[i], BoardSettings.TierMasses[i], 0.0001f, "mass index " + i);
                MergeElement cup = m_Board.SpawnElement(i + 1, new Vector2(1f + i * 0.01f, 4f));
                Assert.AreEqual(expected[i], cup.Body.mass, 0.0001f, "spawned mass tier " + (i + 1));
            }

            MergeElement element = m_Board.SpawnElement(5, new Vector2(2f, 5f));
            element.ApplyTier(0, m_Art);
            Assert.AreEqual(0.53f, element.Body.mass, 0.0001f, "tier 0 clamps to first mass");
            element.ApplyTier(-3, m_Art);
            Assert.AreEqual(0.53f, element.Body.mass, 0.0001f, "negative tier clamps to first mass");
            element.ApplyTier(99, m_Art);
            Assert.AreEqual(7.20f, element.Body.mass, 0.0001f, "tier above table clamps to last mass");
            Assert.AreEqual(0.53f, BoardSettings.GetTierMass(-100), 0.0001f);
        }

        [Test]
        public void FixedUpdateAppliesExponentialDecayAndRestSpeedWithoutTouchingSpecialStates()
        {
            MergeElement cup = m_Board.SpawnElement(1, new Vector2(1f, 5f));
            cup.Body.velocity = new Vector2(10f, 0f);
            InvokeFixedUpdate();
            float expectedSpeed = 10f * Mathf.Pow(m_Board.Settings.SlideDecayBase, Time.fixedDeltaTime);
            Assert.AreEqual(expectedSpeed, cup.Body.velocity.x, 0.001f);
            Assert.AreEqual(0f, cup.Body.drag, 0.0001f);

            cup.Body.velocity = new Vector2(m_Board.Settings.RestSpeed * 0.5f, 0f);
            InvokeFixedUpdate();
            Assert.AreEqual(Vector2.zero, cup.Body.velocity, "below RestSpeed snaps to zero");

            MergeElement merging = m_Board.SpawnElement(1, new Vector2(2f, 5f));
            merging.MarkMerging();
            merging.Body.velocity = new Vector2(5f, 0f);
            InvokeFixedUpdate();
            Assert.AreEqual(5f, merging.Body.velocity.x, 0.001f, "merging cup is not damped as normal cup");

            cup.Body.velocity = new Vector2(8f, 0f);
            m_Board.SetPaused(true);
            m_Board.SetPaused(false);
            typeof(BoardController).GetField("_state", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(m_Board, BoardState.Failed);
            InvokeFixedUpdate();
            Assert.AreEqual(8f, cup.Body.velocity.x, 0.001f, "failed board skips fixed decay");
        }

        [Test]
        public void MergeGapThresholdInsideAndOutsideScan()
        {
            m_Board.Settings.MergeGap = 0.035f;
            m_Board.Settings.MergeCooldown = 0f;

            MergeElement outsideA = m_Board.SpawnElement(3, new Vector2(1f, 6f));
            MergeElement outsideB = m_Board.SpawnElement(3, new Vector2(1f, 5f));
            SetHorizontalColliderGap(outsideA, outsideB, m_Board.Settings.MergeGap + 0.05f);

            m_Board.ScanProximityMerges();
            RunMergeQueue();
            Assert.AreEqual(0, m_Session.Levels.MergeCount, "gap larger than MergeGap does not merge");
            Assert.IsFalse(outsideA.IsMerging);
            Assert.IsFalse(outsideB.IsMerging);

            MergeElement insideA = m_Board.SpawnElement(4, new Vector2(3f, 6f));
            MergeElement insideB = m_Board.SpawnElement(4, new Vector2(3f, 5f));
            SetHorizontalColliderGap(insideA, insideB, m_Board.Settings.MergeGap * 0.5f);

            m_Board.ScanProximityMerges();
            Assert.IsTrue(insideA.IsMerging && insideB.IsMerging, "scan flags pair inside MergeGap before merge processing");
            RunMergeQueue();

            Assert.AreEqual(1, m_Session.Levels.MergeCount, "gap inside MergeGap merges exactly once");
            int survivors = 0;
            if (insideA != null) survivors++;
            if (insideB != null) survivors++;
            Assert.AreEqual(1, survivors);
        }

        [Test]
        public void CollisionScanAndChainEntriesDoNotDoubleMerge()
        {
            MergeElement a = m_Board.SpawnElement(2, new Vector2(1.2f, 5.5f));
            MergeElement b = m_Board.SpawnElement(2, new Vector2(1.2f, 5.65f));
            SetHorizontalColliderGap(a, b, 0.01f);

            m_Board.NotifyCupTouch(a, b);
            m_Board.NotifyCupTouch(b, a);
            m_Board.RequestMerge(a, b);
            m_Board.ScanProximityMerges();
            RunMergeQueue();
            RunMergeQueue();

            Assert.AreEqual(1, m_Session.Levels.MergeCount, "collision and scan share RequestMerge dedup");
            Assert.AreEqual(1, CountAliveOfTier(3));

            MergeElement c = m_Board.SpawnElement(3, new Vector2(1.2f, 6.0f));
            MergeElement upgraded = null;
            foreach (MergeElement candidate in m_BoardObject.GetComponentsInChildren<MergeElement>())
            {
                if (candidate != c && candidate.Tier == 3) upgraded = candidate;
            }
            Assert.IsNotNull(upgraded);
            SetCenterDistance(upgraded, c, 0.4f);
            m_Board.RequestMerge(c, upgraded);
            RunMergeQueue();
            Assert.AreEqual(2, m_Session.Levels.MergeCount, "one chain merge settles once");

            MergeElement n1 = m_Board.SpawnElement(6, new Vector2(3.5f, 5.5f));
            MergeElement n2 = m_Board.SpawnElement(6, new Vector2(3.5f, 5.6f));
            MergeElement n3 = m_Board.SpawnElement(6, new Vector2(3.5f, 5.7f));
            m_Board.RequestMerge(n1, n2);
            m_Board.RequestMerge(n2, n3);
            m_Board.ScanProximityMerges();
            RunMergeQueue();
            Assert.AreEqual(1, m_Session.Levels.MergeCount - 2, "pairing three same-tier cups consumes at most pairs once");
        }

        [Test]
        public void MergeCooldownBlocksScanUntilElapsed()
        {
            m_Board.Settings.MergeCooldown = 5f;
            MergeElement firstA = m_Board.SpawnElement(2, new Vector2(1f, 5f));
            MergeElement firstB = m_Board.SpawnElement(2, new Vector2(1f, 5.1f));
            m_Board.RequestMerge(firstA, firstB);
            RunMergeQueue();
            Assert.AreEqual(1, m_Session.Levels.MergeCount);

            MergeElement nextA = m_Board.SpawnElement(4, new Vector2(3f, 5f));
            MergeElement nextB = m_Board.SpawnElement(4, new Vector2(3f, 5.05f));
            m_Board.ScanProximityMerges();
            RunMergeQueue();
            Assert.AreEqual(1, m_Session.Levels.MergeCount, "MergeCooldown suppresses immediate next scan merge");
            Assert.IsFalse(nextA.IsMerging);
        }

        [Test]
        public void WarningStateMachineNormalApproachCrossingAndRecovery()
        {
            float lineY = m_Board.FloorWorldY;
            m_Board.Settings.WholeItemPastLine = false;
            m_Board.Settings.AlertOnDelay = 0.25f;
            m_Board.Settings.LaunchGraceSeconds = 0.7f;

            MergeElement cup = m_Board.SpawnElement(1, new Vector2(2.7f, 5f));
            PlaceCupBottom(cup, lineY + m_Board.Settings.WarningDistance + 0.5f, Vector2.zero);
            InvokeFailDetection(1f);
            Assert.AreEqual(FailWarningState.Normal, m_Board.WarningState);
            Assert.IsFalse(m_Board.IsWarning);

            PlaceCupBottom(cup, lineY + 0.3f, Vector2.zero);
            InvokeFailDetection(0.1f);
            Assert.AreEqual(FailWarningState.Normal, m_Board.WarningState, "near line before AlertOnDelay stays normal");
            Assert.IsFalse(m_Board.IsWarning);

            InvokeFailDetection(0.16f);
            Assert.AreEqual(FailWarningState.Approaching, m_Board.WarningState);
            Assert.IsTrue(m_Board.IsWarning);
            Assert.AreEqual(BoardState.Playing, m_Board.State);

            PlaceCupBottom(cup, lineY - 0.05f, Vector2.zero);
            InvokeFailDetection(0.2f);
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

            PlaceCupBottom(cup, lineY + 2.5f, Vector2.zero);
            InvokeFailDetection(0.016f);
            Assert.AreEqual(FailWarningState.Normal, m_Board.WarningState, "returning to safe zone recovers to normal");
            Assert.IsFalse(m_Board.IsWarning);
            Assert.AreEqual(BoardState.Playing, m_Board.State);

            PlaceCupBottom(cup, lineY - 0.05f, Vector2.zero);
            m_Board.Settings.FailStableSeconds = 0.5f;
            InvokeFailDetection(0.3f);
            Assert.AreEqual(BoardState.Playing, m_Board.State);
            InvokeFailDetection(0.25f);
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
            PlaceCupBottom(launched, lineY - 0.2f, Vector2.zero);
            launched.MarkLaunched();
            InvokeFailDetection(1f);
            Assert.AreEqual(BoardState.Playing, m_Board.State, "launch grace never fails");
            Assert.AreEqual(FailWarningState.Normal, m_Board.WarningState, "launch grace never warns");

            MergeElement nearLaunched = m_Board.SpawnElement(1, new Vector2(2.4f, 5f));
            PlaceCupBottom(nearLaunched, lineY + 0.2f, Vector2.zero);
            nearLaunched.MarkLaunched();
            InvokeFailDetection(1f);
            Assert.AreEqual(FailWarningState.Normal, m_Board.WarningState, "freshly launched cup in warning band not warned");

            typeof(MergeElement).GetField("_launchedAt", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(launched, Time.time - m_Board.Settings.LaunchGraceSeconds - 0.05f);
            Object.DestroyImmediate(nearLaunched.gameObject);
            InvokeFailDetection(0.2f);
            Assert.AreEqual(FailWarningState.Crossing, m_Board.WarningState, "after launch grace crossing state resumes");
            Assert.AreEqual(BoardState.Playing, m_Board.State);

            m_Board.ClearBoard();
            m_Board.Settings.WholeItemPastLine = true;
            MergeElement whole = m_Board.SpawnElement(1, new Vector2(2.7f, 5f));
            Physics2D.SyncTransforms();
            float rootBelowBottom = whole.transform.position.y - whole.Bottom;
            float topAboveRoot = whole.Top - whole.transform.position.y;
            Vector2 rootPos = new Vector2(2.7f, lineY + 0.05f - topAboveRoot);
            whole.transform.position = rootPos;
            whole.Body.position = rootPos;
            whole.Body.velocity = Vector2.zero;
            Physics2D.SyncTransforms();
            Assert.Less(whole.Bottom, lineY, "bottom is already below line");
            Assert.Greater(whole.Top, lineY, "top is still above line");

            InvokeFailDetection(0.3f);
            Assert.AreEqual(FailWarningState.Approaching, m_Board.WarningState, "WholeItemPastLine=true only warns near line when top crosses");
            Assert.AreEqual(BoardState.Playing, m_Board.State);

            whole.transform.position = new Vector3(rootPos.x, lineY - 0.1f - topAboveRoot, 0f);
            whole.Body.position = whole.transform.position;
            Physics2D.SyncTransforms();
            Assert.Less(whole.Top, lineY, "now top is past line");
            InvokeFailDetection(0.1f);
            Assert.AreEqual(FailWarningState.Crossing, m_Board.WarningState, "WholeItemPastLine=true crossing once whole item passes");
            Assert.Greater(topAboveRoot, Mathf.Abs(rootBelowBottom), "cup body extends upward from bottom-anchor root");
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
                InvokeBoardFail();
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

        [Test]
        public void BombAirLaunchExplodesOnFixedFuseAndShowsMatchingRangeRing()
        {
            m_Board.Settings.BombExplosionRadius = 0.85f;
            m_Board.Settings.BombFuseSeconds = 1.5f;
            m_Board.Settings.BombBoomLeadSeconds = 0.5f;
            int bombsBefore = m_Session.Inventory.GetCount(ItemType.Bomb);

            MergeElement nearCup = m_Board.SpawnElement(3, new Vector2(2.0f, 5.0f));
            Vector2 blastPoint = new Vector2(2.0f, 5.6f);

            m_Board.ArmBomb();
            m_Board.Launch();
            BombBehaviour bomb = FindActiveBomb();
            Assert.IsNotNull(bomb, "launched bomb exists");
            Assert.AreEqual(bombsBefore - 1, m_Session.Inventory.GetCount(ItemType.Bomb));

            bomb.transform.position = blastPoint;
            bomb.Body.velocity = Vector2.zero;
            Physics2D.SyncTransforms();

            Assert.IsNotNull(bomb.RangeRenderer);
            Assert.IsTrue(bomb.RangeRenderer.enabled, "range ring visible immediately from launch");
            Assert.AreEqual(Color.white, bomb.RangeRenderer.color, "range ring solid opaque white with original art color, no red flash or alpha fade");

            bomb.TickFuse(0.4f);
            Assert.IsTrue(bomb.RangeRenderer.enabled, "range ring still visible early in fuse before lead window");
            bomb.TickFuse(0.7f);
            Assert.IsTrue(bomb.RangeRenderer.enabled, "range ring visible in lead window as well");
            Assert.AreEqual(GameArt.Explosion, bomb.RangeRenderer.sprite.name, "range ring reuses explosion_range art");
            Vector2 expectedRadii = m_Board.GetExplosionRadii(m_Board.Settings.BombExplosionRadius);
            float ringDiameter = bomb.RangeRenderer.sprite.bounds.size.x * bomb.RangeRenderer.transform.lossyScale.x;
            float ringHeight = bomb.RangeRenderer.sprite.bounds.size.y * bomb.RangeRenderer.transform.lossyScale.y;
            Assert.AreEqual(2f * expectedRadii.x, ringDiameter, 0.001f, "ring horizontal diameter matches 2*rx");
            Assert.AreEqual(2f * expectedRadii.y, ringHeight, 0.001f, "ring vertical diameter matches 2*ry");
            Assert.AreEqual(238f / 314f, ringHeight / ringDiameter, 0.001f, "ring preserves explosion_range image aspect ratio");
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
            Assert.IsTrue(bomb == null, "bomb object destroyed after explosion");
            Assert.AreEqual(0, m_Board.AliveBombCount);
        }

        [Test]
        public void BombStrikeClearOnTouchDefaultsOffAndCanBeEnabled()
        {
            m_Board.Settings.BombStrikeClearOnTouch = false;
            MergeElement cup = m_Board.SpawnElement(2, new Vector2(2f, 5f));
            GameObject bombObject = new GameObject("ManualBomb");
            bombObject.AddComponent<Rigidbody2D>();
            bombObject.AddComponent<CircleCollider2D>();
            BombBehaviour bomb = bombObject.AddComponent<BombBehaviour>();
            bomb.Setup(m_Board, m_Art, m_Board.PhysicsMaterial);

            var collision = (Collision2D)System.Activator.CreateInstance(typeof(Collision2D), true);
            typeof(Collision2D).GetField("m_Collider", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(collision, cup.Collider.GetInstanceID());
            typeof(BombBehaviour).GetMethod("OnCollisionEnter2D", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(bomb, new object[] { collision });
            bomb.TickFuse(0f);
            Assert.IsFalse(cup.IsMerging, "with BombStrikeClearOnTouch=false touch does not clear cup");
            Assert.IsTrue(cup.gameObject != null);

            m_Board.Settings.BombStrikeClearOnTouch = true;
            typeof(BombBehaviour).GetMethod("OnCollisionEnter2D", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(bomb, new object[] { collision });
            bomb.TickFuse(0f);
            Assert.IsTrue(cup == null, "with BombStrikeClearOnTouch=true touch clears cup");
            Object.DestroyImmediate(bombObject);
        }

        [Test]
        public void ExplosionClearsInnerEllipseAndPushesOuterEllipseByNormalizedDistance()
        {
            float radius = m_Board.Settings.BombExplosionRadius;
            Vector2 radii = m_Board.GetExplosionRadii(radius);
            float rx = radii.x;
            float ry = radii.y;
            Assert.Less(ry, rx, "explosion_range ellipse is wider than tall (314x238)");

            Vector2 center = new Vector2(2.5f, 5f);
            m_Board.Settings.BombBlastForce = 4.5f;

            MergeElement innerA = m_Board.SpawnElement(2, center + new Vector2(0.2f, 0f));
            MergeElement innerB = m_Board.SpawnElement(3, center + new Vector2(0f, 1f));
            Vector2 innerBPos = center + new Vector2(0f, ry + GetCupRadius(innerB) - 0.02f);
            innerB.transform.position = innerBPos;
            innerB.Body.position = innerBPos;

            MergeElement lightOuter = m_Board.SpawnElement(1, center + new Vector2(1.5f * rx, 0f));
            MergeElement heavyOuter = m_Board.SpawnElement(10, center + new Vector2(0f, 1f));
            float heavyR = GetCupRadius(heavyOuter);
            float heavyY = (ry + heavyR + 2f * ry) * 0.5f; // midpoint between inner clear boundary and outer ellipse boundary
            heavyOuter.transform.position = center + new Vector2(0f, heavyY);
            heavyOuter.Body.position = heavyOuter.transform.position;

            // Outside the outer ellipse vertically (norm > 1), but still inside a circle of radius 2*rx — proves elliptical bounds
            float beyondOuterEllipseY = 2f * ry + 0.05f;
            Assert.Less(beyondOuterEllipseY, 2f * rx, "test point lies inside circle radius 2*rx for shape check");
            MergeElement beyondEllipseButInCircle = m_Board.SpawnElement(1, center + new Vector2(0f, beyondOuterEllipseY));
            MergeElement farCup = m_Board.SpawnElement(1, center + new Vector2(2.2f * rx, 0f));
            Physics2D.SyncTransforms();

            float lightDist = Vector2.Distance(lightOuter.transform.position, center);
            float heavyDist = Vector2.Distance(heavyOuter.transform.position, center);
            Assert.Greater(lightDist, rx + GetCupRadius(lightOuter), "lightOuter is outside its inner clear ellipse");

            int explodedArgs = -1;
            m_Board.BombExploded += count => explodedArgs = count;
            m_Board.Explode(center, radius);

            Assert.IsTrue(innerA == null, "inner cup A cleared");
            Assert.IsTrue(innerB == null, "inner cup B on vertical ellipse inner boundary cleared");
            Assert.AreEqual(2, explodedArgs, "BombExploded reports inner ellipse destroyed count");
            Assert.IsNotNull(lightOuter);
            Assert.IsNotNull(heavyOuter);
            Assert.IsNotNull(beyondEllipseButInCircle.gameObject, "cup outside outer ellipse vertically not affected");
            Assert.AreEqual(Vector2.zero, beyondEllipseButInCircle.Body.velocity, "cup outside outer ellipse receives no push");

            Vector2 expectedLightDir = ((Vector2)lightOuter.transform.position - center).normalized;
            float lightNorm = lightDist / (2f * rx);
            float expectedLightSpeed = (1f - lightNorm) * m_Board.Settings.BombBlastForce / Mathf.Max(0.2f, lightOuter.Body.mass);
            Assert.AreEqual(expectedLightSpeed, lightOuter.Body.velocity.magnitude, 0.001f, "outer speed uses normalized elliptical distance falloff");
            Assert.Less(Vector2.Angle(expectedLightDir, lightOuter.Body.velocity), 0.5f, "outer velocity is radial");

            float heavyNorm = heavyDist / (2f * ry);
            float expectedHeavySpeed = (1f - heavyNorm) * m_Board.Settings.BombBlastForce / Mathf.Max(0.2f, heavyOuter.Body.mass);
            Assert.AreEqual(expectedHeavySpeed, heavyOuter.Body.velocity.magnitude, 0.001f, "heavy outer cup velocity formula");
            Assert.Less(heavyOuter.Body.velocity.magnitude, lightOuter.Body.velocity.magnitude, "heavier cup accelerates less at same normalized elliptical distance");
            Assert.AreEqual(Vector2.zero, farCup.Body.velocity, "cup beyond outer ellipse horizontally not pushed");

            Vector2 outer = new Vector2(2f * rx, 2f * ry);
            Vector2 zeroDir = BoardController.ComputeOuterBlastVelocity(center, center, outer, m_Board.Settings.BombBlastForce, 0.53f);
            Assert.IsFalse(float.IsNaN(zeroDir.x) || float.IsNaN(zeroDir.y), "zero distance produces no NaN");
            Assert.AreEqual(m_Board.Settings.BombBlastForce / 0.53f, zeroDir.magnitude, 0.001f, "zero distance still uses safe direction and falloff 1");

            Vector2 lowMass = BoardController.ComputeOuterBlastVelocity(center + Vector2.right, center, outer, m_Board.Settings.BombBlastForce, 0.05f);
            float expectedLowMass = (1f - 1f / outer.x) * (m_Board.Settings.BombBlastForce / 0.2f);
            Assert.AreEqual(expectedLowMass, lowMass.magnitude, 0.001f, "mass denominator clamped at 0.2");
            Assert.AreEqual(Vector2.zero, BoardController.ComputeOuterBlastVelocity(center + Vector2.up * (2f * ry + 0.05f), center, outer, 4.5f, 1f), "beyond outer ellipse vertically yields zero velocity");
        }

        private static float GetCupRadius(MergeElement cup)
        {
            Vector2 extents = cup.Collider.bounds.extents;
            return Mathf.Max(extents.x, extents.y);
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
                if (b != null) return b;
            }

            return null;
        }

        private static void InvokeBombUpdate(BombBehaviour bomb)
        {
            typeof(BombBehaviour).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(bomb, null);
        }

        private static void SetHorizontalColliderGap(MergeElement a, MergeElement b, float desiredGap)
        {
            b.transform.position = a.transform.position + Vector3.right;
            b.Body.position = b.transform.position;
            Physics2D.SyncTransforms();
            for (int i = 0; i < 5; i++)
            {
                float current = Physics2D.Distance(a.Collider, b.Collider).distance;
                Vector3 p = b.transform.position;
                p.x -= current - desiredGap;
                b.transform.position = p;
                b.Body.position = p;
                Physics2D.SyncTransforms();
            }
        }

        private static void SetCenterDistance(MergeElement a, MergeElement b, float distance)
        {
            Vector3 pos = a.transform.position + Vector3.up * distance;
            b.transform.position = pos;
            b.Body.position = pos;
            Physics2D.SyncTransforms();
        }

        private static void PlaceCupBottom(MergeElement cup, float bottomY, Vector2 velocity)
        {
            Physics2D.SyncTransforms();
            float belowRoot = cup.transform.position.y - cup.Bottom;
            Vector2 rootPos = new Vector2(2.7f, bottomY + belowRoot);
            cup.transform.position = rootPos;
            cup.Body.position = rootPos;
            cup.Body.velocity = velocity;
            Physics2D.SyncTransforms();
        }

        private void InvokeFixedUpdate()
        {
            typeof(BoardController).GetMethod("FixedUpdate", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(m_Board, null);
        }

        private void InvokeFailDetection(float deltaTime)
        {
            typeof(BoardController).GetMethod("UpdateFailDetection", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(m_Board, new object[] { deltaTime });
        }

        private void InvokeBoardFail()
        {
            typeof(BoardController).GetMethod("Fail", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(m_Board, null);
        }

        private void RunMergeQueue()
        {
            typeof(BoardController).GetMethod("ProcessMergeQueue", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(m_Board, null);
        }
    }
}
