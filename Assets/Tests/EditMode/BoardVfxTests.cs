using System.Reflection;
using JuiceZuneloCash.Core.Items;
using JuiceZuneloCash.Runtime.Art;
using JuiceZuneloCash.Runtime.Board;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace JuiceZuneloCash.Tests
{
    public class BoardVfxTests
    {
        private const string VfxFolder = "Assets/JuiceZuneloCash/ABResources/Board/VFX/";
        private GameObject _boardObject;
        private BoardController _board;
        private BoardVfxController _vfx;
        private GameArt _art;

        [SetUp]
        public void SetUp()
        {
            string[] guids = AssetDatabase.FindAssets("t:GameArt");
            _art = AssetDatabase.LoadAssetAtPath<GameArt>(AssetDatabase.GUIDToAssetPath(guids[0]));
            _boardObject = new GameObject("BoardVfxTestHost");
            _board = _boardObject.AddComponent<BoardController>();
            _board.CupPrefab = AssetDatabase.LoadAssetAtPath<MergeElement>(
                "Assets/JuiceZuneloCash/ABResources/Board/Cup.prefab");
            _board.Settings.MergeOnlyAtCell = false;
            Camera camera = new GameObject("Camera").AddComponent<Camera>();
            camera.transform.SetParent(_boardObject.transform, false);
            _board.Initialize(TestSessions.Create(), camera, _art);

            _vfx = _board.gameObject.AddComponent<BoardVfxController>();
            _vfx.Configure(
                AssetDatabase.LoadAssetAtPath<BoardVfxEffect>(VfxFolder + "HammerHit.prefab"),
                AssetDatabase.LoadAssetAtPath<BoardVfxEffect>(VfxFolder + "BombDust.prefab"),
                AssetDatabase.LoadAssetAtPath<BoardVfxEffect>(VfxFolder + "BombFuseGlow.prefab"));
            typeof(BoardController).GetField("_vfx", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(_board, _vfx);
        }

        [TearDown]
        public void TearDown()
        {
            if (_boardObject != null) Object.DestroyImmediate(_boardObject);
            Physics2D.simulationMode = SimulationMode2D.FixedUpdate;
        }

        [Test]
        public void GeneratedPrefabsUseExpectedSystemsTexturesAndBoardWiring()
        {
            AssertVfxPrefab("HammerHit.prefab", 4);
            AssertVfxPrefab("BombDust.prefab", 2);
            AssertVfxPrefab("BombFuseGlow.prefab", 2);

            BoardController board = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/JuiceZuneloCash/ABResources/Board/Board.prefab").GetComponent<BoardController>();
            GameObject gameBoot = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/JuiceZuneloCash/ABResources/UI/GameBoot.prefab");
            Assert.IsNotNull(board.Vfx);
            Assert.IsNotNull(board.Vfx.HammerHitPrefab);
            Assert.IsNotNull(board.Vfx.BombDustPrefab);
            Assert.IsNotNull(board.Vfx.FuseGlowPrefab);
            BoardController nested = gameBoot.GetComponentInChildren<BoardController>(true);
            Assert.IsNotNull(nested.Vfx);
            Assert.IsNotNull(nested.Vfx.FuseGlowPrefab);
        }

        [Test]
        public void HammerPlaysOnceAtCupAndReturnsInstanceToPool()
        {
            Vector2 position = new Vector2(2.4f, 5.3f);
            MergeElement cup = _board.SpawnElement(6, position);
            Vector2 actualPosition = cup.transform.position;

            Assert.IsTrue(_board.ApplyTargetedItem(cup, ItemType.Hammer));
            Assert.IsTrue(cup == null);
            Assert.AreEqual(1, _vfx.ActiveEffectCount);
            BoardVfxEffect first = FindActive("HammerHit(Clone)");
            Assert.IsNotNull(first);
            Assert.IsTrue(first.IsPlaying);
            Assert.AreEqual(actualPosition.x, first.transform.position.x, 0.001f);
            Assert.AreEqual(actualPosition.y, first.transform.position.y, 0.001f);
            Assert.AreEqual(0, CountAliveEffects("BombDust(Clone)"));

            ExpireAll();
            Assert.AreEqual(0, _vfx.ActiveEffectCount);
            Assert.AreEqual(1, _vfx.PooledEffectCount);

            MergeElement secondCup = _board.SpawnElement(2, position + Vector2.one);
            _board.ApplyTargetedItem(secondCup, ItemType.Hammer);
            Assert.AreEqual(1, _vfx.ActiveEffectCount);
            Assert.AreEqual(0, _vfx.PooledEffectCount);
        }

        [Test]
        public void BombPlaysOneDustCloudAndOneHitPerRemovedCup()
        {
            Vector2 center = new Vector2(2.5f, 5f);
            MergeElement innerA = _board.SpawnElement(2, center);
            Vector2 positionA = innerA.transform.position;
            MergeElement innerB = _board.SpawnElement(4, center + Vector2.up * 0.3f);
            Vector2 positionB = innerB.transform.position;
            MergeElement far = _board.SpawnElement(1, center + Vector2.right * 3f);
            Physics2D.SyncTransforms();

            _board.Explode(center, _board.Settings.BombExplosionRadius);

            Assert.IsTrue(innerA == null);
            Assert.IsTrue(innerB == null);
            Assert.IsNotNull(far.gameObject);
            Assert.AreEqual(3, _vfx.ActiveEffectCount);
            Assert.AreEqual(1, CountAliveEffects("BombDust(Clone)"));
            Assert.AreEqual(2, CountAliveEffects("HammerHit(Clone)"));
            Assert.IsTrue(HasActiveAt(positionA, "HammerHit(Clone)"));
            Assert.IsTrue(HasActiveAt(positionB, "HammerHit(Clone)"));
            Assert.IsTrue(HasActiveAt(center, "BombDust(Clone)"));
        }

        [Test]
        public void FuseGlowFollowsBombAndSurvivesToRecycleAfterExplosionOrDestroy()
        {
            BombBehaviour bomb = CreateBomb(new Vector2(2f, 5f));
            BoardVfxEffect glow = bomb.FuseGlow;
            Assert.IsNotNull(glow);
            Assert.AreEqual(_vfx.transform, glow.transform.parent);

            bomb.Body.position = new Vector2(3f, 5.5f);
            bomb.transform.position = bomb.Body.position;
            Physics2D.SyncTransforms();
            Assert.Less(Mathf.Abs(bomb.transform.position.y - glow.transform.position.y), 0.6f);

            bomb.Explode();
            Assert.IsFalse(glow == null, "fuse glow is detached before the bomb object is destroyed");
            Assert.IsFalse(glow.IsPlaying);
            Assert.AreEqual(_vfx.transform, glow.transform.parent);

            BombBehaviour second = CreateBomb(new Vector2(3f, 4f));
            BoardVfxEffect secondGlow = second.FuseGlow;
            Object.DestroyImmediate(second.gameObject);
            _vfx.Tick();
            Assert.IsFalse(secondGlow == null);
            Assert.IsFalse(secondGlow.IsPlaying);

            ExpireAll();
            Assert.AreEqual(0, _vfx.ActiveEffectCount);
            Assert.AreEqual(3, _vfx.PooledEffectCount);
            BombBehaviour third = CreateBomb(new Vector2(3.5f, 4.5f));
            Assert.IsTrue(third.FuseGlow == glow || third.FuseGlow == secondGlow, "fuse glow reuses a pooled instance");
        }

        [Test]
        public void MissingVfxReferencesDoNotBlockHammerOrBombGameplay()
        {
            typeof(BoardController).GetField("_vfx", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(_board, null);
            MergeElement hammerTarget = _board.SpawnElement(3, new Vector2(2f, 5f));
            MergeElement blastTarget = _board.SpawnElement(3, new Vector2(3f, 5f));

            Assert.IsTrue(_board.ApplyTargetedItem(hammerTarget, ItemType.Hammer));
            _board.Explode(blastTarget.transform.position, _board.Settings.BombExplosionRadius);
            Assert.IsTrue(blastTarget == null);
        }

        private BombBehaviour CreateBomb(Vector2 position)
        {
            var gameObject = new GameObject("ManualVfxBomb");
            gameObject.AddComponent<Rigidbody2D>();
            gameObject.AddComponent<CircleCollider2D>();
            gameObject.transform.position = position;
            BombBehaviour bomb = gameObject.AddComponent<BombBehaviour>();
            bomb.Setup(_board, _art, _board.PhysicsMaterial);
            return bomb;
        }

        private static void AssertVfxPrefab(string fileName, int systemCount)
        {
            BoardVfxEffect prefab = AssetDatabase.LoadAssetAtPath<BoardVfxEffect>(VfxFolder + fileName);
            Assert.IsNotNull(prefab, fileName);
            Assert.AreEqual(systemCount, prefab.SystemCount, fileName);
            foreach (ParticleSystemRenderer renderer in prefab.GetComponentsInChildren<ParticleSystemRenderer>(true))
            {
                Material material = renderer.sharedMaterial;
                Assert.IsNotNull(material);
                Assert.AreEqual("Universal Render Pipeline/Particles/Unlit", material.shader.name);
                Assert.IsNotNull(material.GetTexture("_BaseMap"));
                Assert.AreEqual((float)BlendMode.SrcAlpha, material.GetFloat("_SrcBlend"), 0.001f);
                ParticleSystem.TextureSheetAnimationModule sheet = renderer.GetComponent<ParticleSystem>().textureSheetAnimation;
                if (sheet.enabled)
                {
                    Assert.AreEqual(ParticleSystemAnimationMode.Grid, sheet.mode);
                }
            }
        }

        private BoardVfxEffect FindActive(string objectName)
        {
            foreach (BoardVfxEffect effect in _vfx.GetComponentsInChildren<BoardVfxEffect>(false))
            {
                if (effect.name == objectName) return effect;
            }

            return null;
        }

        private int CountAliveEffects(string objectName)
        {
            int count = 0;
            foreach (BoardVfxEffect effect in _vfx.GetComponentsInChildren<BoardVfxEffect>(false))
            {
                if (effect.name == objectName) count++;
            }

            return count;
        }

        private bool HasActiveAt(Vector2 position, string objectName)
        {
            foreach (BoardVfxEffect effect in _vfx.GetComponentsInChildren<BoardVfxEffect>(false))
            {
                if (effect.name == objectName && Vector2.Distance(effect.transform.position, position) < 0.05f)
                {
                    return true;
                }
            }

            return false;
        }

        private void ExpireAll()
        {
            FieldInfo releaseAt = typeof(BoardVfxEffect).GetField(
                "_releaseAt", BindingFlags.Instance | BindingFlags.NonPublic);
            foreach (BoardVfxEffect effect in _vfx.GetComponentsInChildren<BoardVfxEffect>(false))
            {
                releaseAt.SetValue(effect, Time.time - 1f);
            }

            _vfx.Tick();
        }
    }
}
