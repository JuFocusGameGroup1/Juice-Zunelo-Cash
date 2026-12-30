using System;

namespace JuiceZuneloCash.Core.GlassSim
{
    public struct GlassVec2
    {
        public float X;
        public float Y;

        public GlassVec2(float x, float y)
        {
            X = x;
            Y = y;
        }

        public float Length => MathF.Sqrt(X * X + Y * Y);
        public float LengthSquared => X * X + Y * Y;

        public static GlassVec2 operator +(GlassVec2 a, GlassVec2 b) => new GlassVec2(a.X + b.X, a.Y + b.Y);
        public static GlassVec2 operator -(GlassVec2 a, GlassVec2 b) => new GlassVec2(a.X - b.X, a.Y - b.Y);
        public static GlassVec2 operator -(GlassVec2 a) => new GlassVec2(-a.X, -a.Y);
        public static GlassVec2 operator *(GlassVec2 a, float s) => new GlassVec2(a.X * s, a.Y * s);
        public static GlassVec2 operator *(float s, GlassVec2 a) => new GlassVec2(a.X * s, a.Y * s);
        public static GlassVec2 operator /(GlassVec2 a, float s) => new GlassVec2(a.X / s, a.Y / s);

        public static float Dot(GlassVec2 a, GlassVec2 b) => a.X * b.X + a.Y * b.Y;

        public static float Distance(GlassVec2 a, GlassVec2 b)
        {
            float dx = a.X - b.X;
            float dy = a.Y - b.Y;
            return MathF.Sqrt(dx * dx + dy * dy);
        }

        public GlassVec2 Normalize()
        {
            float lenSq = X * X + Y * Y;
            if (lenSq <= 1e-12f)
            {
                return new GlassVec2(0f, 0f);
            }
            float inv = 1f / MathF.Sqrt(lenSq);
            return new GlassVec2(X * inv, Y * inv);
        }

        public override string ToString() => $"({X}, {Y})";
    }
}
