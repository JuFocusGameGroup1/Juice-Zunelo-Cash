using System.Reflection;
using JuiceZuneloCash.Runtime.Art;
using JuiceZuneloCash.Runtime.Board;
using NUnit.Framework;
using UnityEngine;

namespace JuiceZuneloCash.Tests
{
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
            m_Board.Settings.MergeOnlyAtCell = false;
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
        public void HitCupAbsorbsLaunchedCupAndLevelsUpInPlace()
        {
            MergeElement target = m_Board.SpawnElement(2, new Vector2(1f, 2f));
            MergeElement incoming = m_Board.SpawnElement(2, new Vector2(1f, 2.3f));
            incoming.MarkLaunched();

            // NotifyCupTouch without a Cell wall nearby: merges anywhere by default.
            m_Board.NotifyCupTouch(incoming, target);
            RunMergeQueue();

            Assert.IsTrue(incoming == null, "incoming cup is consumed by the hit cup");
            Assert.IsNotNull(target, "hit cup itself survives the merge");
            Assert.AreEqual(3, target.Tier);
            Assert.IsTrue(target.IsAlive, "upgraded target cup must stay alive and able to merge again");
            Assert.IsFalse(target.IsMerging);
            Assert.Less(Vector3.Distance(target.transform.position, new Vector3(1f, 2f, 0f)), 0.001f, "result stays at the hit cup position");
            Assert.AreEqual(1, m_Session.Levels.MergeCount);
        }

        [Test]
        public void ChainedMergeLevelsUpNextTouchingNeighbor()
        {
            MergeElement firstHit = m_Board.SpawnElement(1, new Vector2(0f, 0f));
            MergeElement neighbor = m_Board.SpawnElement(2, new Vector2(0.35f, 0f));
            MergeElement incoming = m_Board.SpawnElement(1, new Vector2(0f, 0.2f));
            incoming.MarkLaunched();

            m_Board.RequestMerge(incoming, firstHit);
            RunMergeQueue();

            Assert.IsTrue(incoming == null);
            Assert.IsTrue(firstHit == null, "upgraded result chain-merges into the touching Tier 2 neighbor");
            Assert.IsNotNull(neighbor);
            Assert.AreEqual(3, neighbor.Tier);
            Assert.IsTrue(neighbor.IsAlive);
            Assert.Less(Vector3.Distance(neighbor.transform.position, new Vector3(0.35f, 0f, 0f)), 0.001f);
            Assert.AreEqual(2, m_Session.Levels.MergeCount);
        }

        [Test]
        public void MaxTierMergeDestroysBothCups()
        {
            int maxTier = TestSessions.DefaultConfig().Merge.MaxTier;
            MergeElement target = m_Board.SpawnElement(maxTier, new Vector2(0.5f, 0.5f));
            MergeElement incoming = m_Board.SpawnElement(maxTier, new Vector2(0.5f, 0.8f));
            incoming.MarkLaunched();

            m_Board.RequestMerge(target, incoming);
            RunMergeQueue();

            Assert.IsTrue(incoming == null);
            Assert.IsTrue(target == null);
            Assert.AreEqual(1, m_Session.Levels.MergeCount);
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
        }

        [Test]
        public void SpawnedPrefabCupKeepsChildCapsuleWithoutRootCircle()
        {
            CapsuleCollider2D prefabCapsule = m_Board.CupPrefab.GetComponentInChildren<CapsuleCollider2D>(true);
            Assert.IsNotNull(prefabCapsule);
            MergeElement cup = m_Board.SpawnElement(1, new Vector2(1f, 2f));

            Assert.IsNull(cup.GetComponent<CircleCollider2D>(), "no CircleCollider2D on Cup root");
            Assert.IsNotNull(cup.Capsule);
            Assert.AreEqual("Collider", cup.Capsule.gameObject.name);
            Assert.AreEqual(prefabCapsule.size, cup.Capsule.size, "tier 1 matches authored capsule size");
            Assert.Less(Vector3.Distance(cup.Capsule.transform.localPosition, prefabCapsule.transform.localPosition), 0.0001f, "tier 1 matches authored localPosition");
            Assert.Less(Vector2.Distance(cup.Capsule.offset, prefabCapsule.offset), 0.0001f, "tier 1 matches authored offset");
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

            MergeElement cup = m_Board.SpawnElement(1, new Vector2(0f, 0f));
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
        public void ChildCapsuleCollisionCallbackMergesOnParentMergeElement()
        {
            MergeElement target = m_Board.SpawnElement(2, new Vector2(1f, 2f));
            MergeElement incoming = m_Board.SpawnElement(2, new Vector2(1f, 3.2f));
            incoming.MarkLaunched();

            var collision = (Collision2D)System.Activator.CreateInstance(typeof(Collision2D), true);
            typeof(Collision2D).GetField("m_Collider", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(collision, incoming.Capsule.GetInstanceID());

            MethodInfo onCollision = typeof(MergeElement).GetMethod("OnCollisionEnter2D", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(onCollision);
            onCollision.Invoke(target, new object[] { collision });
            RunMergeQueue();

            Assert.AreEqual(1, m_Session.Levels.MergeCount, "collision reported on child Collider capsule must reach parent MergeElement");
            Assert.IsTrue(incoming == null);
            Assert.IsTrue(target != null);
            Assert.AreEqual(3, target.Tier);
        }

        [Test]
        public void LaunchAreaAllowsBoardAndShooterButRejectsTopHudAndBottomBar()
        {
            // Reuse board's camera via Initialize, place orthographic camera so screen <-> world is deterministic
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
            MergeElement cup = m_Board.SpawnElement(1, new Vector2(1f, 3f));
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
            PlaceCupWithBottomAt(m_Board.SpawnElement(1, new Vector2(2.7f, 5f)), lineY - 0.05f, Vector2.zero);

            int failedEvents = 0;
            m_Board.Failed += () => failedEvents++;

            InvokeFailDetection(0.3f);
            Assert.AreEqual(BoardState.Playing, m_Board.State, "not failed before stable duration");
            Assert.AreEqual(0, failedEvents);
            Assert.IsTrue(m_Board.IsWarning, "past line keeps flashing while countdown is running");
            Assert.AreEqual(FailWarningState.Crossing, m_Board.WarningState, "past line is in crossing countdown state");

            InvokeFailDetection(0.3f);
            Assert.AreEqual(BoardState.Playing, m_Board.State, "0.6s < 0.8s still playing");

            InvokeFailDetection(0.25f);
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
            PlaceCupWithBottomAt(moving, lineY - 0.3f, new Vector2(0f, 5f));
            InvokeFailDetection(1.0f);
            Assert.AreEqual(BoardState.Playing, m_Board.State, "fast flying cup below line does not count as stable stack");

            Object.DestroyImmediate(moving.gameObject);
            MergeElement launched = m_Board.SpawnElement(1, new Vector2(2.7f, 5f));
            PlaceCupWithBottomAt(launched, lineY - 0.2f, Vector2.zero);
            launched.MarkLaunched();
            InvokeFailDetection(0.5f);
            Assert.AreEqual(BoardState.Playing, m_Board.State, "cup just launched through the line has launch grace period");

            // Remove below-line cups so state stays clean
            Object.DestroyImmediate(launched.gameObject);
        }

        [Test]
        public void CupApproachingBottomDashedLineTriggersWarningUntilMovedAway()
        {
            float lineY = m_Board.FloorWorldY;
            MergeElement cup = m_Board.SpawnElement(1, new Vector2(2.7f, 5f));
            bool? lastWarning = null;
            m_Board.WarningChanged += v => lastWarning = v;

            PlaceCupWithBottomAt(cup, lineY + 0.2f, Vector2.zero);
            InvokeFailDetection(0.1f);
            Assert.IsFalse(m_Board.IsWarning, "approach warning waits for AlertOnDelay before flashing");
            Assert.AreEqual(FailWarningState.Normal, m_Board.WarningState);

            InvokeFailDetection(0.16f);
            Assert.IsTrue(m_Board.IsWarning, "cup bottom within WarningDistance above line sets warning after AlertOnDelay");
            Assert.AreEqual(FailWarningState.Approaching, m_Board.WarningState);
            Assert.AreEqual(true, lastWarning);
            Assert.AreEqual(BoardState.Playing, m_Board.State, "warning alone does not fail");

            PlaceCupWithBottomAt(cup, lineY + 2.5f, Vector2.zero);
            InvokeFailDetection(0.016f);
            Assert.IsFalse(m_Board.IsWarning, "moving stack back above WarningDistance clears warning");
            Assert.AreEqual(false, lastWarning);
        }

        [Test]
        public void LaunchedOrFlyingCupPassingNearFloorLineDoesNotFlashWarning()
        {
            float lineY = m_Board.FloorWorldY;

            // Freshly launched cup right inside the warning band with upward flight speed
            MergeElement launched = m_Board.SpawnElement(1, new Vector2(2.7f, 5f));
            PlaceCupWithBottomAt(launched, lineY + 0.2f, new Vector2(0f, 10f));
            launched.MarkLaunched();
            InvokeFailDetection(0.016f);
            Assert.IsFalse(m_Board.IsWarning, "freshly launched cup in warning band must not trigger warning flash");

            Object.DestroyImmediate(launched.gameObject);

            // Fast-flying cup (not freshly launched, still moving fast) in warning band also ignored until settled
            MergeElement flying = m_Board.SpawnElement(1, new Vector2(2.7f, 5f));
            PlaceCupWithBottomAt(flying, lineY + 0.2f, new Vector2(0f, 8f));
            InvokeFailDetection(0.016f);
            Assert.IsFalse(m_Board.IsWarning, "fast-moving cup in warning band does not trigger warning until settled");

            // Once it settles right there for AlertOnDelay, it counts as part of the stack and warning activates
            PlaceCupWithBottomAt(flying, lineY + 0.2f, Vector2.zero);
            InvokeFailDetection(0.016f);
            Assert.IsFalse(m_Board.IsWarning, "settled cup still respects AlertOnDelay before warning activates");
            InvokeFailDetection(m_Board.Settings.AlertOnDelay);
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
            PlaceCupWithBottomAt(cup, 4.4f, Vector2.zero);
            InvokeFailDetection(0.9f);
            Assert.AreEqual(BoardState.Failed, m_Board.State, "cup below moved FloorLine (4.4 < 4.5) fails even though above legacy TrayBottom (3.19)");
        }

        private static void PlaceCupWithBottomAt(MergeElement cup, float bottomY, Vector2 velocity)
        {
            Physics2D.SyncTransforms();
            float belowRoot = cup.transform.position.y - cup.Bottom;
            Vector2 rootPos = new Vector2(2.7f, bottomY + belowRoot);
            cup.transform.position = rootPos;
            cup.Body.position = rootPos;
            cup.Body.velocity = velocity;
            Physics2D.SyncTransforms();
        }

        private void InvokeFailDetection(float deltaTime)
        {
            MethodInfo method = typeof(BoardController).GetMethod("UpdateFailDetection", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(method);
            method.Invoke(m_Board, new object[] { deltaTime });
        }

        [Test]
        public void AimLineUsesLineSpriteWithOriginalLengthAndConfiguredWidth()
        {
            Camera cam = m_BoardObject.GetComponentInChildren<Camera>(true);
            cam.orthographic = true;
            cam.pixelRect = new Rect(0f, 0f, 540f, 1080f);

            MergeElement obstacle = m_Board.SpawnElement(1, m_Board.ShooterPosition + new Vector2(0f, 1.5f));
            obstacle.Body.position = m_Board.ShooterPosition + new Vector2(0f, 1.5f);
            Physics2D.SyncTransforms();

            Vector2 aboveShooter = m_Board.ShooterPosition + new Vector2(0f, 4f);
            Vector3 screenPoint = cam.WorldToScreenPoint(new Vector3(aboveShooter.x, aboveShooter.y, 10f));
            MethodInfo updateAim = typeof(BoardController).GetMethod("UpdateAim", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(updateAim);
            updateAim.Invoke(m_Board, new object[] { screenPoint });

            SpriteRenderer line = m_Board.transform.Find("Table/AimLine").GetComponent<SpriteRenderer>();
            Assert.IsTrue(line.enabled, "AimLine renderer enabled while aiming");
            Assert.AreEqual(GameArt.AimLine, line.sprite.name, "AimLine uses line.png sprite");
            Assert.AreEqual(m_Board.Settings.AimLineWidth, line.bounds.size.x, 0.001f, "rendered line width equals AimLineWidth setting");
            Assert.AreEqual(1f, line.transform.localScale.y, 0.0001f, "localScale.y stays 1 so line keeps original sprite length");
            Assert.AreEqual(line.sprite.bounds.size.y, line.bounds.size.y, 0.001f, "line length equals original sprite length (3.325)");

            float radius = m_Board.CupPrefab.GetComponentInChildren<CapsuleCollider2D>(true).size.x * 0.5f;
            float lineBottom = line.transform.position.y - line.bounds.size.y * 0.5f;
            Assert.AreEqual(m_Board.ShooterPosition.y + radius, lineBottom, 0.001f, "line starts at front edge of shooter cup");
        }

        private void RunMergeQueue()
        {
            MethodInfo method = typeof(BoardController).GetMethod("ProcessMergeQueue", BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(method);
            method.Invoke(m_Board, null);
        }
    }
}
