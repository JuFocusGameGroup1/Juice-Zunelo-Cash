using System;

namespace JuiceZuneloCash.Core.GlassSim
{
    public partial class GlassSimulation
    {
        public GlassCollisionMode CollisionMode { get; set; } = GlassCollisionMode.PairFootprint;

        /// <summary><0 uses GlassTuning.Fusion.FuseGap; >=0 overrides fuse gap in physics units.</summary>
        public float FuseGapOverride { get; set; } = -1f;

        public float EffectiveFuseGap
        {
            get
            {
                float ov = FuseGapOverride;
                return ov >= 0f ? ov : GlassTuning.Fusion.FuseGap;
            }
        }

        /// <summary>
        /// Configures full-Growth base capsule fields (physical units) on an existing body. Safe inside Spawned callback.
        /// sizePhys is full size (width, height); half segment = max(0, (sizeX-sizeY)/2) horizontal, else vertical.
        /// </summary>
        public bool ConfigureCapsule(int handle, float offsetPhysX, float offsetPhysY, float sizePhysX, float sizePhysY)
        {
            if (!_slotByHandle.TryGetValue(handle, out int slot)) return false;
            GlassBody b = _bodies[slot];
            b = ConfigureCapsuleBody(in b, offsetPhysX, offsetPhysY, sizePhysX, sizePhysY);
            _bodies[slot] = b;
            _stateVersion++;
            _restCandidate = false;
            return true;
        }

        public static GlassBody ConfigureCapsuleBody(in GlassBody body, float offsetPhysX, float offsetPhysY, float sizePhysX, float sizePhysY)
        {
            GlassBody b = body;
            float sx = MathF.Max(0f, sizePhysX);
            float sy = MathF.Max(0f, sizePhysY);
            if (sx >= sy)
            {
                b.CapsuleHalfSegX = 0.5f * (sx - sy);
                b.CapsuleHalfSegY = 0f;
                b.CapsuleRadius = 0.5f * sy;
            }
            else
            {
                b.CapsuleHalfSegX = 0f;
                b.CapsuleHalfSegY = 0.5f * (sy - sx);
                b.CapsuleRadius = 0.5f * sx;
            }
            b.CapsuleOffset = new GlassVec2(offsetPhysX, offsetPhysY);
            return b;
        }

        public GlassVec2 GetCapsuleCenter(in GlassBody b)
        {
            return new GlassVec2(b.Position.X + b.CapsuleOffset.X * b.Growth, b.Position.Y + b.CapsuleOffset.Y * b.Growth);
        }

        public void GetCapsuleGeometry(in GlassBody b, out GlassVec2 center, out GlassVec2 segHalf, out float radius)
        {
            center = GetCapsuleCenter(in b);
            segHalf = new GlassVec2(b.CapsuleHalfSegX * b.Growth, b.CapsuleHalfSegY * b.Growth);
            radius = MathF.Max(0f, b.CapsuleRadius * b.Growth);
        }

        public float GetBottomEdgeY(in GlassBody b)
        {
            if (CollisionMode != GlassCollisionMode.Capsule) return b.BottomEdgeY;
            float centerY = b.Position.Y + b.CapsuleOffset.Y * b.Growth;
            float segY = b.CapsuleHalfSegY * b.Growth;
            float r = MathF.Max(0f, b.CapsuleRadius * b.Growth);
            return centerY - (MathF.Abs(segY) + r);
        }

        public float GetTopEdgeY(in GlassBody b)
        {
            if (CollisionMode != GlassCollisionMode.Capsule) return b.TopEdgeY;
            float centerY = b.Position.Y + b.CapsuleOffset.Y * b.Growth;
            float segY = b.CapsuleHalfSegY * b.Growth;
            float r = MathF.Max(0f, b.CapsuleRadius * b.Growth);
            return centerY + (MathF.Abs(segY) + r);
        }

        public float ComputePairClearance(in GlassBody a, in GlassBody b, out GlassVec2 normal)
        {
            if (CollisionMode == GlassCollisionMode.Capsule)
            {
                GetCapsuleGeometry(in a, out GlassVec2 ca, out GlassVec2 segA, out float ra);
                GetCapsuleGeometry(in b, out GlassVec2 cb, out GlassVec2 segB, out float rb);
                return FootprintMath.CapsuleClearance(ca, segA, cb, segB, ra + rb, out normal);
            }

            GetPairScales(a.Tier, b.Tier, out float ws, out float hs);
            PairFootprint fp = PairShape.Compute(in a, in b, ws, hs);
            GlassVec2 fa = a.FootCenter;
            GlassVec2 fb = b.FootCenter;
            float dx = (fb.X - fa.X) - fp.Shift.X;
            float dy = (fb.Y - fa.Y) - fp.Shift.Y;
            return FootprintMath.FootprintClearance(dx, dy, in fp, out normal);
        }

        private GlassVec2 GetCollisionAnchor(in GlassBody b)
        {
            return CollisionMode == GlassCollisionMode.Capsule ? GetCapsuleCenter(in b) : b.FootCenter;
        }

        private float GetBodyHalfExtentX(in GlassBody b)
        {
            if (CollisionMode != GlassCollisionMode.Capsule)
            {
                float scale = b.IsBomb ? GlassTuning.Fusion.BombFootprintScale : 1f;
                // Conservative broadphase upper bound: pair width scale is mean of two tier scales, which never exceeds
                // the sum of each body's own tier-scaled bound (each factor is >= 1 and >= that body's tier multiplier).
                return scale * b.Growth * b.Size * TierMaxReach[b.Tier - 1] * MathF.Max(1f, PairWidthScale * GetTierScale(b.Tier, true));
            }
            float r = MathF.Max(0f, b.CapsuleRadius * b.Growth);
            return MathF.Abs(b.CapsuleHalfSegX * b.Growth) + r;
        }

        private float GetBodyHalfExtentY(in GlassBody b)
        {
            if (CollisionMode != GlassCollisionMode.Capsule) return MathF.Max(0.02f, b.PackDepth);
            float r = MathF.Max(0f, b.CapsuleRadius * b.Growth);
            return MathF.Abs(b.CapsuleHalfSegY * b.Growth) + r;
        }


        // Exact per-edge push target anchor for walls. PairFootprint uses Table.PushInside; Capsule uses exact support margins per edge.
        private GlassVec2 ComputeInsideAnchor(in GlassBody b)
        {
            GlassVec2 anchor = GetCollisionAnchor(in b);
            if (CollisionMode != GlassCollisionMode.Capsule)
            {
                GetTableReaches(in b, out float side, out float depth, out float far);
                return Table.PushInside(anchor, side, depth, far);
            }

            for (int e = 0; e < 4; e++)
            {
                float margin = WallMargin(in b, e);
                float push = margin - Table.DepthBehindEdge(anchor, e);
                if (push > 0f) anchor += push * Table.InwardNormal[e];
            }
            return anchor;
        }

        private float MinInsideClearance(in GlassBody b)
        {
            GlassVec2 anchor = GetCollisionAnchor(in b);
            if (CollisionMode != GlassCollisionMode.Capsule)
            {
                GetTableReaches(in b, out float side, out float depth, out float far);
                return Table.MinClearance(anchor, side, depth, far);
            }

            float min = float.MaxValue;
            for (int e = 0; e < 4; e++)
            {
                float c = Table.DepthBehindEdge(anchor, e) - WallMargin(in b, e);
                if (c < min) min = c;
            }
            return min;
        }
    }
}
