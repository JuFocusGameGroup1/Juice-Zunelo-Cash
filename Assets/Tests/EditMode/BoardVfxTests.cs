using System.Reflection;
using JuiceZuneloCash.Core.GlassSim;
using JuiceZuneloCash.Core.Items;
using JuiceZuneloCash.Runtime.Art;
using JuiceZuneloCash.Runtime.Board;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace JuiceZuneloCash.Tests
{
    [TestFixture]
    public class BoardVfxTests
    {
        private const string VfxFolder = "Assets/JuiceZuneloCash/ABResources/Board/VFX/";
        private GameObject _boardObject;
        private BoardController _board;
        private BoardVfxController _vfx;
        private GameArt _art;
        private Core.Session.GameSession _session;

        [SetUp]
        public void SetUp()
        {
            _session = TestSessions.Create();
            string[] guids = AssetDatabase.FindAssets("t:GameArt");
            _art = AssetDatabase.LoadAssetAtPath<GameArt>(AssetDatabase.GUIDToAssetPath(guids[0]));
            _boardObject = new GameObject("BoardVfxTestHost");
            _board = _boardObject.AddComponent<BoardController>();
            _board.CupPrefab = AssetDatabase.LoadAssetAtPath<MergeElement>(
                "Assets/JuiceZuneloCash/ABResources/Board/Cup.prefab");
            Camera camera = new GameObject("Camera").AddComponent<Camera>();
            camera.transform.SetParent(_boardObject.transform, false);
            _board.Initialize(_session, camera, _art);

            _vfx = _board.gameObject.AddComponent<BoardVfxController>();
            _vfx.Configure(
                AssetDatabase.LoadAssetAtPath<BoardVfxEffect>(VfxFolder + "HammerHit.prefab"),
                AssetDatabase.LoadAssetAtPath<BoardVfxEffect>(VfxFolder + "BombDust.prefab"),
                AssetDatabase.LoadAssetAtPath<BoardVfxEffect>(VfxFolder + "BombFuseGlow.prefab"),
                AssetDatabase.LoadAssetAtPath<BoardVfxEffect>(VfxFolder + "MergeBurst.prefab"),
                AssetDatabase.LoadAssetAtPath<BoardVfxEffect>(VfxFolder + "BombSplash.prefab"));
            typeof(BoardController).GetField("_vfx", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(_board, _vfx);
        }

        [TearDown]
        public void TearDown()
        {
            if (_boardObject != null) Object.DestroyImmediate(_boardObject);
        }

        [Test]
        public void GeneratedPrefabsUseExpectedSystemsTexturesAndBoardWiring()
        {
            AssertVfxPrefab("HammerHit.prefab", 4);
            AssertVfxPrefab("BombDust.prefab", 2);
            AssertVfxPrefab("BombSplash.prefab", 2);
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
            Assert.IsNotNull(nested.Vfx.BombSplashPrefab);
            Assert.AreEqual(1.1f, nested.Settings.BombExplosionRadius);
            Assert.AreEqual(0.60f, nested.Settings.BombRangeAspect);
            Assert.AreEqual(1.5f, nested.Settings.BombFuseSeconds);
            Assert.AreEqual(0.8f, nested.Settings.BombRangeLeadSeconds);
            Assert.IsNotNull(Resources.Load<AudioClip>("BombPop"));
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
            Vector2 positionA = innerA.Renderer.bounds.center;
            MergeElement innerB = _board.SpawnElement(4, center + Vector2.up * 0.2f);
            Vector2 positionB = innerB.Renderer.bounds.center;
            MergeElement far = _board.SpawnElement(1, center + Vector2.right * 3.5f);
            Assert.IsNotNull(far);

            _board.Explode(center, _board.Settings.BombExplosionRadius);

            Assert.IsTrue(innerA == null);
            Assert.IsTrue(innerB == null);
            Assert.IsTrue(far != null);
            Assert.AreEqual(3, _vfx.ActiveEffectCount);
            Assert.AreEqual(1, CountAliveEffects("BombDust(Clone)"));
            Assert.AreEqual(0, CountAliveEffects("HammerHit(Clone)"));
            Assert.AreEqual(2, CountAliveEffects("BombSplash(Clone)"));
            Assert.IsTrue(HasActiveAt(positionA, "BombSplash(Clone)"));
            Assert.IsTrue(HasActiveAt(positionB, "BombSplash(Clone)"));
            foreach (BoardVfxEffect effect in _vfx.GetComponentsInChildren<BoardVfxEffect>())
            {
                if (effect.name != "BombSplash(Clone)") continue;
                int tier = Vector2.Distance(effect.transform.position, positionA) < 0.05f ? 2 : 4;
                Color splash = effect.transform.Find("Splash").GetComponent<ParticleSystem>().main.startColor.color;
                Color liquid = MergeVfxPalette.Get(tier);
                AssertColorNear(liquid, splash, "red and purple splashes match the destroyed juice");
            }
            Vector2 burst = center + Vector2.up * (_board.Settings.BombRadius * 0.72f);
            Assert.IsTrue(HasActiveAt(burst, "BombDust(Clone)"));
        }

        [Test]
        public void WickTransfersBetweenSpritesWithoutLeavingParticlesOnTheShooter()
        {
            var shooter = _board.transform.Find("Table/ShooterCup").GetComponent<SpriteRenderer>();
            var other = new GameObject("WickTarget").AddComponent<SpriteRenderer>();
            other.transform.SetParent(_board.transform);
            other.sprite = shooter.sprite;
            other.transform.position = new Vector3(2f, 5f, 0f);
            BoardVfxEffect glow = _vfx.AttachFuseGlow(shooter);
            Assert.AreSame(glow, _vfx.AttachFuseGlow(other, glow));
            Assert.AreEqual(1, _vfx.ActiveEffectCount);
            Assert.Greater(glow.transform.position.y, other.transform.position.y);
            _vfx.Stop(glow);
            foreach (var system in glow.GetComponentsInChildren<ParticleSystem>())
                Assert.AreEqual(0, system.particleCount);
        }

        [Test]
        public void FuseGlowFollowsKernelDrivenBombAndRecyclesAfterExplosionOrKernelRemoval()
        {
            BombBehaviour bomb = LaunchBomb();
            BoardVfxEffect glow = bomb.FuseGlow;
            Assert.IsNotNull(glow);
            Assert.IsTrue(float.IsPositiveInfinity(glow.ReleaseAt), "lit fuse survives a long aim");
            Assert.AreEqual(_vfx.transform, glow.transform.parent);

            Vector2 movedRoot = new Vector2(3f, 5.5f);
            GlassBoardTestDriver.MoveKernelBodyByHandle(_board, bomb.PhysicsHandle, movedRoot, Vector2.zero);
            _vfx.Tick();
            Assert.Less(Mathf.Abs(bomb.transform.position.y - glow.transform.position.y), 0.6f, "glow follows kernel-synced bomb view");

            bomb.Explode();
            Assert.IsFalse(glow == null, "fuse glow is detached before the bomb object is destroyed");
            Assert.IsFalse(glow.IsPlaying);
            Assert.AreEqual(_vfx.transform, glow.transform.parent);

            BombBehaviour second = LaunchBomb();
            BoardVfxEffect secondGlow = second.FuseGlow;
            int secondHandle = second.PhysicsHandle;
            _board.RemoveBombFromSimulation(secondHandle);
            _board.Simulation.FlushRetired();
            _vfx.Tick();
            Assert.IsFalse(_board.Simulation.TryGetBody(secondHandle, out _), "kernel bomb body flushed after removal");
            Assert.IsFalse(secondGlow == null);
            Assert.IsFalse(secondGlow.IsPlaying);

            ExpireAll();
            Assert.AreEqual(0, _vfx.ActiveEffectCount);
            Assert.GreaterOrEqual(_vfx.PooledEffectCount, 2, "at least two fuse glows pooled");
            BombBehaviour third = LaunchBomb();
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

        [Test]
        public void MergeBurstPrefabConfiguredWithExpectedSystems()
        {
            AssertVfxPrefab("MergeBurst.prefab", 6);

            BoardController board = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/JuiceZuneloCash/ABResources/Board/Board.prefab").GetComponent<BoardController>();
            Assert.IsNotNull(board.Vfx);
            Assert.IsNotNull(board.Vfx.MergeBurstPrefab);
            Assert.GreaterOrEqual(board.Vfx.MergeBurstPrefab.SystemCount, 5);
            Assert.IsNotNull(board.Vfx.MergeBurstPrefab.transform.Find("Ring"));
            ParticleSystem splash = FindChildSystem(board.Vfx.MergeBurstPrefab, "Splash");
            ParticleSystem drops = FindChildSystem(board.Vfx.MergeBurstPrefab, "Droplets");
            Assert.LessOrEqual(splash.main.startLifetime.constantMax, 0.23f);
            Assert.Greater(drops.main.startLifetime.constantMax, splash.main.startLifetime.constantMax);
            Assert.Greater(drops.main.gravityModifier.constant, 1f);
            Assert.Greater(drops.emission.GetBurst(0).count.constant,
                FindChildSystem(board.Vfx.MergeBurstPrefab, "Sparkles").emission.GetBurst(0).count.constant);

            GameObject gameBoot = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/JuiceZuneloCash/ABResources/UI/GameBoot.prefab");
            BoardController nested = gameBoot.GetComponentInChildren<BoardController>(true);
            Assert.IsNotNull(nested.Vfx);
            Assert.IsNotNull(nested.Vfx.MergeBurstPrefab);
        }

        [Test]
        public void MergePlaysTintedBurstOnceAndColorDoesNotAccumulateAcrossTiers()
        {
            int mergeEvents = 0;
            _board.Merged += _ => mergeEvents++;
            GlassBoardTestDriver.SpawnPairAtClearance(
                _board, 2, 0.04f, true, new GlassVec2(0f, 1f), out MergeElement a, out MergeElement b);
            Assert.IsNotNull(a);
            Assert.IsNotNull(b);
            int before = _vfx.ActiveEffectCount;

            GlassBoardTestDriver.Step(_board, 10);

            Assert.GreaterOrEqual(mergeEvents, 1, "kernel fusion reported through ProcessMergeQueue");
            Assert.Greater(_vfx.ActiveEffectCount, before, "merge spawns an active VFX instance");
            Assert.GreaterOrEqual(CountAliveEffects("MergeBurst(Clone)"), 1, "MergeBurst instance is active after merge");
            BoardVfxEffect mergedEffect = FindActive("MergeBurst(Clone)");
            Assert.IsTrue(mergedEffect.IsPlaying);

            ExpireAll();

            Vector2 pos = new Vector2(1.5f, 4.2f);
            BoardVfxEffect first = _vfx.PlayMergeBurst(pos, 3, 0.4f);
            Assert.IsNotNull(first);
            ParticleSystem splash1 = FindChildSystem(first, "Splash");
            ParticleSystem glow1 = FindChildSystem(first, "Glow");
            Color baseSplash = GetBaseStartColors(first)[SystemIndexOf(first, splash1)];
            Color baseGlow = GetBaseStartColors(first)[SystemIndexOf(first, glow1)];
            Color c3 = MergeVfxPalette.Get(3);
            AssertColorNear(ScaleColor(baseSplash, c3), splash1.main.startColor.color, "first burst tier 3 tint");

            ExpireAll();

            BoardVfxEffect second = _vfx.PlayMergeBurst(pos, 8, 0.4f);
            Assert.IsNotNull(second);
            Assert.AreEqual(first, second, "pool reuses the same MergeBurst instance across plays");
            ParticleSystem splash2 = FindChildSystem(second, "Splash");
            Color c8 = MergeVfxPalette.Get(8);
            AssertColorNear(ScaleColor(baseSplash, c8), splash2.main.startColor.color, 0.02f,
                "second burst multiplies base startColor, not previous startColor");
            ParticleSystem glow2 = FindChildSystem(second, "Glow");
            AssertColorNear(baseGlow, glow2.main.startColor.color, 0.02f, "untinted Glow stays white after tinted bursts");
        }

        private static ParticleSystem FindChildSystem(BoardVfxEffect effect, string name)
        {
            foreach (ParticleSystem ps in effect.GetComponentsInChildren<ParticleSystem>(true))
            {
                if (ps.name == name) return ps;
            }
            Assert.Fail("ParticleSystem not found: " + name);
            return null;
        }

        private static int SystemIndexOf(BoardVfxEffect effect, ParticleSystem target)
        {
            var systems = (ParticleSystem[])typeof(BoardVfxEffect)
                .GetField("_systems", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(effect);
            for (int i = 0; i < systems.Length; i++) if (systems[i] == target) return i;
            Assert.Fail("system not in _systems array");
            return 0;
        }

        private static Color[] GetBaseStartColors(BoardVfxEffect effect)
        {
            return (Color[])typeof(BoardVfxEffect)
                .GetField("_baseStartColors", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(effect);
        }

        private static Color ScaleColor(Color a, Color b) => new Color(a.r * b.r, a.g * b.g, a.b * b.b, a.a * b.a);

        private static void AssertColorNear(Color expected, Color actual, float tolerance, string label)
        {
            Assert.AreEqual(expected.r, actual.r, tolerance, label + " R");
            Assert.AreEqual(expected.g, actual.g, tolerance, label + " G");
            Assert.AreEqual(expected.b, actual.b, tolerance, label + " B");
            Assert.AreEqual(expected.a, actual.a, tolerance, label + " A");
        }

        private static void AssertColorNear(Color expected, Color actual, string label)
        {
            AssertColorNear(expected, actual, 0.02f, label);
        }

        private BombBehaviour LaunchBomb()
        {
            _session.GrantItem(ItemType.Bomb);
            Assert.IsTrue(_board.ArmBomb());
            _board.Launch();
            BombBehaviour found = null;
            foreach (BombBehaviour b in _boardObject.GetComponentsInChildren<BombBehaviour>())
            {
                if (b != null && !b.IsExploded && (found == null || b.PhysicsHandle > found.PhysicsHandle))
                {
                    found = b;
                }
            }
            Assert.IsNotNull(found, "a fresh kernel-driven bomb was launched");
            Assert.IsTrue(_board.Simulation.TryGetBody(found.PhysicsHandle, out _));
            return found;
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
