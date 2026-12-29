using System;
using System.Collections.Generic;
using UnityEngine;

namespace JuiceZuneloCash.Runtime.Art
{
    /// <summary>
    /// Name → Sprite lookup over the slices in Assets/JuiceZuneloCash/Art/Sprites. The asset is
    /// generated and kept up to date by GameArtBuilder (editor), so no sprite has to live in a
    /// Resources folder. Design space: every slice is exported @2x at 200 PPU, i.e. the artboard is
    /// 540×1080 design pixels and one design pixel is 0.01 world units. Screen layouts follow the
    /// mockups in ~/Downloads/NEW2048 (1080×2160 = 2× the artboard).
    /// </summary>
    [CreateAssetMenu(fileName = "GameArt", menuName = "Juice Zunelo Cash/Game Art")]
    public sealed class GameArt : ScriptableObject
    {
        public const float DesignWidth = 540f;
        public const float DesignHeight = 1080f;

        public const string GameBackground = "bg_game";
        public const string LoadingBackground = "bg_1";

        /// <summary>Stretched copy behind the game background that fills whatever the camera shows beyond the artboard.</summary>
        public const string CoverBackground = "bg_1";
        public const string FailLine = "deadline";
        public const string AimLine = "line";
        public const string CupShadow = "cup_shadow";
        public const string Explosion = "explosion_range";
        public const string Logo = "logo";
        public const string CashIcon = "cash_icon";
        public const string LevelBadge = "frm_lv_nm";
        public const string LevelTargetBadge = "frm_lv_mt";
        public const string StarCoin = "badge";
        public const string LevelPill = "lvbg";
        public const string ChainTray = "frm_juicerecord";
        public const string Chevron = "jiantou";
        public const string OffSlash = "line_red";
        public const string Checkbox = "checkbox";
        public const string CheckMark = "check_mark";
        public const string Underline = "underline";
        public const string NoConnection = "ic_nowifi";
        public const string LuckyChick = "loser";
        public const string Money = "money";
        public const string Glow = "light";
        public const string TenX = "10x";

        public const string FrameReward = "frm_reward";
        public const string FrameProp = "frm_prop";
        public const string FramePropTall = "frm_prop_3";
        public const string FrameLevelUp = "frm_levelup";
        public const string FramePlain = "frm_re";
        public const string FrameTips = "frm_moneytips";
        public const string FrameTitleCongratulations = "frm_title";
        public const string BannerTitleTips = "title_tips";
        public const string BarTips = "frm_tipsbg";
        public const string RowRecord = "frm_juicerecord";
        public const string RowLink = "frm_link";
        public const string BubbleSpeech = "frm_tips";
        public const string CardTips = "frm_levelup";

        public const string ButtonClaim = "btn_claim";
        public const string ButtonGreen = "btn_green";
        public const string ButtonRestart = "btn_restart";
        public const string ButtonSmall = "btn_small";
        public const string ButtonSmallYellow = "btn_small2";
        public const string ButtonWithdraw = "btn_withdraw";
        public const string ButtonYes = "btn_yes";
        public const string ButtonClose = "btn_close";
        public const string ButtonAdd = "btn_add";
        public const string IconAd = "ic_ad";
        public const string IconSetting = "ic_setting";

        public static readonly string[] ItemIcons = { "ic_Props_01", "ic_Props_02", "ic_Props_03" };

        public static readonly string[] SettingIcons = { "ic_music", "ic_sound", "ic_shock" };

        [Serializable]
        public sealed class Entry
        {
            public string Name;
            public Sprite Sprite;
        }

        [SerializeField] private List<Entry> _entries = new List<Entry>();

        /// <summary>Large cup slices (cup_01 … cup_16; <c>_s</c> icon, <c>_uc</c> silhouette).</summary>
        [SerializeField] private string[] _cupNames =
        {
            "cup_01", "cup_02", "cup_03", "cup_04", "cup_05", "cup_06", "cup_07", "cup_08",
            "cup_09", "cup_10", "cup_11", "cup_12", "cup_13", "cup_14", "cup_15", "cup_16",
        };

        private Dictionary<string, Sprite> _lookup;

        public int Count => _entries.Count;

        /// <summary>Editor-side view used to detect changes in the slices folder.</summary>
        public IReadOnlyList<Entry> Entries => _entries;

        public void SetEntries(List<Entry> entries)
        {
            _entries = entries ?? new List<Entry>();
            _lookup = null;
        }

        public Sprite Get(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return null;
            }

            if (_lookup == null || _lookup.Count != _entries.Count)
            {
                _lookup = new Dictionary<string, Sprite>(_entries.Count);
                foreach (Entry entry in _entries)
                {
                    if (!string.IsNullOrEmpty(entry.Name) && entry.Sprite != null && !_lookup.ContainsKey(entry.Name))
                    {
                        _lookup[entry.Name] = entry.Sprite;
                    }
                }
            }

            Sprite sprite;
            return _lookup.TryGetValue(name, out sprite) ? sprite : null;
        }

        public bool Has(string name)
        {
            return Get(name) != null;
        }

        /// <summary>Cup as it appears on the table.</summary>
        public Sprite Cup(int tier)
        {
            int index = tier - 1;
            return index >= 0 && index < _cupNames.Length ? Get(_cupNames[index]) : null;
        }

        /// <summary>合成链展示: coloured icon when unlocked, orange silhouette (<c>_uc</c>) when not.</summary>
        public Sprite CupIcon(int tier, bool unlocked)
        {
            int index = tier - 1;
            return index >= 0 && index < _cupNames.Length ? Get(_cupNames[index] + (unlocked ? "_s" : "_uc")) : null;
        }

        public Sprite ItemIcon(int itemIndex)
        {
            return itemIndex >= 0 && itemIndex < ItemIcons.Length ? Get(ItemIcons[itemIndex]) : null;
        }

        /// <summary>Size of a sprite in design pixels (texture pixels ÷ pixelsPerUnit × 100).</summary>
        public static Vector2 DesignSize(Sprite sprite)
        {
            return sprite != null ? sprite.rect.size * 100f / sprite.pixelsPerUnit : Vector2.zero;
        }
    }
}
