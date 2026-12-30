using JuiceZuneloCash.Core.GlassSim;
using JuiceZuneloCash.Runtime.Art;
using System.Reflection;
using JuiceZuneloCash.Runtime.Board;
using JuiceZuneloCash.Runtime.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace JuiceZuneloCash.Tests
{
    [TestFixture]
    public class GlassPhysicsDebugTests
    {
        private GameObject _boardObject;
        private BoardController _board;

        [SetUp]
        public void SetUp()
        {
            string[] artGuids = AssetDatabase.FindAssets("t:GameArt");
            GameArt art = AssetDatabase.LoadAssetAtPath<GameArt>(AssetDatabase.GUIDToAssetPath(artGuids[0]));
            _boardObject = new GameObject("PhysicsDebugTestHost");
            _board = _boardObject.AddComponent<BoardController>();
            _board.CupPrefab = AssetDatabase.LoadAssetAtPath<MergeElement>(
                "Assets/JuiceZuneloCash/ABResources/Board/Cup.prefab");
            var cameraObject = new GameObject("Camera");
            cameraObject.transform.SetParent(_boardObject.transform, false);
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 5.4f;
            _board.Initialize(TestSessions.Create(), camera, art);
        }

        [TearDown]
        public void TearDown()
        {
            if (_boardObject != null) Object.DestroyImmediate(_boardObject);
        }

        [Test]
        public void PhysicsDebugShapesRenderMeshInPairFootprintAndDisableCleanly()
        {
            _board.Settings.UseCapsuleCollision = false;
            GlassBoardTestDriver.SpawnPairAtClearance(_board, 4, 0.2f, true, new GlassVec2(2.7f, 4.5f), out MergeElement a, out MergeElement b);
            _board.SpawnElement(1, new Vector2(1.6f, 5.6f));
            Assert.AreEqual(GlassCollisionMode.PairFootprint, _board.Simulation.CollisionMode);

            GlassPhysicsDebugDrawer dbg = _board.PhysicsDebug;
            Assert.IsNotNull(dbg);
            dbg.ShowShapes = true;
            dbg.ShowContacts = false;
            dbg.ShowPairEllipses = false;
            dbg.RenderFrame();

            Assert.IsTrue(dbg.IsActiveAndEnabledRenderer, "renderer enabled when ShowShapes on");
            Assert.Greater(dbg.LastSegmentCount, 50, "boundary quad + ellipses exceed 50 segments");
            MeshFilter filter = dbg.GetComponentInChildren<MeshFilter>();
            Assert.IsNotNull(filter);
            Assert.IsNotNull(filter.sharedMesh);
            Assert.Greater(filter.sharedMesh.vertexCount, 0);
            MeshRenderer renderer = filter.GetComponent<MeshRenderer>();
            Assert.AreEqual(30000, renderer.sortingOrder, "debug mesh sorts above sprites and particles");
            Assert.IsNotNull(renderer.sharedMaterial);

            int segmentsWithoutPairs = dbg.LastSegmentCount;
            dbg.ShowPairEllipses = true;
            dbg.RenderFrame();
            Assert.Greater(dbg.LastSegmentCount, segmentsWithoutPairs, "ShowPairEllipses adds real pair ellipse segments");

            dbg.ShowShapes = false;
            dbg.ShowPairEllipses = false;
            dbg.RenderFrame();
            Assert.IsFalse(dbg.IsActiveAndEnabledRenderer, "renderer disabled when all debug toggles off");
            Assert.AreEqual(0, dbg.LastSegmentCount);
        }

        [Test]
        public void PhysicsDebugSupportsCapsuleModeAndContactsOverlay()
        {
            GlassBoardTestDriver.SpawnPairAtClearance(_board, 2, -0.05f, true, new GlassVec2(2.7f, 4.5f), out MergeElement a, out MergeElement b);
            _board.Simulation.TryGetSlot(a.PhysicsHandle, out int sa);
            _board.Simulation.TryGetSlot(b.PhysicsHandle, out int sb);
            _board.Simulation.GetBodyRef(sa).NoFuse = true;
            _board.Simulation.GetBodyRef(sb).NoFuse = true;

            GlassPhysicsDebugDrawer dbg = _board.PhysicsDebug;
            dbg.ShowShapes = true;
            dbg.ShowContacts = false;
            GlassBoardTestDriver.StepOnce(_board, 1);
            dbg.RenderFrame();
            int shapeOnlySegments = dbg.LastSegmentCount;

            dbg.ShowContacts = true;
            dbg.RenderFrame();
            Assert.Greater(dbg.LastSegmentCount, shapeOnlySegments, "contact links/normals add segments when touching");

            _board.Settings.UseCapsuleCollision = true;
            _board.SpawnElement(3, new Vector2(2.7f, 5.8f));
            Assert.AreEqual(GlassCollisionMode.Capsule, _board.Simulation.CollisionMode);
            dbg.RenderFrame();
            Assert.IsTrue(dbg.IsActiveAndEnabledRenderer);
            Assert.Greater(dbg.LastSegmentCount, 50, "capsule outlines produce mesh segments");

            _board.Settings.UseCapsuleCollision = false;
            _board.SpawnElement(1, new Vector2(2.7f, 6.5f));
            Assert.AreEqual(GlassCollisionMode.PairFootprint, _board.Simulation.CollisionMode);
            dbg.RenderFrame();
            Assert.IsTrue(dbg.IsActiveAndEnabledRenderer);
        }

        [Test]
        public void DebugPanelPhysicsButtonsBuildIdempotentlyWithoutDiskPrefabChange()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/JuiceZuneloCash/ABResources/UI/DebugPanel.prefab");
            Assert.IsNotNull(prefab);

            GameObject instance = Object.Instantiate(prefab);
            try
            {
                var panel = instance.GetComponent<DebugPanel>();
                Assert.IsNotNull(panel);
                panel.CollectReferences();

                MethodInfo ensureMethod = typeof(DebugPanel).GetMethod(
                    "EnsurePhysicsDebugButtons", BindingFlags.Instance | BindingFlags.NonPublic);
                MethodInfo refreshMethod = typeof(DebugPanel).GetMethod(
                    "RefreshPhysicsDebugButtons", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.IsNotNull(ensureMethod);
                Assert.IsNotNull(refreshMethod);

                ensureMethod.Invoke(panel, null);
                ensureMethod.Invoke(panel, null);

                Transform t1 = instance.transform.Find("Panel/PhysicsShapesButton");
                Transform t2 = instance.transform.Find("Panel/PhysicsContactsButton");
                Assert.IsNotNull(t1, "PhysicsShapesButton cloned under Panel");
                Assert.IsNotNull(t2, "PhysicsContactsButton cloned under Panel");
                int shapesCount = 0;
                foreach (Transform child in t1.parent)
                {
                    if (child.name == "PhysicsShapesButton") shapesCount++;
                }
                Assert.AreEqual(1, shapesCount, "no duplicate shapes buttons under Panel");

                RectTransform r1 = t1.GetComponent<RectTransform>();
                Assert.AreEqual(24f, r1.anchoredPosition.x, 0.01f);
                Assert.AreEqual(-104f, r1.anchoredPosition.y, 0.01f);
                Assert.AreEqual(new Vector2(312f, 46f), r1.sizeDelta);

                RectTransform groupRect = instance.transform.Find("Panel/Buttons") as RectTransform;
                Assert.IsNotNull(groupRect);
                Assert.AreEqual(-170f, groupRect.anchoredPosition.y, 0.1f, "Buttons group shifted once by 58 + 112");

                RectTransform panelRect = instance.transform.Find("Panel") as RectTransform;
                Assert.IsNotNull(panelRect);
                float heightAfter = panelRect.sizeDelta.y;
                Assert.Greater(heightAfter, 650f);
                ensureMethod.Invoke(panel, null);
                Assert.AreEqual(heightAfter, panelRect.sizeDelta.y, 0.01f, "panel height does not grow on repeated ensure");

                refreshMethod.Invoke(panel, null);
                Text shapesLabel = t1.GetComponentInChildren<Text>(true);
                Assert.AreEqual("Phys Shapes: OFF", shapesLabel.text);

                // Original prefab asset itself must not gain runtime-only buttons on disk.
                Assert.IsNull(prefab.transform.Find("Panel/PhysicsShapesButton"));
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }
    }
}
