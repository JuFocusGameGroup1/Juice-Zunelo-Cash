using UnityEngine;

namespace JuiceZuneloCash.Runtime.Board
{
    public static class MergeVfxPalette
    {
        private static readonly Color[] TierColors =
        {
            new Color(0.066667f, 0.450980f, 0.949020f, 1.000000f),
            new Color(0.835294f, 0.070588f, 0.070588f, 1.000000f),
            new Color(0.650980f, 0.901961f, 0.062745f, 1.000000f),
            new Color(0.917647f, 0.843137f, 0.062745f, 1.000000f),
            new Color(0.388235f, 0.254902f, 0.886275f, 1.000000f),
            new Color(1.000000f, 0.258824f, 0.003922f, 1.000000f),
            new Color(0.043137f, 0.631373f, 0.054902f, 1.000000f),
            new Color(0.949020f, 0.203922f, 0.474510f, 1.000000f),
            new Color(0.180392f, 0.925490f, 0.776471f, 1.000000f),
            new Color(0.937255f, 0.450980f, 0.086275f, 1.000000f),
            new Color(0.949020f, 0.192157f, 0.494118f, 1.000000f),
            new Color(0.807843f, 0.066667f, 0.584314f, 1.000000f),
            new Color(0.949020f, 0.662745f, 0.066667f, 1.000000f),
            new Color(0.494118f, 0.121569f, 0.937255f, 1.000000f),
            new Color(0.270588f, 0.160784f, 0.937255f, 1.000000f),
            new Color(0.074510f, 0.572549f, 0.929412f, 1.000000f),
        };

        public static Color Get(int tier)
        {
            int index = Mathf.Clamp(tier, 1, TierColors.Length) - 1;
            return TierColors[index];
        }
    }
}
