using JuiceZuneloCash.Core.GlassSim;
using JuiceZuneloCash.Core.Session;
using JuiceZuneloCash.Runtime.Art;
using JuiceZuneloCash.Runtime.Board;
using NUnit.Framework;
using UnityEngine;

namespace JuiceZuneloCash.Tests
{
    [TestFixture]
    public class BoardMergeTests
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
            Assert.IsNotEmpty(artGuids, "GameArt asset must exist for tier sprite sizes");
            m_Art = UnityEditor.AssetDatabase.LoadAssetAtPath<GameArt>(
                UnityEditor.AssetDatabase.GUIDToAssetPath(artGuids[0]));
            Assert.IsNotNull(m_Art);

            m_BoardObject = new GameObject("BoardMergeTestHost");
            m_Board = m_BoardObject.AddComponent<BoardController>();
            m_Board.CupPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<MergeElement>(
                "Assets/JuiceZuneloCash/ABResources/Board/Cup.prefab");
            Assert.IsNotNull(m_Board.CupPrefab, "Cup.prefab must load for merge tests");
            var cameraObject = new GameObject("Camera");
            cameraObject.transform.SetParent(m_BoardObject.transform, false);
            Camera camera = cameraObject.AddComponent<Camera>();
            m_Board.Initialize(m_Session, camera, m_Art);
            Assert.IsTrue(m_Board.Simulation.MaxTierVanishes, "board runs kernel with MaxTierVanishes enabled");
        }

        [TearDown]
        public void TearDown()
        {
            if (m_BoardObject != null)
            {
                Object.DestroyImmediate(m_BoardObject);
            }

            m_Art = null;
        }

        [Test]
        public void SameTierFuseGapPairMergesAtMidpointIntoNextTierAndGrowsView()
        {
            int fusedBusinessEvents = 0;
            MergeReport lastReport = null;
            m_Board.Merged += r =>
            {
                fusedBusinessEvents++;
                lastReport = r;
            };

            GlassTierDefinition t2def = GlassTierCatalog.Get(2);
            GlassBoardTestDriver.SpawnPairAtClearance(m_Board, 2, 0.04f, true, new GlassVec2(0f, -1f), out MergeElement incoming, out MergeElement target);
            GlassSimulation sim = m_Board.Simulation;
            sim.TryGetSlot(incoming.PhysicsHandle, out int slotA);
            sim.TryGetSlot(target.PhysicsHandle, out int slotB);
            Assert.AreEqual(0.04f, sim.MeasurePairClearance(slotA, slotB, out _), 1e-3f);
            Assert.Greater(0.04f, GlassTuning.Slop);
            Assert.LessOrEqual(0.04f, sim.EffectiveFuseGap);

            GlassBoardTestDriver.Step(m_Board, 1);

            Assert.IsTrue(incoming.IsMerging && target.IsMerging);
            Assert.IsFalse(incoming.IsAlive || target.IsAlive, "departing images are not gameplay targets");
            Assert.AreEqual(1, m_Board.Simulation.BodyCount, "two bodies replaced by one in kernel");
            Assert.AreEqual(1, m_Board.AliveCount);
            Assert.AreEqual(1, m_Session.Levels.MergeCount);
            Assert.AreEqual(1, fusedBusinessEvents, "BoardController.Merged fires once for the fusion");
            Assert.IsNotNull(lastReport);
            Assert.IsFalse(lastReport.Vanished);
            Assert.AreEqual(3, lastReport.ResultingTier);

            MergeElement resultView = FindOnlyAliveCupView();
            Assert.IsNotNull(resultView);
            Assert.AreEqual(3, resultView.Tier);
            Assert.AreEqual(m_Art.Cup(3), resultView.Renderer.sprite, "view applied tier 3 sprite");
            GlassBody resultBody = m_Board.Simulation.GetBodyAt(0);
            bool capsuleMode = sim.CollisionMode == GlassCollisionMode.Capsule;
            GlassVec2 expectedViewRootPhys = capsuleMode ? resultBody.Position : resultBody.FootCenter;
            GlassVec2 expectedViewUnity = m_Board.Mapping.ToUnity(expectedViewRootPhys);
            if (!capsuleMode)
            {
                expectedViewUnity.X -= m_Board.Settings.CollisionOffsetXPixels / BoardSettings.PixelsPerUnit;
                expectedViewUnity.Y -= m_Board.Settings.CollisionLiftPixels / BoardSettings.PixelsPerUnit;
            }
            Assert.AreEqual(expectedViewUnity.X, resultView.transform.position.x, 1e-3f, "result view root at mode anchor X");
            Assert.AreEqual(expectedViewUnity.Y, resultView.transform.position.y, 1e-3f, "result view root at mode anchor Y");
            Assert.AreEqual(0f, resultBody.Growth, 1e-4f, "fusion result starts Growth at 0");
            Assert.AreEqual(0f, resultView.transform.localScale.x, 1e-4f, "view scales to zero at Growth 0");

            // Run remaining growth ticks through the board pipeline; view scale follows Growth.
            float separation = Vector3.Distance(incoming.transform.position, target.transform.position);
            GlassBoardTestDriver.Step(m_Board, 4);
            Assert.Less(Vector3.Distance(incoming.transform.position, target.transform.position), separation);
            Assert.Greater(resultView.transform.localScale.x, 0f);
            GlassBoardTestDriver.Step(m_Board, 8);
            Assert.IsTrue(incoming == null && target == null, "both departing images recycled after collapse");
            m_Board.Simulation.TryGetBody(resultView.PhysicsHandle, out resultBody);
            Assert.AreEqual(1f, resultBody.Growth, 1e-4f, "Growth reaches 1 after about 10 ticks");
            Assert.AreEqual(resultView.BaseScale.x, resultView.transform.localScale.x, 1e-3f, "view localScale back to base at Growth 1");
            Assert.AreEqual(resultView.BaseScale.y, resultView.transform.localScale.y, 1e-3f);
            Assert.AreEqual(t2def.Tier + 1, resultView.Tier);
        }

        [TestCase(0f)]
        [TestCase(0.4f)]
        [TestCase(-0.4f)]
        public void DifferentTiersMoveWithoutDeformingOnImpact(float offset)
        {
            var sim = m_Board.Simulation;
            MergeElement target = m_Board.SpawnElement(5, new Vector2(2.7f, 5f));
            int handle = sim.Launch(2, sim.GetBodyAt(0).FootCenter
                + new GlassVec2(offset * m_Board.Mapping.PhysicsPerUnity, -4f)
                - GlassBody.FootShiftForTier(2), new GlassVec2(0f, 44f));
            MergeElement shot = GlassBoardTestDriver.FindViewByHandle(m_BoardObject, handle);
            Vector3 targetPivot = target.Renderer.transform.localPosition;
            Vector3 shotPivot = shot.Renderer.transform.localPosition;
            Vector3 targetScale = target.Renderer.transform.localScale;
            Vector3 shotScale = shot.Renderer.transform.localScale;
            Vector3 initial = target.transform.position;
            int impacts = 0;
            sim.CupImpact += (_, __, normal, speed) => impacts++;

            for (int step = 0; step < 60; step++)
            {
                GlassBoardTestDriver.Step(m_Board);
                Assert.AreEqual(targetScale, target.Renderer.transform.localScale);
                Assert.AreEqual(shotScale, shot.Renderer.transform.localScale);
                Assert.AreEqual(targetPivot, target.Renderer.transform.localPosition);
                Assert.AreEqual(shotPivot, shot.Renderer.transform.localPosition);
                Assert.AreEqual(target.BaseScale, target.transform.localScale);
                Assert.AreEqual(shot.BaseScale, shot.transform.localScale);
            }

            Assert.AreEqual(1, impacts);
            Assert.AreEqual(0, m_Session.Levels.MergeCount);
            Assert.Greater(target.transform.position.y, initial.y);
            Assert.Greater(sim.MeasurePairClearance(0, 1, out _), 0f);
            if (offset != 0f)
                Assert.Less((target.transform.position.x - initial.x) * offset, 0f);
        }

        [Test]
        public void ClearBoardRemovesDepartingImagesEvenWhenPaused()
        {
            GlassBoardTestDriver.SpawnPairAtClearance(m_Board, 2, 0.04f, true, default,
                out MergeElement a, out MergeElement b);
            GlassBoardTestDriver.Step(m_Board);
            Assert.IsTrue(a.IsMerging && b.IsMerging);
            m_Board.SetPaused(true);
            m_Board.ClearBoard();
            Assert.IsTrue(a == null && b == null);
            Assert.AreEqual(0, m_BoardObject.GetComponentsInChildren<MergeElement>(true).Length);
        }

        [Test]
        public void ChainMergeThroughNearbyNeighborProducesT3AndReportsTwice()
        {
            int fusedCount = 0;
            int firstTier = 0, secondTier = 0;
            m_Board.Merged += r =>
            {
                fusedCount++;
                if (fusedCount == 1) firstTier = r.ResultingTier;
                if (fusedCount == 2) secondTier = r.ResultingTier;
            };

            GlassBoardTestDriver.SpawnPairAtClearance(m_Board, 1, 0.04f, true, new GlassVec2(0f, -1f), out MergeElement a1, out MergeElement b1);
            for (int i = 0; i < 20 && m_Board.Simulation.BodyCount > 1; i++)
            {
                GlassBoardTestDriver.Step(m_Board, 1);
            }
            Assert.AreEqual(1, m_Board.Simulation.BodyCount, "T1 pair fuses into a single T2 before adding neighbor");
            Assert.AreEqual(1, m_Session.Levels.MergeCount);

            // Let intermediate T2 reach full Growth so clearance to neighbor stays stable in the fuse band.
            GlassBoardTestDriver.Step(m_Board, 15);
            MergeElement midView = FindOnlyAliveCupView();
            Assert.AreEqual(2, midView.Tier);
            Vector3 midUnity = midView.transform.position;
            GlassVec2 midPhys = m_Board.Mapping.ToPhysics(new GlassVec2(midUnity.x, midUnity.y));

            MergeElement neighbor = m_Board.SpawnElement(2, new Vector2(5f, 5f));
            GlassBoardTestDriver.PlacePairAtClearance(m_Board, midView, neighbor, 0.04f, true);

            for (int i = 0; i < 40 && m_Board.Simulation.BodyCount > 1; i++)
            {
                GlassBoardTestDriver.Step(m_Board, 1);
            }

            Assert.IsTrue(a1 == null && b1 == null, "initial T1 pair consumed");
            Assert.IsFalse(neighbor.IsAlive);
            GlassBoardTestDriver.Step(m_Board, 8);
            Assert.IsTrue(neighbor == null, "initial T2 neighbor also consumed by chain into T3");
            Assert.AreEqual(2, m_Session.Levels.MergeCount);
            Assert.AreEqual(2, fusedCount);
            Assert.AreEqual(2, firstTier);
            Assert.AreEqual(3, secondTier);
            Assert.AreEqual(1, m_Board.Simulation.BodyCount);

            MergeElement finalView = FindOnlyAliveCupView();
            Assert.AreEqual(3, finalView.Tier);
            Assert.IsTrue(finalView.IsAlive);
        }

        [Test]
        public void MaxTierMergeVanishesBothAndReportsVanished()
        {
            int maxTier = TestSessions.DefaultConfig().Merge.MaxTier;
            int mergedEvents = 0;
            MergeReport report = null;
            m_Board.Merged += r =>
            {
                mergedEvents++;
                report = r;
            };

            GlassBoardTestDriver.SpawnPairAtClearance(m_Board, maxTier, 0.04f, true, new GlassVec2(0f, -1f), out MergeElement target, out MergeElement incoming);

            GlassBoardTestDriver.Step(m_Board, 1);

            Assert.IsFalse(incoming.IsAlive || target.IsAlive);
            GlassBoardTestDriver.Step(m_Board, 8);
            Assert.IsTrue(incoming == null && target == null, "both T16 views destroyed");
            Assert.AreEqual(0, m_Board.Simulation.BodyCount, "no kernel body left after T16 vanish");
            Assert.AreEqual(0, m_Board.AliveCount);
            Assert.AreEqual(1, m_Session.Levels.MergeCount, "vanish still reported once as a merge to GameSession");
            Assert.AreEqual(1, mergedEvents);
            Assert.IsNotNull(report);
            Assert.IsTrue(report.Vanished, "GameSession MergeReport.Vanished is true for top-tier merge");
        }

        [Test]
        public void OverlappingSameTierCupsFuseThroughKernelStepWithoutUnityPhysics()
        {
            GlassBoardTestDriver.SpawnPairAtClearance(m_Board, 2, -0.2f, true, new GlassVec2(0f, 0f), out MergeElement a, out MergeElement b);

            Assert.IsFalse(a.Body.simulated, "cup Rigidbody2D is not simulated");
            foreach (Collider2D col in a.GetComponentsInChildren<Collider2D>(true))
            {
                Assert.IsFalse(col.enabled, "cup colliders disabled under GlassSim");
            }

            GlassBoardTestDriver.Step(m_Board, 30);

            Assert.AreEqual(1, m_Session.Levels.MergeCount, "real kernel contact produced one fusion");
            Assert.AreEqual(1, m_Board.Simulation.BodyCount);
            Assert.AreEqual(3, FindOnlyAliveCupView().Tier);
            Assert.IsTrue(a == null && b == null);
        }

        private MergeElement FindOnlyAliveCupView()
        {
            MergeElement found = null;
            foreach (MergeElement view in m_BoardObject.GetComponentsInChildren<MergeElement>(false))
            {
                if (view == null || !view.IsAlive) continue;
                Assert.IsNull(found, "expected exactly one live cup view");
                found = view;
            }
            Assert.IsNotNull(found, "one live cup view present");
            return found;
        }

        [Test]
        public void CupUsesChildColliderCapsuleWithoutCreatingRootCircleCollider()
        {
            var root = new GameObject("CustomCup");
            root.transform.SetParent(m_BoardObject.transform, false);
            root.AddComponent<Rigidbody2D>();
            MergeElement element = root.AddComponent<MergeElement>();

            var visual = new GameObject("Visual");
            visual.transform.SetParent(root.transform, false);
            visual.AddComponent<SpriteRenderer>();

            var colliderChild = new GameObject("Collider");
            colliderChild.transform.SetParent(root.transform, false);
            colliderChild.transform.localPosition = new Vector3(0f, -0.145f, 0f);
            CapsuleCollider2D capsule = colliderChild.AddComponent<CapsuleCollider2D>();
            capsule.direction = CapsuleDirection2D.Horizontal;
            capsule.size = new Vector2(0.36f, 0.15f);

            element.Setup(m_Board, 1, m_Art);
            element.ApplyTier(5, m_Art);

            Assert.AreSame(capsule, element.Capsule, "must use the capsule on the child Collider node");
            Assert.IsNull(root.GetComponent<CircleCollider2D>(), "must not create a CircleCollider2D on the Cup root");
            Assert.IsNull(root.GetComponent<CapsuleCollider2D>(), "must not create a CapsuleCollider2D on the Cup root");
            Assert.AreEqual(new Vector2(0.36f, 0.15f), capsule.size, "authored capsule size stays untouched");
            Assert.AreEqual(CapsuleDirection2D.Horizontal, capsule.direction);
            Assert.Less(Vector3.Distance(colliderChild.transform.localPosition, new Vector3(0f, -0.145f, 0f)), 0.0001f, "authored collider offset stays untouched");
            Assert.AreEqual(5, element.Tier);
            Assert.IsFalse(capsule.enabled, "capsule disabled under GlassSim");
            Assert.IsFalse(element.Body.simulated, "rigidbody not simulated");
        }

        [Test]
        public void SpawnedPrefabCupKeepsChildCapsuleWithoutRootCircle()
        {
            CapsuleCollider2D prefabCapsule = m_Board.CupPrefab.GetComponentInChildren<CapsuleCollider2D>(true);
            Assert.IsNotNull(prefabCapsule);
            MergeElement cup = m_Board.SpawnElement(1, new Vector2(2.7f, 4f));

            Assert.IsNull(cup.GetComponent<CircleCollider2D>(), "no CircleCollider2D on Cup root");
            Assert.IsNotNull(cup.Capsule);
            Assert.AreEqual("Collider", cup.Capsule.gameObject.name);
            Assert.AreEqual(prefabCapsule.size, cup.Capsule.size, "tier 1 matches authored capsule size");
            Assert.Less(Vector3.Distance(cup.Capsule.transform.localPosition, prefabCapsule.transform.localPosition), 0.0001f, "tier 1 matches authored localPosition");
            Assert.Less(Vector2.Distance(cup.Capsule.offset, prefabCapsule.offset), 0.0001f, "tier 1 matches authored offset");
            Assert.IsFalse(cup.Capsule.enabled, "capsule disabled at runtime");
        }

        [Test]
        public void CapsuleAndVisualAnchorToCupRootBottomWithoutDrift()
        {
            CapsuleCollider2D prefabCapsule = m_Board.CupPrefab.GetComponentInChildren<CapsuleCollider2D>(true);
            Vector2 refSize = prefabCapsule.size;
            Vector2 refOffset = prefabCapsule.offset;
            Vector2 refLocalPos = prefabCapsule.transform.localPosition;
            float refColliderBottom = refLocalPos.y + refOffset.y - refSize.y * 0.5f;

            Transform prefabVisual = m_Board.CupPrefab.transform.Find("Visual");
            float refVisualBottom = prefabVisual.localPosition.y
                - prefabVisual.GetComponent<SpriteRenderer>().sprite.pivot.y
                / prefabVisual.GetComponent<SpriteRenderer>().sprite.pixelsPerUnit * prefabVisual.localScale.y;

            MergeElement cup = m_Board.SpawnElement(1, new Vector2(2.7f, 4f));
            Vector3 rootPos = cup.transform.position;
            Vector2 refSprite = GameArt.DesignSize(m_Art.Cup(1));

            foreach (int tier in new[] { 10, 3, 16, 6 })
            {
                cup.ApplyTier(tier, m_Art);
                Vector2 tierSprite = GameArt.DesignSize(m_Art.Cup(tier));
                float scaleX = tierSprite.x / refSprite.x;
                float scaleY = tierSprite.y / refSprite.y;
                Vector2 expectedCapsuleSize = new Vector2(refSize.x * scaleX, refSize.y * scaleY);

                Assert.AreEqual(expectedCapsuleSize.x, cup.Capsule.size.x, 0.0001f, "capsule width scales with sprite width at tier " + tier);
                Assert.AreEqual(expectedCapsuleSize.y, cup.Capsule.size.y, 0.0001f, "capsule height scales with sprite height at tier " + tier);
                float actualColliderBottomLocal = cup.Capsule.transform.localPosition.y + cup.Capsule.offset.y - cup.Capsule.size.y * 0.5f;
                Assert.AreEqual(refColliderBottom, actualColliderBottomLocal, 0.0001f, "collider bottom stays anchored to baseline bottom at tier " + tier);
                Assert.AreEqual(Vector3.one, cup.Capsule.transform.localScale, "collider localScale stays 1");
                Assert.IsNull(cup.GetComponent<CircleCollider2D>());

                Sprite visualSprite = cup.Renderer.sprite;
                float visualBottomLocal = cup.Renderer.transform.localPosition.y
                    - (visualSprite.pivot.y / visualSprite.pixelsPerUnit) * cup.Renderer.transform.localScale.y;
                Assert.AreEqual(refVisualBottom, visualBottomLocal, 0.0001f, "Visual sprite bottom stays on baseline bottom anchor at tier " + tier);
                Assert.Less(Vector3.Distance(cup.transform.position, rootPos), 0.0001f, "Cup root anchor position never moves on ApplyTier at tier " + tier);
            }

            cup.ApplyTier(1, m_Art);
            Assert.Less(Vector2.Distance(cup.Capsule.size, refSize), 0.0001f, "returning to tier 1 restores exact baseline size without compounding");
            Assert.Less(Vector2.Distance(cup.Capsule.offset, refOffset), 0.0001f);
            Assert.Less(Vector3.Distance(cup.Capsule.transform.localPosition, prefabCapsule.transform.localPosition), 0.0001f);
            Assert.Less(Vector3.Distance(cup.Renderer.transform.localPosition, prefabVisual.localPosition), 0.0001f, "tier 1 Visual position matches prefab exactly");
        }

        [Test]
        public void LaunchAreaAllowsBoardAndShooterButRejectsTopHudAndBottomBar()
        {
            var camObject = new GameObject("LaunchAreaCam");
            camObject.transform.SetParent(m_BoardObject.transform, false);
            Camera cam = camObject.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 5.4f;
            cam.transform.position = new Vector3(2.7f, 5.4f, -10f);
            cam.pixelRect = new Rect(0f, 0f, 540f, 1080f);

            m_Board.Initialize(m_Session, cam, m_Art);
            m_Board.Settings.RestrictLaunchArea = true;
            m_Board.Settings.LaunchAreaHorizontalPadding = 0.1f;
            m_Board.Settings.LaunchAreaVerticalPadding = 0.1f;

            Assert.IsTrue(IsLaunchAllowed(m_Board, cam, new Vector2(2.7f, 5.5f)), "middle of table allowed");
            Assert.IsTrue(IsLaunchAllowed(m_Board, cam, BoardSettings.ToWorld(m_Board.Settings.ShooterX, m_Board.Settings.ShooterY)), "shooter spot allowed");

            Assert.IsFalse(IsLaunchAllowed(m_Board, cam, BoardSettings.ToWorld(270f, 191f)), "ChainTray top strip rejected");
            Assert.IsFalse(IsLaunchAllowed(m_Board, cam, BoardSettings.ToWorld(270f, 116f)), "top level bar rejected");
            Assert.IsFalse(IsLaunchAllowed(m_Board, cam, BoardSettings.ToWorld(270f, 950f)), "bottom item bar rejected");
            Assert.IsFalse(IsLaunchAllowed(m_Board, cam, BoardSettings.ToWorld(5f, 550f)), "outside left of table rejected");
            Assert.IsFalse(IsLaunchAllowed(m_Board, cam, BoardSettings.ToWorld(535f, 550f)), "outside right of table rejected");

            m_Board.Settings.RestrictLaunchArea = false;
            Assert.IsTrue(IsLaunchAllowed(m_Board, cam, BoardSettings.ToWorld(270f, 191f)), "toggle off restores full-screen launch");
        }

        private static bool IsLaunchAllowed(BoardController board, Camera cam, Vector2 worldPoint)
        {
            Vector3 screen = cam.WorldToScreenPoint(new Vector3(worldPoint.x, worldPoint.y, 10f));
            return board.IsInLaunchArea(screen);
        }

        [Test]
        public void CupShadowUsesShadowSpriteScalesWithCupAndSortsBelowCups()
        {
            MergeElement cup = m_Board.SpawnElement(1, new Vector2(2.7f, 3f));
            Sprite shadowSprite = m_Art.Get(GameArt.CupShadow);
            Assert.IsNotNull(shadowSprite, "cup_shadow sprite must exist in GameArt");

            Assert.IsNotNull(cup.ShadowRenderer);
            Assert.AreEqual("Shadow", cup.ShadowRenderer.gameObject.name);
            Assert.AreEqual("Visual", cup.Renderer.gameObject.name, "main Renderer must still target Visual, not Shadow");
            Assert.AreEqual(shadowSprite, cup.ShadowRenderer.sprite);
            Assert.IsNull(cup.ShadowRenderer.GetComponent<Collider2D>(), "shadow must not carry a collider");

            Vector3 baseScale = cup.ShadowRenderer.transform.localScale;
            Vector3 baseLocalPos = cup.ShadowRenderer.transform.localPosition;
            Vector2 refSprite = GameArt.DesignSize(m_Art.Cup(1));

            cup.ApplyTier(10, m_Art);
            Vector2 tier10Sprite = GameArt.DesignSize(m_Art.Cup(10));
            float sx = tier10Sprite.x / refSprite.x;
            float sy = tier10Sprite.y / refSprite.y;
            Assert.AreEqual(baseScale.x * sx, cup.ShadowRenderer.transform.localScale.x, 0.0001f, "shadow width scales with cup");
            Assert.AreEqual(baseScale.y * sy, cup.ShadowRenderer.transform.localScale.y, 0.0001f, "shadow height scales with cup");
            Assert.AreEqual(baseLocalPos.y, cup.ShadowRenderer.transform.localPosition.y, 0.0001f, "shadow Y stays anchored on ground line while cup grows upward");
            Assert.AreEqual(m_Art.Cup(10), cup.Renderer.sprite, "Visual shows tier 10 sprite after upgrade");

            cup.transform.position = new Vector3(1f, 5f, 0f);
            m_Board.CupLayers.ApplyNow();
            int orderHighY = cup.ShadowRenderer.sortingOrder;
            cup.transform.position = new Vector3(1f, 3f, 0f);
            m_Board.CupLayers.ApplyNow();
            int orderLowY = cup.ShadowRenderer.sortingOrder;

            Assert.Less(orderHighY, orderLowY, "higher Y shadow draws behind lower Y shadow");
            Assert.GreaterOrEqual(orderLowY, CupLayerManager.MinShadowSortingOrder);
            Assert.LessOrEqual(orderHighY, CupLayerManager.MaxShadowSortingOrder);
            Assert.Less(orderLowY, cup.Renderer.sortingOrder, "shadow always draws below its cup");
        }

        [Test]
        public void SettledCupCrossingBottomDashedLineFailsAfterStableSeconds()
        {
            float lineY = m_Board.FloorWorldY;
            m_Board.Settings.FailStableSeconds = 0.8f;
            m_Board.Settings.MaxSecondsAboveLine = 6f;
            GlassBoardTestDriver.SetCupMetricY(m_Board, m_Board.SpawnElement(1, new Vector2(2.7f, 5f)), lineY - 0.05f, Vector2.zero);

            int failedEvents = 0;
            m_Board.Failed += () => failedEvents++;

            GlassBoardTestDriver.InvokeFailDetection(m_Board, 0.3f);
            Assert.AreEqual(BoardState.Playing, m_Board.State, "not failed before stable duration");
            Assert.AreEqual(0, failedEvents);
            Assert.IsTrue(m_Board.IsWarning, "past line keeps flashing while countdown is running");
            Assert.AreEqual(FailWarningState.Crossing, m_Board.WarningState);

            GlassBoardTestDriver.InvokeFailDetection(m_Board, 0.3f);
            Assert.AreEqual(BoardState.Playing, m_Board.State, "0.6s < 0.8s still playing");

            GlassBoardTestDriver.InvokeFailDetection(m_Board, 0.25f);
            Assert.AreEqual(BoardState.Failed, m_Board.State, "0.85s >= 0.8s stable below dashed line triggers Fail");
            Assert.AreEqual(1, failedEvents);
        }

        [Test]
        public void MovingOrFreshlyLaunchedCupThroughBottomLineDoesNotFailImmediately()
        {
            float lineY = m_Board.FloorWorldY;
            m_Board.Settings.FailStableSeconds = 0.8f;
            m_Board.Settings.MaxSecondsAboveLine = 6f;

            MergeElement moving = m_Board.SpawnElement(1, new Vector2(2.7f, 5f));
            GlassBoardTestDriver.SetCupMetricY(m_Board, moving, lineY - 0.3f, new Vector2(0f, 5f));
            GlassBoardTestDriver.InvokeFailDetection(m_Board, 1.0f);
            Assert.AreEqual(BoardState.Playing, m_Board.State, "fast flying cup below line does not count as stable stack");

            m_Board.RemoveElement(moving);
            MergeElement launched = m_Board.SpawnElement(1, new Vector2(2.7f, 5f));
            GlassBoardTestDriver.SetCupMetricY(m_Board, launched, lineY - 0.2f, Vector2.zero);
            launched.MarkLaunched();
            GlassBoardTestDriver.InvokeFailDetection(m_Board, 0.5f);
            Assert.AreEqual(BoardState.Playing, m_Board.State, "cup just launched through the line has launch grace period");

            m_Board.RemoveElement(launched);
            Assert.AreEqual(0, m_Board.Simulation.BodyCount);
        }

        [Test]
        public void CupApproachingBottomDashedLineTriggersWarningUntilMovedAway()
        {
            float lineY = m_Board.FloorWorldY;
            MergeElement cup = m_Board.SpawnElement(1, new Vector2(2.7f, 5f));
            bool? lastWarning = null;
            m_Board.WarningChanged += v => lastWarning = v;

            GlassBoardTestDriver.SetCupMetricY(m_Board, cup, lineY + 0.2f, Vector2.zero);
            GlassBoardTestDriver.InvokeFailDetection(m_Board, 0.1f);
            Assert.IsFalse(m_Board.IsWarning, "approach warning waits for AlertOnDelay before flashing");
            Assert.AreEqual(FailWarningState.Normal, m_Board.WarningState);

            GlassBoardTestDriver.InvokeFailDetection(m_Board, 0.16f);
            Assert.IsTrue(m_Board.IsWarning, "cup bottom within WarningDistance above line sets warning after AlertOnDelay");
            Assert.AreEqual(FailWarningState.Approaching, m_Board.WarningState);
            Assert.AreEqual(true, lastWarning);
            Assert.AreEqual(BoardState.Playing, m_Board.State, "warning alone does not fail");

            GlassBoardTestDriver.SetCupMetricY(m_Board, cup, lineY + 2.5f, Vector2.zero);
            GlassBoardTestDriver.InvokeFailDetection(m_Board, 0.016f);
            Assert.IsFalse(m_Board.IsWarning, "moving stack back above WarningDistance clears warning");
            Assert.AreEqual(false, lastWarning);
        }

        [Test]
        public void LaunchedOrFlyingCupPassingNearFloorLineDoesNotFlashWarning()
        {
            float lineY = m_Board.FloorWorldY;

            MergeElement launched = m_Board.SpawnElement(1, new Vector2(2.7f, 5f));
            GlassBoardTestDriver.SetCupMetricY(m_Board, launched, lineY + 0.2f, new Vector2(0f, 10f));
            launched.MarkLaunched();
            GlassBoardTestDriver.InvokeFailDetection(m_Board, 0.016f);
            Assert.IsFalse(m_Board.IsWarning, "freshly launched cup in warning band must not trigger warning flash");

            m_Board.RemoveElement(launched);

            MergeElement flying = m_Board.SpawnElement(1, new Vector2(2.7f, 5f));
            GlassBoardTestDriver.SetCupMetricY(m_Board, flying, lineY + 0.2f, new Vector2(0f, 8f));
            GlassBoardTestDriver.InvokeFailDetection(m_Board, 0.016f);
            Assert.IsFalse(m_Board.IsWarning, "fast-moving cup in warning band does not trigger warning until settled");

            GlassBoardTestDriver.SetCupMetricY(m_Board, flying, lineY + 0.2f, Vector2.zero);
            GlassBoardTestDriver.InvokeFailDetection(m_Board, 0.016f);
            Assert.IsFalse(m_Board.IsWarning, "settled cup still respects AlertOnDelay before warning activates");
            GlassBoardTestDriver.InvokeFailDetection(m_Board, m_Board.Settings.AlertOnDelay);
            Assert.IsTrue(m_Board.IsWarning, "same cup once settled in warning band past AlertOnDelay triggers warning");
        }

        [Test]
        public void FailureLineFollowsActualFloorLineNodePosition()
        {
            Transform lineTransform = m_Board.transform.Find("Table/FloorLine");
            Assert.IsNotNull(lineTransform, "FloorLine node exists under Table");
            Assert.Less(Mathf.Abs(m_Board.FloorWorldY - lineTransform.position.y), 0.0001f, "FloorWorldY matches FloorLine node world Y");

            Vector3 moved = lineTransform.position;
            moved.y = 4.5f;
            lineTransform.position = moved;
            Assert.Less(Mathf.Abs(m_Board.FloorWorldY - 4.5f), 0.0001f, "FloorWorldY follows moved FloorLine node");

            m_Board.Settings.FailStableSeconds = 0.8f;
            MergeElement cup = m_Board.SpawnElement(1, new Vector2(2.7f, 5f));
            GlassBoardTestDriver.SetCupMetricY(m_Board, cup, 4.4f, Vector2.zero);
            GlassBoardTestDriver.InvokeFailDetection(m_Board, 0.9f);
            Assert.AreEqual(BoardState.Failed, m_Board.State, "cup below moved FloorLine (4.4 < 4.5) fails");
        }

        [Test]
        public void AimLineUsesLineSpriteWithOriginalLengthAndConfiguredWidth()
        {
            Camera cam = m_BoardObject.GetComponentInChildren<Camera>(true);
            cam.orthographic = true;
            cam.pixelRect = new Rect(0f, 0f, 540f, 1080f);

            Vector2 aboveShooter = m_Board.ShooterPosition + new Vector2(0f, 4f);
            Vector3 screenPoint = cam.WorldToScreenPoint(new Vector3(aboveShooter.x, aboveShooter.y, 10f));
            GlassBoardTestDriver.InvokeUpdateAim(m_Board, screenPoint);

            SpriteRenderer line = m_Board.transform.Find("Table/AimLine").GetComponent<SpriteRenderer>();
            Assert.IsTrue(line.enabled, "AimLine renderer enabled while aiming");
            Assert.AreEqual(GameArt.AimLine, line.sprite.name, "AimLine uses line.png sprite");
            Assert.AreEqual(m_Board.Settings.AimLineWidth, line.bounds.size.x, 0.001f, "rendered line width equals AimLineWidth setting");
            Assert.AreEqual(1f, line.transform.localScale.y, 0.0001f, "localScale.y stays 1 so line keeps original sprite length");
            Assert.AreEqual(line.sprite.bounds.size.y, line.bounds.size.y, 0.001f, "line length equals original sprite length");

            GlassTierDefinition def = GlassTierCatalog.Get(m_Board.ShooterTier);
            float expectedRadius = def.BodyRadius * GlassTuning.Fusion.BodyRadiusBoost * m_Board.Mapping.UnityPerPhysics;
            float lineBottom = line.transform.position.y - line.bounds.size.y * 0.5f;
            Assert.AreEqual(m_Board.ShooterPosition.y + expectedRadius, lineBottom, 0.001f, "line starts at front edge radius from GlassTierCatalog");
        }

        [Test]
        public void ShooterSlidesHorizontallyWithFixedUpwardAimAndLaunchesStraightUpAtKernelSpeed()
        {
            Camera cam = m_BoardObject.GetComponentInChildren<Camera>(true);
            cam.orthographic = true;
            cam.pixelRect = new Rect(0f, 0f, 540f, 1080f);
            m_Board.Settings.AimConvergenceScale = 0f;

            float baseY = m_Board.ShooterPosition.y;
            float targetX = m_Board.ShooterPosition.x + 1.1f;
            Vector2 aboveTarget = new Vector2(targetX, baseY + 2.5f);
            Vector3 screenPoint = cam.WorldToScreenPoint(new Vector3(aboveTarget.x, aboveTarget.y, 10f));

            GlassBoardTestDriver.InvokeUpdateAim(m_Board, screenPoint);

            Assert.AreEqual(targetX, m_Board.ShooterPosition.x, 0.001f, "shooter X follows pointer X");
            Assert.AreEqual(baseY, m_Board.ShooterPosition.y, 0.0001f, "shooter Y stays on the fixed row");

            SpriteRenderer shooterCup = m_Board.transform.Find("Table/ShooterCup").GetComponent<SpriteRenderer>();
            Assert.AreEqual(targetX, shooterCup.transform.position.x, 0.001f, "pending cup sprite follows shooter X");

            SpriteRenderer line = m_Board.transform.Find("Table/AimLine").GetComponent<SpriteRenderer>();
            Assert.AreEqual(targetX, line.transform.position.x, 0.001f, "aim line moves horizontally with shooter");
            Assert.Less(Mathf.Abs(Vector3.Angle(line.transform.up, Vector3.up)), 0.01f, "aim line stays vertical");

            m_Board.Launch();

            MergeElement[] views = m_BoardObject.GetComponentsInChildren<MergeElement>(false);
            Assert.AreEqual(1, views.Length, "launch spawns one cup view");
            MergeElement launched = views[0];
            Assert.IsTrue(m_Board.Simulation.TryGetBody(launched.PhysicsHandle, out GlassBody lb));

            float expectedSpeed = lb.Tier == 1 ? GlassTuning.Launch.Tier1Speed : GlassTuning.Launch.Speed;
            Assert.AreEqual(targetX, m_Board.Mapping.ToUnity(lb.FootCenter).X, 0.001f, "collision center aligned with launch X");
            Assert.AreEqual(targetX, launched.transform.position.x, 0.001f, "view spawns at adjusted X");
            Assert.AreEqual(0f, lb.Velocity.X, 0.0001f, "kernel launch velocity has no horizontal component");
            Assert.AreEqual(expectedSpeed, lb.Velocity.Y, 0.001f, "kernel launch velocity uses GlassTuning.Launch speed for tier " + lb.Tier);
            Assert.IsTrue(lb.InFlight && lb.FromLauncher);
            Assert.IsFalse(launched.Body.simulated, "view rigidbody stays non-simulated");
        }

        [Test]
        public void ShooterHorizontalPositionClampsInsideTrayWallsAndResetsOnClear()
        {
            Camera cam = m_BoardObject.GetComponentInChildren<Camera>(true);
            cam.orthographic = true;
            cam.pixelRect = new Rect(0f, 0f, 540f, 1080f);

            float minWallX = BoardSettings.ToWorldX(m_Board.Settings.TrayLeft);
            float maxWallX = BoardSettings.ToWorldX(m_Board.Settings.TrayRight);
            float baseY = m_Board.ShooterPosition.y;

            Vector3 farLeft = cam.WorldToScreenPoint(new Vector3(minWallX - 2f, baseY, 10f));
            GlassBoardTestDriver.InvokeUpdateAim(m_Board, farLeft);
            Assert.GreaterOrEqual(m_Board.ShooterPosition.x, minWallX, "shooter cannot cross left wall");
            Assert.AreEqual(baseY, m_Board.ShooterPosition.y, 0.0001f);

            Vector3 farRight = cam.WorldToScreenPoint(new Vector3(maxWallX + 2f, baseY, 10f));
            GlassBoardTestDriver.InvokeUpdateAim(m_Board, farRight);
            Assert.LessOrEqual(m_Board.ShooterPosition.x, maxWallX, "shooter cannot cross right wall");
            Assert.Less(m_Board.ShooterPosition.x, maxWallX, "shooter keeps half cup width inside right wall");

            m_Board.ClearBoard();
            Assert.AreEqual(BoardSettings.ToWorldX(m_Board.Settings.ShooterX), m_Board.ShooterPosition.x, 0.001f, "ClearBoard resets shooter X to default");
        }
    }
}
