using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.U2D;

namespace JuiceZuneloCash.EditorTools
{
    /// <summary>
    /// Organizes UI sprites into per-interface folders under Art/Sprites and packs one V2 Sprite
    /// Atlas per interface group into Art/Atlases. Sprite file names and GUIDs never change, so
    /// GameArt's name-based lookup and prefab references stay intact. Full-screen backgrounds
    /// (Backgrounds) are grouped in their own folder and intentionally NOT packed into atlases.
    /// </summary>
    public static class UISpriteAtlasBuilder
    {
        public const string SpritesRoot = "Assets/JuiceZuneloCash/Art/Sprites";
        public const string AtlasesFolder = "Assets/JuiceZuneloCash/Art/Atlases";
        public const string BackgroundsCategory = "Backgrounds";

        private static readonly Dictionary<string, string[]> CategorySprites = BuildCategoryMap();

        [MenuItem("Juice Zunelo Cash/Organize Sprite Folders && Build Atlases", false, 30)]
        public static void OrganizeAndBuildMenu()
        {
            Run(true);
        }

        [MenuItem("Juice Zunelo Cash/Repack UI Atlases", false, 31)]
        public static void RepackMenu()
        {
            PackAll();
            AssetDatabase.SaveAssets();
            Debug.Log("[Juice Zunelo Cash] UI sprite atlases repacked.");
        }

        public static void Run(bool organizeFolders)
        {
            if (organizeFolders)
            {
                MoveSpritesToCategoryFolders();
            }

            EnsureFolder(AtlasesFolder);

            var createdPaths = new List<string>();
            foreach (KeyValuePair<string, string[]> pair in CategorySprites)
            {
                string category = pair.Key;
                if (category == BackgroundsCategory)
                {
                    continue;
                }

                string atlasPath = AtlasesFolder + "/Atlas_" + category + ".spriteatlasv2";
                var packables = new List<UnityEngine.Object>();
                foreach (string spriteName in pair.Value)
                {
                    string path = FindSpritePath(spriteName);
                    Texture2D texture = string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                    if (texture == null)
                    {
                        Debug.LogWarning("[Juice Zunelo Cash] Atlas '" + category + "' skipped missing texture '" + spriteName + "'.");
                        continue;
                    }

                    packables.Add(texture);
                }

                if (AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(atlasPath) != null)
                {
                    AssetDatabase.DeleteAsset(atlasPath);
                }

                SpriteAtlasAsset.Save(new SpriteAtlasAsset(), atlasPath);
                AssetDatabase.ImportAsset(atlasPath, ImportAssetOptions.ForceSynchronousImport);

                var importer = (SpriteAtlasImporter)AssetImporter.GetAtPath(atlasPath);
                importer.textureSettings = new SpriteAtlasTextureSettings
                {
                    filterMode = FilterMode.Bilinear,
                    generateMipMaps = false,
                    readable = false,
                    sRGB = true,
                    anisoLevel = 1
                };
                importer.packingSettings = new SpriteAtlasPackingSettings
                {
                    blockOffset = 0,
                    padding = 4,
                    enableRotation = false,
                    enableTightPacking = false,
                    enableAlphaDilation = true
                };
                importer.includeInBuild = true;
                importer.SaveAndReimport();

                SpriteAtlasAsset loaded = SpriteAtlasAsset.Load(atlasPath);
                loaded.Add(packables.ToArray());
                SpriteAtlasAsset.Save(loaded, atlasPath);
                createdPaths.Add(atlasPath);
            }

            EditorSettings.spritePackerMode = SpritePackerMode.SpriteAtlasV2;
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            PackAll();

            // Ensure GameArt entries reflect the new subfolders (names unchanged).
            GameArtBuilder.GetOrCreateLibrary();
            AssetDatabase.SaveAssets();

            StringBuilder report = new StringBuilder();
            foreach (string atlasPath in createdPaths)
            {
                SpriteAtlas runtimeAtlas = FindRuntimeAtlas(atlasPath);
                string cat = Path.GetFileNameWithoutExtension(atlasPath).Replace("Atlas_", string.Empty);
                string folder = SpritesRoot + "/" + cat;
                string[] guids = AssetDatabase.FindAssets("t:Sprite", new[] { folder });
                int packedPages = CountPackedTextures(atlasPath);
                int countInCategory = guids.Length;
                report.AppendLine(string.Format("{0}: spritesInFolder={1}, atlas.spriteCount={2}, pages={3}", cat, countInCategory, runtimeAtlas != null ? runtimeAtlas.spriteCount : -1, packedPages));
            }

            Debug.Log("[Juice Zunelo Cash] UI sprite classification + atlases complete:\n" + report);
        }

        public static void PackAll()
        {
            SpriteAtlasUtility.PackAllAtlases(EditorUserBuildSettings.activeBuildTarget, false);
        }

        private static SpriteAtlas FindRuntimeAtlas(string atlasPath)
        {
            foreach (UnityEngine.Object o in AssetDatabase.LoadAllAssetsAtPath(atlasPath))
            {
                if (o is SpriteAtlas) return (SpriteAtlas)o;
            }

            return null;
        }

        private static int CountPackedTextures(string atlasPath)
        {
            int textures = 0;
            foreach (UnityEngine.Object o in AssetDatabase.LoadAllAssetRepresentationsAtPath(atlasPath))
            {
                if (o is Texture2D) textures++;
            }
            return textures;
        }

        private static void MoveSpritesToCategoryFolders()
        {
            // Snapshot current paths once so every MoveAsset resolves unambiguously.
            var pathByName = new Dictionary<string, string>();
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { SpritesRoot }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (p.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                {
                    string name = Path.GetFileNameWithoutExtension(p);
                    if (!pathByName.ContainsKey(name)) pathByName[name] = p;
                }
            }

            var errors = new List<string>();
            foreach (KeyValuePair<string, string[]> pair in CategorySprites)
            {
                string category = pair.Key;
                string folder = SpritesRoot + "/" + category;
                EnsureFolder(folder);

                try
                {
                    AssetDatabase.StartAssetEditing();
                    foreach (string name in pair.Value)
                    {
                        if (!pathByName.TryGetValue(name, out string currentPath) || string.IsNullOrEmpty(currentPath))
                        {
                            errors.Add("Missing sprite file for name: " + name);
                            continue;
                        }

                        string destPath = folder + "/" + Path.GetFileName(currentPath);
                        if (!string.Equals(currentPath, destPath, StringComparison.Ordinal))
                        {
                            string err = AssetDatabase.MoveAsset(currentPath, destPath);
                            if (!string.IsNullOrEmpty(err))
                            {
                                errors.Add(currentPath + " -> " + destPath + ": " + err);
                            }
                            else
                            {
                                pathByName[name] = destPath;
                            }
                        }
                    }
                }
                finally
                {
                    AssetDatabase.StopAssetEditing();
                }
            }

            // Remove leftover empty cup folder after cups were redistributed by usage (board vs chain).
            string oldCupFolder = SpritesRoot + "/CupIcon";
            if (AssetDatabase.IsValidFolder(oldCupFolder))
            {
                string[] left = AssetDatabase.FindAssets("t:Texture2D", new[] { oldCupFolder });
                if (left.Length == 0)
                {
                    AssetDatabase.DeleteAsset(oldCupFolder);
                }
            }

            AssetDatabase.Refresh();
            if (errors.Count > 0)
            {
                Debug.LogWarning("[Juice Zunelo Cash] Some sprite moves reported issues:\n" + string.Join("\n", errors.ToArray()));
            }
        }

        private static string FindSpritePath(string spriteName)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { SpritesRoot }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (p.EndsWith(".png", StringComparison.OrdinalIgnoreCase) && Path.GetFileNameWithoutExtension(p) == spriteName)
                {
                    return p;
                }
            }
            return null;
        }

        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
            string leaf = Path.GetFileName(folder);
            if (!AssetDatabase.IsValidFolder(parent))
            {
                EnsureFolder(parent);
            }
            AssetDatabase.CreateFolder(parent, leaf);
        }

        private static Dictionary<string, string[]> BuildCategoryMap()
        {
            var map = new Dictionary<string, string[]>();

            map[BackgroundsCategory] = new[] { "bg", "bg_1", "bg_game" };
            map["Loading"] = new[] { "logo", "bar_loading", "bg_barloading", "checkbox", "check_mark" };

            var board = new List<string>();
            var chain = new List<string> { "frm_juicerecord", "frm_money" };
            for (int i = 1; i <= 16; i++)
            {
                board.Add("cup_" + i.ToString("00"));
                chain.Add("cup_" + i.ToString("00") + "_s");
            }
            board.AddRange(new[] { "deadline", "line", "explosion_range", "cup_shadow" });
            for (int i = 1; i <= 16; i++)
            {
                chain.Add("cup_" + i.ToString("00") + "_uc");
            }
            map["Board"] = board.ToArray();
            map["ChainTray"] = chain.ToArray();

            map["MainHUD"] = new[]
            {
                "cash_icon", "btn_withdraw", "bar_level", "bar_level_1", "lvbg", "badge", "frm_lv_nm", "frm_lv_mt",
                "frm_next", "frm_Props", "btn_add", "frm_reddot", "ic_Props_01", "ic_Props_02", "ic_Props_03", "ic_setting"
            };

            map["Common"] = new[]
            {
                "btn_claim", "btn_close", "btn_green", "btn_yes", "ic_ad", "moneybg", "frm_tipsbg", "frm_tips",
                "title_tips", "frm_link", "jiantou", "finish", "ic_nowifi", "icon", "ic_coconut", "cash_pile", "light_1"
            };

            map["Settings"] = new[] { "frm_prop", "ic_music", "ic_sound", "ic_shock", "ic_policy", "ic_term", "line_red", "separator_line" };
            map["PopupsReward"] = new[] { "frm_reward", "light", "frm_title", "frm_levelup", "10x", "underline" };
            map["PopupsResult"] = new[] { "frm_prop_3", "frm_re", "frm_moneytips", "loser", "money", "btn_restart", "btn_small", "btn_small2" };

            return map;
        }
    }
}
