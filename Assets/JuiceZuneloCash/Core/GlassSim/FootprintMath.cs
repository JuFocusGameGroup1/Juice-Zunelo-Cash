using System;

namespace JuiceZuneloCash.Core.GlassSim
{
    public static class FootprintMath
    {
        public static float CapsuleClearance(float dx, float dy, float halfLen, float radius, out GlassVec2 normal)
        {
            float t = GlassMath.Clamp(dx, -halfLen, halfLen);
            float ex = dx - t;
            float d = MathF.Sqrt(ex * ex + dy * dy);
            normal = d <= 1e-6f ? new GlassVec2(0f, 0f) : new GlassVec2(ex / d, dy / d);
            return d - radius;
        }

        public static float EllipseClearance(float dx, float dy, float a, float b, out GlassVec2 normal)
        {
            a = MathF.Max(a, 1e-4f);
            b = MathF.Max(b, 1e-4f);
            float u = dx / a;
            float v = dy / b;
            float gu = u / a;
            float gv = v / b;
            float g = MathF.Sqrt(gu * gu + gv * gv);
            if (g > 1e-12f)
            {
                normal = new GlassVec2(gu / g, gv / g);
                return (u * u + v * v - 1f) / (2f * g);
            }
            normal = new GlassVec2(0f, 0f);
            return -MathF.Min(a, b);
        }


        /// <summary>
        /// Clearance between two capsules (line segments thickened by radiusSum). normal points from A to B.
        /// Pure struct locals, zero allocation. Falls back to normal (0,1) when closest points coincide.
        /// </summary>
        public static float CapsuleClearance(GlassVec2 centerA, GlassVec2 segHalfA, GlassVec2 centerB, GlassVec2 segHalfB, float radiusSum, out GlassVec2 normal)
        {
            // Segments p1..q1 (A) and p2..q2 (B): standard closest-points-on-segments (Ericson).
            float uX = 2f * segHalfA.X;
            float uY = 2f * segHalfA.Y;
            float vX = 2f * segHalfB.X;
            float vY = 2f * segHalfB.Y;
            float wx = centerA.X - segHalfA.X - (centerB.X - segHalfB.X);
            float wy = centerA.Y - segHalfA.Y - (centerB.Y - segHalfB.Y);

            float a = uX * uX + uY * uY;
            float b = uX * vX + uY * vY;
            float c = vX * vX + vY * vY;
            float d = uX * wx + uY * wy;
            float e = vX * wx + vY * wy;
            float D = a * c - b * b;

            float sN, sD = D, tN, tD = D;
            if (D < 1e-8f)
            {
                sN = 0f;
                sD = 1f;
                tN = e;
                tD = c;
            }
            else
            {
                sN = b * e - c * d;
                tN = a * e - b * d;
                if (sN < 0f)
                {
                    sN = 0f;
                    tN = e;
                    tD = c;
                }
                else if (sN > sD)
                {
                    sN = sD;
                    tN = e + b;
                    tD = c;
                }
            }

            if (tN < 0f)
            {
                tN = 0f;
                if (-d < 0f) sN = 0f;
                else if (-d > a) sN = sD;
                else { sN = -d; sD = a; }
            }
            else if (tN > tD)
            {
                tN = tD;
                if (-d + b < 0f) sN = 0f;
                else if (-d + b > a) sN = sD;
                else { sN = -d + b; sD = a; }
            }

            float sc = sD > 1e-12f ? GlassMath.Clamp01(sN / sD) : 0f;
            float tc = tD > 1e-12f ? GlassMath.Clamp01(tN / tD) : 0f;

            float cax = centerA.X - segHalfA.X + uX * sc;
            float cay = centerA.Y - segHalfA.Y + uY * sc;
            float cbx = centerB.X - segHalfB.X + vX * tc;
            float cby = centerB.Y - segHalfB.Y + vY * tc;

            float vx = cbx - cax;
            float vy = cby - cay;
            float dist = MathF.Sqrt(vx * vx + vy * vy);
            if (dist > 1e-6f)
            {
                normal = new GlassVec2(vx / dist, vy / dist);
            }
            else
            {
                normal = new GlassVec2(0f, 1f);
            }
            return dist - radiusSum;
        }

        public static float FootprintClearance(float dx, float dy, in PairFootprint fp, out GlassVec2 normal)
        {
            float c = EllipseClearance(dx, dy, fp.HalfLength + fp.Radius, fp.Radius, out normal);
            if (fp.HasPolar)
            {
                // Reserved for the art polar-contact table (PolarClearance); unused for the default pairContact catalog.
            }
            return c;
        }
    }
}
