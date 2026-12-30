namespace JuiceZuneloCash.Core.GlassSim
{
    public struct GlassBody
    {
        public int Handle;
        public int Tier;
        public GlassVec2 Position;
        public GlassVec2 Velocity;
        public float Heft;
        public float Size;
        public float BaseBodyRadius;
        public float BaseRimRadius;
        public float BaseFootDepth;
        public float BasePackDepth;
        public float BaseEdgeReach;
        public float BaseFarReach;
        public float Growth;
        public bool GrowthHeld;
        public GlassVec2 FootShift;
        public float FuseCooldown;
        public bool Retired;
        public bool IsBomb;
        public bool NoFuse;
        public bool InFlight;
        public bool FromLauncher;
        public int RicochetsLeft;
        public byte Ending;
        public int ChainHop;
        public float RecoilSlideTime;
        public byte Set;
        public float CapsuleHalfSegX;
        public float CapsuleHalfSegY;
        public float CapsuleRadius;
        public GlassVec2 CapsuleOffset;

        public float BodyRadius => BaseBodyRadius * Growth;
        public float RimRadius => BaseRimRadius * Growth;
        public float FootDepth => BaseFootDepth * Growth;
        public float PackDepth => BasePackDepth * Growth;
        public float EdgeReach => BaseEdgeReach * Growth;
        public float FarReach => BaseFarReach * Growth;
        public GlassVec2 FootCenter => Position + FootShift;
        public float BottomEdgeY => FootCenter.Y - FootDepth;
        public float TopEdgeY => FootCenter.Y + FootDepth;

        public static GlassVec2 FootShiftForTier(int tier)
        {
            GlassTierDefinition def = GlassTierCatalog.Get(tier);
            return def.MeasuredBaked && GlassTierCatalog.OwnArtFootprints ? def.MeasuredFootShift : def.FootShift;
        }

        public static GlassBody Create(int handle, int tier, GlassVec2 position, GlassVec2 velocity, float growth)
        {
            GlassTierDefinition def = GlassTierCatalog.Get(tier);
            bool measured = def.MeasuredBaked && GlassTierCatalog.OwnArtFootprints;
            float bodyRadius = measured ? def.MeasuredBodyRadius : def.BodyRadius;
            float rimRadius = measured ? def.MeasuredRimRadius : def.RimRadius;
            float footDepth = (measured && def.MeasuredFootDepth > 0f)
                ? def.MeasuredFootDepth
                : (def.FootDepthOverride > 0f
                    ? def.FootDepthOverride
                    : def.FootDepth * GlassTuning.Table.FarEdgeDepthScale);
            float edgeReach = (measured && def.MeasuredEdgeReach > 0f) ? def.MeasuredEdgeReach : def.EdgeReach;
            GlassVec2 footShift = FootShiftForTier(tier);

            return new GlassBody
            {
                Handle = handle,
                Tier = tier,
                Position = position,
                Velocity = velocity,
                Heft = def.Heft,
                Size = 1f,
                BaseBodyRadius = bodyRadius * GlassTuning.Fusion.BodyRadiusBoost,
                BaseRimRadius = rimRadius * GlassTuning.Fusion.RimRadiusBoost,
                BaseFootDepth = footDepth,
                BasePackDepth = footDepth * GlassTuning.Fusion.FootDepthBoost * def.PackDepthScale,
                BaseEdgeReach = edgeReach,
                BaseFarReach = def.FarReach,
                Growth = growth,
                GrowthHeld = false,
                FootShift = footShift,
                FuseCooldown = 0f,
                Retired = false,
                IsBomb = tier == 17,
                NoFuse = false,
                InFlight = false,
                FromLauncher = false,
                RicochetsLeft = GlassTuning.Shooter.MaxRicochets,
                Ending = 0,
                ChainHop = 0,
                RecoilSlideTime = 0f,
                Set = 0
            };
        }
    }
}
