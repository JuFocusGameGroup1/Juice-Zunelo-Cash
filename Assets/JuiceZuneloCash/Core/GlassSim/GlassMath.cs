using System;

namespace JuiceZuneloCash.Core.GlassSim
{
    public static class GlassMath
    {
        public static float Clamp(float v, float min, float max)
        {
            if (v < min) return min;
            if (v > max) return max;
            return v;
        }

        public static float Clamp01(float v) => Clamp(v, 0f, 1f);

        public static float Max(float a, float b) => MathF.Max(a, b);
        public static float Min(float a, float b) => MathF.Min(a, b);
        public static int Max(int a, int b) => Math.Max(a, b);
        public static int Min(int a, int b) => Math.Min(a, b);
        public static float Abs(float v) => MathF.Abs(v);
        public static float Sqrt(float v) => MathF.Sqrt(v);
        public static float Pow(float b, float p) => MathF.Pow(b, p);

        public static GlassVec2 SafeNormalize(GlassVec2 v)
        {
            float lenSq = v.X * v.X + v.Y * v.Y;
            if (lenSq <= 1e-12f)
            {
                return new GlassVec2(0f, 0f);
            }
            float inv = 1f / MathF.Sqrt(lenSq);
            return new GlassVec2(v.X * inv, v.Y * inv);
        }
    }
}
