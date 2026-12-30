using System;

namespace JuiceZuneloCash.Core.GlassSim
{
    public static class PairShape
    {
        // Reach weighting verified against ARM64 PairShape (VA 0x6fb83a0, instructions 0x6fb861c..0x6fb8694).
        public static PairFootprint Compute(in GlassBody a, in GlassBody b, float widthScale = 1f, float heightScale = 1f)
        {
            float scaleA = a.IsBomb ? GlassTuning.Fusion.BombFootprintScale : 1f;
            float scaleB = b.IsBomb ? GlassTuning.Fusion.BombFootprintScale : 1f;
            float baseDepth = scaleA * a.PackDepth + scaleB * b.PackDepth;
            baseDepth = MathF.Max(0.02f, baseDepth);

            int tiers = GlassTierCatalog.PairContactTiers;
            GlassVec2[] contacts = GlassTierCatalog.ActivePairContact;
            GlassVec2 reachAB = contacts[(a.Tier - 1) * tiers + (b.Tier - 1)];
            GlassVec2 reachBA = contacts[(b.Tier - 1) * tiers + (a.Tier - 1)];

            float mid;
            float shift;
            float halfLength;
            float radius;

            if (reachAB.X + reachAB.Y > 0.01f && reachBA.X + reachBA.Y > 0.01f)
            {
                float sA = a.Growth * a.Size;
                float sB = b.Growth * b.Size;
                float w1 = scaleA * sA * reachAB.X + scaleB * sB * reachAB.Y;
                float w2 = scaleB * sB * reachBA.X + scaleA * sA * reachBA.Y;
                mid = (w1 + w2) * 0.5f;
                shift = (w1 - w2) * 0.5f;
                radius = baseDepth;
                halfLength = MathF.Max(0f, mid - radius);
            }
            else
            {
                float rA = MathF.Max(0f, a.BodyRadius - a.PackDepth);
                float rB = MathF.Max(0f, b.BodyRadius - b.PackDepth);
                mid = 0f;
                shift = 0f;
                radius = MathF.Max(0.02f, scaleA * rA + scaleB * rB);
                halfLength = 0f;
            }

            float pairGap = GlassTuning.Fusion.PairGap * 0.5f * (a.Growth + b.Growth);
            radius = MathF.Max(0.02f, radius + pairGap);

            float aScaled = (halfLength + radius) * MathF.Max(0.05f, widthScale);
            float bScaled = radius * MathF.Max(0.05f, heightScale);
            float scaledRadius = MathF.Max(0.02f, bScaled);
            float scaledHalfLength = MathF.Max(0f, aScaled - scaledRadius);

            return new PairFootprint
            {
                HalfLength = scaledHalfLength,
                Radius = scaledRadius,
                Shift = new GlassVec2(shift, 0f),
                PolarAB = -1,
                PolarBA = -1,
                ShareA = 0f,
                ShareB = 0f,
                PolarScale = 1f,
                PolarGap = pairGap,
                KeepsApart = false
            };
        }
    }
}
