namespace JuiceZuneloCash.Core.GlassSim
{
    public partial class GlassSimulation
    {
        public float LandingBounce { get; set; } = GlassTuning.Shooter.ImpactBounce;
        public float? BombLandingBounce { get; set; }
        public float LandingSpeedCap { get; set; } = GlassTuning.Shooter.ImpactSpeedCap;
        public float LandingGrip { get; set; } = GlassTuning.Shooter.ImpactGrip;
        public float RicochetKeepHeadOn { get; set; } = GlassTuning.Shooter.RicochetKeepHeadOn;
        public float RicochetKeepGlancing { get; set; } = GlassTuning.Shooter.RicochetKeepGlancing;
        public int MaxRicochets { get; set; } = GlassTuning.Shooter.MaxRicochets;
        public float WallGrip { get; set; } = GlassTuning.Table.WallGrip;
        public float FlightDecayBase { get; set; } = GlassTuning.Shooter.FlightDecayBase;
        public float SlideDecayBase { get; set; } = GlassTuning.Slide.DecayBase;
        public float RestSpeed { get; set; } = GlassTuning.Slide.RestSpeed;
        public float PairWidthScale { get; set; } = 1f;
        public float PairHeightScale { get; set; } = 1f;

        public float[] PairTierWidthScale = new float[16] { 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f };
        public float[] PairTierHeightScale = new float[16] { 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f };

        public void GetPairScales(int tierA, int tierB, out float ws, out float hs)
        {
            float gw = PairWidthScale > 0f ? PairWidthScale : 1f;
            float gh = PairHeightScale > 0f ? PairHeightScale : 1f;
            float wa = GetTierScaleOrOne(PairTierWidthScale, tierA);
            float wb = GetTierScaleOrOne(PairTierWidthScale, tierB);
            float ha = GetTierScaleOrOne(PairTierHeightScale, tierA);
            float hb = GetTierScaleOrOne(PairTierHeightScale, tierB);
            ws = gw * 0.5f * (wa + wb);
            hs = gh * 0.5f * (ha + hb);
        }

        public float GetTierScale(int tier, bool width)
        {
            return GetTierScaleOrOne(width ? PairTierWidthScale : PairTierHeightScale, tier);
        }

        private static float GetTierScaleOrOne(float[] arr, int tier)
        {
            if (arr == null || tier < 1 || tier > arr.Length) return 1f;
            float v = arr[tier - 1];
            return v > 0f ? v : 1f;
        }

        // Absolute speed guard after impulses from moving neighbours.
        private void LimitLandingSlide()
        {
            float cap = LandingSpeedCap;
            if (cap <= 0f) return;
            for (int i = 0; i < _count; i++)
            {
                ref GlassBody b = ref _bodies[i];
                if (b.Ending == 2 && !b.IsBomb && b.Velocity.LengthSquared > cap * cap)
                    b.Velocity *= cap / b.Velocity.Length;
            }
        }

        private float CapLandingApproach(float nx, float ny, float vn, int slotA, int slotB, out bool changed)
        {
            changed = false;
            float cap = LandingSpeedCap;
            if (!(cap > 0f) || vn >= 0f) return vn;

            GlassBody a = _bodies[slotA];
            GlassBody b = _bodies[slotB];
            bool flightA = a.InFlight || a.Ending == 2;
            bool flightB = b.InFlight || b.Ending == 2;
            if (!flightA && !flightB) return vn;

            float shareA = !flightA ? 0f : (flightB ? 0.5f : 1f);
            // Preserve the incidence angle before solving the mass-weighted impulse.
            // Capping only the normal makes a slightly off-centre hit slide like a graze.
            GlassVec2 approach = a.IsBomb || b.IsBomb
                ? new GlassVec2(-nx * vn, -ny * vn)
                : a.Velocity - b.Velocity;
            if (approach.LengthSquared <= cap * cap) return vn;
            float keep = cap / approach.Length;
            GlassVec2 excess = approach * (1f - keep);
            _bodies[slotA].Velocity -= excess * shareA;
            _bodies[slotB].Velocity += excess * (1f - shareA);
            changed = true;
            return vn * keep;
        }

        private static float ComputeRestitutionTarget(float baseTarget, float clearance, float vnCapped, float bounce)
        {
            float target = baseTarget;
            if (clearance <= 0f && vnCapped < -GlassTuning.Contact.RestitutionThreshold)
            {
                float bounceTarget = -(bounce * vnCapped);
                if (bounceTarget > target) target = bounceTarget;
            }
            return target;
        }
    }
}
