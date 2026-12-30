using UnityEngine;

namespace JuiceZuneloCash.Runtime.Board
{
    public static class MergeVfxPalette
    {
        // Juice colours for GameArt cup_01 .. cup_16. Use the liquid, not the garnish or shell.
        private static readonly Color32[] TierColors =
        {
            new Color32( 13, 178, 251, 255), new Color32(244,  38,  71, 255),
            new Color32(255, 176,   8, 255), new Color32(158,  76, 247, 255),
            new Color32(248,  65, 145, 255), new Color32(255, 143,  43, 255),
            new Color32(255,  73, 179, 255), new Color32( 65, 147, 255, 255),
            new Color32( 12, 218, 161, 255), new Color32(255, 164,  96, 255),
            new Color32(210, 112, 250, 255), new Color32(255, 186,  71, 255),
            new Color32(  0, 194, 234, 255), new Color32(112, 214, 255, 255),
            new Color32(255,  84, 108, 255), new Color32(255, 168,   8, 255),
        };

        public static Color Get(int tier)
        {
            int index = Mathf.Clamp(tier, 1, TierColors.Length) - 1;
            return TierColors[index];
        }
    }
}
