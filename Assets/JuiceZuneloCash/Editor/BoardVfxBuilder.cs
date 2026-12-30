using JuiceZuneloCash.Runtime.Board;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace JuiceZuneloCash.EditorTools
{
    public static class BoardVfxBuilder
    {
        public const string TextureFolder = "Assets/JuiceZuneloCash/Art/Textures/VFX";
        public const string PrefabFolder = "Assets/JuiceZuneloCash/ABResources/Board/VFX";
        public const string MaterialFolder = PrefabFolder + "/Materials";
        public const string HammerHitPath = PrefabFolder + "/HammerHit.prefab";
        public const string BombSplashPath = PrefabFolder + "/BombSplash.prefab";
        public const string BombDustPath = PrefabFolder + "/BombDust.prefab";
        public const string FuseGlowPath = PrefabFolder + "/BombFuseGlow.prefab";
        public const string MergeBurstPath = PrefabFolder + "/MergeBurst.prefab";

        private const string ReverseTextureSourceDir =
            "/Users/yangyuzhe/Github/Reverse/Juice/_work/out/avd/vfx_1.3.8/textures/";

        [MenuItem("Juice Zunelo Cash/Rebuild Board VFX", false, 12)]
        public static void Rebuild()
        {
            RebuildEffectAssets();
            ConfigureBoard("Assets/JuiceZuneloCash/ABResources/Board/Board.prefab");
            ConfigureBoard("Assets/JuiceZuneloCash/ABResources/UI/GameBoot.prefab");
            AssetDatabase.Refresh();
            Debug.Log("[BoardVfxBuilder] Rebuilt HammerHit, BombSplash, BombDust, BombFuseGlow and MergeBurst; configured Board and GameBoot.");
        }

        public static void RebuildEffectAssets()
        {
            EnsureFolder(TextureFolder);
            EnsureFolder(PrefabFolder);
            EnsureFolder(MaterialFolder);
            CopyReverseTexture("ring_resources_830.png", "Ring.png");
            CopyReverseTexture("QO_sparkle3_resources_754.png", "Sparkle3.png");
            ConfigureTextures();
            AssetDatabase.Refresh();

            Material glow = CreateMaterial("GlowAdditive", "Glow", true);
            Material cloud = CreateMaterial("CloudAlpha", "Cloud2x2", false);
            Material splash = CreateMaterial("SplashAlpha", "Splash3x3", false);
            Material droplet = CreateMaterial("DropletAlpha", "Droplet", false);
            Material fire = CreateMaterial("FireAdditive", "Fire2x2", true);
            Material ring = CreateMaterial("RingAdditive", "Ring", true);
            Material sparkle = CreateMaterial("SparkleAdditive", "Sparkle3", true);

            SaveEffect(BuildHammerHit(glow, cloud, splash, droplet), HammerHitPath);
            SaveEffect(BuildBombDust(cloud, droplet), BombDustPath);
            SaveEffect(BuildBombSplash(splash, droplet), BombSplashPath);
            SaveEffect(BuildFuseGlow(fire, glow), FuseGlowPath);
            SaveEffect(BuildMergeBurst(ring, sparkle, cloud, splash, glow, droplet), MergeBurstPath);
            AssetDatabase.SaveAssets();
        }

        private static void CopyReverseTexture(string sourceFileName, string targetFileName)
        {
            string sourcePath = ReverseTextureSourceDir + sourceFileName;
            string targetPath = System.IO.Path.Combine(TextureFolder, targetFileName);
            if (System.IO.File.Exists(sourcePath))
            {
                System.IO.File.Copy(sourcePath, targetPath, true);
                AssetDatabase.ImportAsset(targetPath, ImportAssetOptions.ForceSynchronousImport);
            }
            else if (!System.IO.File.Exists(targetPath))
            {
                throw new System.IO.FileNotFoundException("Merge VFX texture source missing and target absent", sourcePath);
            }
        }

        public static void Configure(BoardController board)
        {
            if (board == null)
            {
                return;
            }

            BoardVfxController vfx = board.GetComponent<BoardVfxController>();
            if (vfx == null)
            {
                vfx = board.gameObject.AddComponent<BoardVfxController>();
            }

            BoardVfxEffect hammerHit = AssetDatabase.LoadAssetAtPath<BoardVfxEffect>(HammerHitPath);
            BoardVfxEffect bombSplash = AssetDatabase.LoadAssetAtPath<BoardVfxEffect>(BombSplashPath);
            BoardVfxEffect bombDust = AssetDatabase.LoadAssetAtPath<BoardVfxEffect>(BombDustPath);
            BoardVfxEffect fuseGlow = AssetDatabase.LoadAssetAtPath<BoardVfxEffect>(FuseGlowPath);
            BoardVfxEffect mergeBurst = AssetDatabase.LoadAssetAtPath<BoardVfxEffect>(MergeBurstPath);
            if (hammerHit == null || bombSplash == null || bombDust == null || fuseGlow == null || mergeBurst == null)
            {
                RebuildEffectAssets();
                hammerHit = AssetDatabase.LoadAssetAtPath<BoardVfxEffect>(HammerHitPath);
                bombSplash = AssetDatabase.LoadAssetAtPath<BoardVfxEffect>(BombSplashPath);
                bombDust = AssetDatabase.LoadAssetAtPath<BoardVfxEffect>(BombDustPath);
                fuseGlow = AssetDatabase.LoadAssetAtPath<BoardVfxEffect>(FuseGlowPath);
                mergeBurst = AssetDatabase.LoadAssetAtPath<BoardVfxEffect>(MergeBurstPath);
            }

            vfx.Configure(hammerHit, bombDust, fuseGlow, mergeBurst, bombSplash);
            EditorUtility.SetDirty(vfx);
            var serializedBoard = new SerializedObject(board);
            serializedBoard.FindProperty("_vfx").objectReferenceValue = vfx;
            serializedBoard.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ConfigureBoard(string path)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                BoardController board = root.GetComponent<BoardController>();
                if (board == null)
                {
                    board = root.GetComponentInChildren<BoardController>(true);
                }

                if (board == null)
                {
                    throw new System.InvalidOperationException("BoardController missing from " + path);
                }

                Configure(board);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void ConfigureTextures()
        {
            foreach (string name in new[] { "Glow", "Cloud2x2", "Splash3x3", "Droplet", "Fire2x2", "Ring", "Sparkle3" })
            {
                string path = TextureFolder + "/" + name + ".png";
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null)
                {
                    throw new System.IO.FileNotFoundException("VFX texture not imported", path);
                }

                importer.textureType = TextureImporterType.Default;
                importer.alphaSource = TextureImporterAlphaSource.FromInput;
                importer.alphaIsTransparency = true;
                importer.sRGBTexture = true;
                importer.mipmapEnabled = false;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Bilinear;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.maxTextureSize = 1024;
                importer.SaveAndReimport();
            }
        }

        private static Material CreateMaterial(string name, string textureName, bool additive)
        {
            string path = MaterialFolder + "/" + name + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null)
            {
                throw new System.InvalidOperationException("URP Particles/Unlit shader is unavailable.");
            }

            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            else
            {
                material.shader = shader;
            }

            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TextureFolder + "/" + textureName + ".png"));
            material.SetColor("_BaseColor", Color.white);
            material.SetOverrideTag("RenderType", "Transparent");
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", additive ? 2f : 0f);
            material.SetFloat("_AlphaClip", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.SetFloat("_Cull", 0f);
            material.SetFloat("_ColorMode", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.DisableKeyword("_ALPHATEST_ON");
            material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            material.DisableKeyword("_ALPHAMODULATE_ON");
            material.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static GameObject BuildHammerHit(Material glow, Material cloud, Material splash, Material droplet)
        {
            var root = new GameObject("HammerHit");
            ParticleSystem flash = CreateParticle("Flash", root.transform, glow, 0.3f, 0f, 4f, 1, 0f, false);
            SetFade(flash, new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f));
            SetSize(flash, 1f, new[] { new Keyframe(0f, 1f), new Keyframe(1f, 0.6923f) });

            ParticleSystem clouds = CreateParticle("Cloud", root.transform, cloud, 0.5f, 4f, 2f, 4, 0f, false);
            ParticleSystem.MainModule cloudMain = clouds.main;
            cloudMain.startColor = new Color(1f, 1f, 1f, 0.294f);
            cloudMain.gravityModifier = -0.3f;
            cloudMain.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            SetCircle(clouds, 0.2f);
            SetFade(clouds, new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.928f, 0.078f), new GradientAlphaKey(0f, 1f));
            SetFlipbook(clouds, 2, false);
            SetDampen(clouds, 0.1f);

            ParticleSystem splashes = CreateParticle("Splash", root.transform, splash, 0.4f, 0.1f, 3f, 3, 0f, false);
            ParticleSystem.MainModule splashMain = splashes.main;
            splashMain.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.4f);
            splashMain.startSize = new ParticleSystem.MinMaxCurve(2.75f, 3f);
            SetCircle(splashes, 0.01f);
            SetSize(splashes, 1f, new[] { new Keyframe(0f, 0.4752f), new Keyframe(1f, 1f) });
            SetDampen(splashes, 0.09f);
            SetFlipbook(splashes, 3, true);
            ParticleSystemRenderer splashRenderer = splashes.GetComponent<ParticleSystemRenderer>();
            splashRenderer.renderMode = ParticleSystemRenderMode.Stretch;
            splashRenderer.lengthScale = 1.25f;
            splashRenderer.velocityScale = 1f;

            ParticleSystem droplets = CreateParticle("Droplets", root.transform, droplet, 0.5f, 20f, 0.15f, 13, 0f, false);
            ParticleSystem.MainModule dropletMain = droplets.main;
            dropletMain.startSpeed = new ParticleSystem.MinMaxCurve(9f, 20f);
            dropletMain.startRotation = new ParticleSystem.MinMaxCurve(-Mathf.PI * 2f, Mathf.PI * 2f);
            dropletMain.gravityModifier = 1f;
            SetCircle(droplets, 0.05f);
            SetSize(droplets, 1f, new[] { new Keyframe(0f, 1f), new Keyframe(1f, 0f) });
            SetDampen(droplets, 0.15f);
            ParticleSystemRenderer dropletRenderer = droplets.GetComponent<ParticleSystemRenderer>();
            dropletRenderer.renderMode = ParticleSystemRenderMode.Stretch;
            dropletRenderer.lengthScale = 1f;
            dropletRenderer.velocityScale = 0.01f;

            FinishEffect(root, 0.65f, 0.5f);
            return root;
        }

        // One tintable burst per glass. Only the blast center emits smoke and light.
        private static GameObject BuildBombSplash(Material splash, Material droplet)
        {
            var root = new GameObject("BombSplash");
            ParticleSystem petals = CreateParticle("Splash", root.transform, splash, 0.28f, 0f, 2.9f, 7, 0f, false);
            ParticleSystem.MainModule liquid = petals.main;
            liquid.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.31f);
            liquid.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            liquid.startSize = new ParticleSystem.MinMaxCurve(1.35f, 3.25f);
            SetFlipbook(petals, 3, true);
            SetSize(petals, 1f, new[] { new Keyframe(0f, 0.58f), new Keyframe(0.52f, 1f), new Keyframe(1f, 1.1f) });
            SetFade(petals, new GradientAlphaKey(0.78f, 0f), new GradientAlphaKey(0.68f, 0.48f),
                new GradientAlphaKey(0f, 1f));

            ParticleSystem drops = CreateParticle("Droplets", root.transform, droplet, 0.62f, 10f, 0.13f, 48, 0f, false);
            ParticleSystem.MainModule main = drops.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.68f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 10f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.17f);
            main.gravityModifier = 0.85f;
            SetCircle(drops, 0.16f);
            SetDampen(drops, 0.12f);
            SetSize(drops, 1f, new[] { new Keyframe(0f, 0.55f), new Keyframe(0.28f, 1f), new Keyframe(1f, 0.38f) });
            SetFade(drops, new GradientAlphaKey(0.65f, 0f), new GradientAlphaKey(1f, 0.12f),
                new GradientAlphaKey(1f, 0.72f), new GradientAlphaKey(0f, 1f));
            FinishEffect(root, 0.72f, 0.68f);
            return root;
        }

        private static GameObject BuildBombDust(Material cloud, Material droplet)
        {
            var root = new GameObject("BombDust");
            ParticleSystem dust = CreateParticle("Dust", root.transform, droplet, 0.8f, 6f, 0.07f, 12, 0f, false);
            ParticleSystem.MainModule dustMain = dust.main;
            dustMain.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.8f);
            dustMain.startSpeed = new ParticleSystem.MinMaxCurve(1f, 6f);
            dustMain.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.07f);
            dustMain.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.29f, 0.29f, 0.285f, 1f), new Color(0.36f, 0.36f, 0.355f, 1f));
            dustMain.gravityModifier = 0.2f;
            SetCircle(dust, 0.2f);
            SetSize(dust, 1f, new[] { new Keyframe(0f, 0.3717f), new Keyframe(0.496f, 1f), new Keyframe(1f, 0.3717f) });
            SetFade(dust, new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.125f),
                new GradientAlphaKey(1f, 0.869f), new GradientAlphaKey(0f, 1f));
            SetRandomVelocity(dust, 0.1f);
            SetDampen(dust, 0.2f);

            ParticleSystem clouds = CreateParticle("Cloud", root.transform, cloud, 1f, 6f, 1f, 30, 0f, false);
            ParticleSystem.MainModule cloudMain = clouds.main;
            cloudMain.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1f);
            cloudMain.startSpeed = new ParticleSystem.MinMaxCurve(2f, 6f);
            cloudMain.startSize = new ParticleSystem.MinMaxCurve(0.6f, 1f);
            cloudMain.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.29f, 0.29f, 0.285f, 0.471f), new Color(0.36f, 0.36f, 0.355f, 0.471f));
            cloudMain.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            SetCircle(clouds, 0.1896f);
            ParticleSystem.RotationOverLifetimeModule rotation = clouds.rotationOverLifetime;
            rotation.enabled = true;
            rotation.z = new ParticleSystem.MinMaxCurve(-1.5708f, 1.5708f);
            SetFade(clouds, new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.135f),
                new GradientAlphaKey(1f, 0.262f), new GradientAlphaKey(0f, 1f));
            SetFlipbook(clouds, 2, false);
            SetDampen(clouds, 0.2f);

            // Keep the juice splashes legible in front of the smoke.
            dust.GetComponent<ParticleSystemRenderer>().sortingOrder = CupLayerManager.ExplosionSortingOrder - 1;
            clouds.GetComponent<ParticleSystemRenderer>().sortingOrder = CupLayerManager.ExplosionSortingOrder - 1;
            FinishEffect(root, 1.15f, 1f);
            return root;
        }

        private static GameObject BuildFuseGlow(Material fire, Material glow)
        {
            var root = new GameObject("BombFuseGlow");
            ParticleSystem flames = CreateParticle("Fire", root.transform, fire, 0.5f, 0.5f, 0.4f, 0, 8f, true);
            SetFlameShape(flames);
            SetSize(flames, 4f, new[] { new Keyframe(0f, 0.1611f), new Keyframe(1f, 1f) });
            Gradient gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.765f, 0f), 0.38f), new GradientColorKey(new Color(1f, 0.102f, 0f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.313f), new GradientAlphaKey(0f, 1f) });
            ParticleSystem.ColorOverLifetimeModule color = flames.colorOverLifetime;
            color.enabled = true;
            color.color = gradient;
            SetFlipbook(flames, 2, false);

            ParticleSystem dust = CreateParticle("MagicDust", root.transform, glow, 0.5f, 0.45f, 0.04f, 0, 30f, true);
            ParticleSystem.MainModule dustMain = dust.main;
            dustMain.startColor = new Color(1f, 0.635f, 0f, 1f);
            dustMain.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            dustMain.gravityModifier = -0.2f;
            SetCircle(dust, 0.07f);
            SetSize(dust, 4f, new[] { new Keyframe(0f, 0.5327f), new Keyframe(0.296f, 1f), new Keyframe(1f, 0f) });
            SetFade(dust, new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.684f), new GradientAlphaKey(0f, 1f));
            SetRandomVelocity(dust, 0.5f);

            FinishEffect(root, 5.5f, 0.5f);
            return root;
        }

        private static GameObject BuildMergeBurst(Material ringMat, Material sparkleMat, Material cloud, Material splash,
            Material glow, Material droplet)
        {
            var root = new GameObject("MergeBurst");

            ParticleSystem ring = CreateParticle("Ring", root.transform, ringMat, 0.19f, 0f, 2.2f, 1, 0f, false);
            SetSize(ring, 1f, new[] { new Keyframe(0f, 0f), new Keyframe(1f, 1f) });
            SetFade(ring, new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f));

            ParticleSystem sparkles = CreateParticle("Sparkles", root.transform, sparkleMat, 0.45f, 4f, 0.2f, 9, 0f, false);
            ParticleSystem.MainModule sparkleMain = sparkles.main;
            sparkleMain.startLifetime = new ParticleSystem.MinMaxCurve(0.23f, 0.45f);
            sparkleMain.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 4f);
            sparkleMain.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.24f);
            sparkleMain.gravityModifier = -0.1f;
            SetCircle(sparkles, 0.25f);
            SetSize(sparkles, 1f, new[] { new Keyframe(0f, 1f), new Keyframe(1f, 0f) });
            SetFade(sparkles, new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.83f), new GradientAlphaKey(0f, 1f));
            SetDampen(sparkles, 0.1f);

            ParticleSystem clouds = CreateParticle("Cloud", root.transform, cloud, 0.21f, 2f, 1.4f, 2, 0f, false);
            ParticleSystem.MainModule cloudMain = clouds.main;
            cloudMain.startColor = new Color(1f, 1f, 1f, 0.14f);
            cloudMain.gravityModifier = -0.3f;
            cloudMain.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            SetCircle(clouds, 0.2f);
            SetFade(clouds, new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.928f, 0.078f), new GradientAlphaKey(0f, 1f));
            SetFlipbook(clouds, 2, false);
            SetDampen(clouds, 0.1f);

            ParticleSystem splashes = CreateParticle("Splash", root.transform, splash, 0.22f, 0.1f, 3f, 2, 0f, false);
            ParticleSystem.MainModule splashMain = splashes.main;
            splashMain.startLifetime = new ParticleSystem.MinMaxCurve(0.14f, 0.22f);
            splashMain.startSize = new ParticleSystem.MinMaxCurve(2.75f, 3f);
            SetCircle(splashes, 0.01f);
            SetSize(splashes, 1f, new[] { new Keyframe(0f, 0.4752f), new Keyframe(1f, 1f) });
            SetDampen(splashes, 0.09f);
            SetFlipbook(splashes, 3, true);
            ParticleSystemRenderer splashRenderer = splashes.GetComponent<ParticleSystemRenderer>();
            splashRenderer.renderMode = ParticleSystemRenderMode.Stretch;
            splashRenderer.lengthScale = 1.25f;
            splashRenderer.velocityScale = 1f;

            ParticleSystem flash = CreateParticle("Glow", root.transform, glow, 0.12f, 0f, 2.6f, 1, 0f, false);
            SetSize(flash, 1f, new[] { new Keyframe(0f, 1f), new Keyframe(1f, 0.6923f) });
            SetFade(flash, new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f));

            ParticleSystem droplets = CreateParticle("Droplets", root.transform, droplet, 0.48f, 13f, 0.16f, 19, 0f, false);
            ParticleSystem.MainModule dropletMain = droplets.main;
            dropletMain.startLifetime = 0.48f;
            dropletMain.startSpeed = new ParticleSystem.MinMaxCurve(5f, 13f);
            dropletMain.startRotation = new ParticleSystem.MinMaxCurve(-Mathf.PI * 2f, Mathf.PI * 2f);
            dropletMain.gravityModifier = 1.8f;
            SetCircle(droplets, 0.05f);
            SetSize(droplets, 1f, new[] { new Keyframe(0f, 1f), new Keyframe(1f, 0f) });
            SetDampen(droplets, 0.15f);
            ParticleSystemRenderer dropletRenderer = droplets.GetComponent<ParticleSystemRenderer>();
            dropletRenderer.renderMode = ParticleSystemRenderMode.Stretch;
            dropletRenderer.lengthScale = 1f;
            dropletRenderer.velocityScale = 0.01f;

            FinishEffect(root, 0.55f, 0.48f, new[] { true, false, false, true, false, true });
            return root;
        }

        private static ParticleSystem CreateParticle(string name, Transform parent, Material material, float lifetime,
            float speed, float size, int burst, float rate, bool looping)
        {
            var gameObject = new GameObject(name);
            gameObject.transform.SetParent(parent, false);
            ParticleSystem system = gameObject.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = system.main;
            main.duration = looping ? 5f : 1f;
            main.loop = looping;
            main.prewarm = false;
            main.playOnAwake = false;
            main.startLifetime = lifetime;
            main.startSpeed = speed;
            main.startSize = size;
            main.startColor = Color.white;
            main.gravityModifier = 0f;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.maxParticles = Mathf.Max(20, burst * 2, Mathf.CeilToInt(rate * lifetime) + 5);
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;

            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = true;
            emission.rateOverTime = rate;
            emission.SetBursts(burst > 0
                ? new[] { new ParticleSystem.Burst(0f, (short)burst) }
                : new ParticleSystem.Burst[0]);

            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = false;
            ParticleSystemRenderer renderer = gameObject.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.alignment = ParticleSystemRenderSpace.View;
            renderer.sortingOrder = CupLayerManager.ExplosionSortingOrder;
            renderer.minParticleSize = 0f;
            renderer.maxParticleSize = 1f;
            return system;
        }

        private static void SetCircle(ParticleSystem system, float radius)
        {
            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = radius;
            shape.arc = 360f;
            shape.radiusThickness = 1f;
            shape.randomDirectionAmount = 1f;
        }

        private static void SetFlameShape(ParticleSystem system)
        {
            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(0.08f, 0.04f, 0.01f);
            shape.rotation = new Vector3(-90f, 0f, 0f);
        }

        private static void SetFade(ParticleSystem system, params GradientAlphaKey[] alphaKeys)
        {
            Gradient gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                alphaKeys);

            ParticleSystem.ColorOverLifetimeModule color = system.colorOverLifetime;
            color.enabled = true;
            color.color = gradient;
        }

        private static void SetSize(ParticleSystem system, float multiplier, Keyframe[] keys)
        {
            ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(multiplier, new AnimationCurve(keys));
        }

        private static void SetDampen(ParticleSystem system, float dampen)
        {
            ParticleSystem.LimitVelocityOverLifetimeModule limit = system.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.limit = 0f;
            limit.dampen = dampen;
        }

        private static void SetRandomVelocity(ParticleSystem system, float range)
        {
            ParticleSystem.VelocityOverLifetimeModule velocity = system.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.Local;
            velocity.x = new ParticleSystem.MinMaxCurve(-range, range);
            velocity.y = new ParticleSystem.MinMaxCurve(-range, range);
            velocity.z = new ParticleSystem.MinMaxCurve(-range, range);
        }

        private static void SetFlipbook(ParticleSystem system, int tiles, bool animate)
        {
            ParticleSystem.TextureSheetAnimationModule sheet = system.textureSheetAnimation;
            sheet.enabled = true;
            sheet.mode = ParticleSystemAnimationMode.Grid;
            sheet.animation = ParticleSystemAnimationType.WholeSheet;
            sheet.numTilesX = tiles;
            sheet.numTilesY = tiles;
            sheet.frameOverTime = animate
                ? new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, 1f))
                : new ParticleSystem.MinMaxCurve(0f, 0.9999f);
            sheet.startFrame = 0f;
            sheet.cycleCount = 1;
        }

        private static void FinishEffect(GameObject root, float duration, float maximumLifetime, bool[] tintMask = null)
        {
            BoardVfxEffect effect = root.AddComponent<BoardVfxEffect>();
            effect.Configure(root.GetComponentsInChildren<ParticleSystem>(true), duration, maximumLifetime, tintMask);
        }

        private static void SaveEffect(GameObject root, string path)
        {
            try
            {
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static void EnsureFolder(string path)
        {
            string[] parts = path.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }

                current = next;
            }
        }
    }
}
