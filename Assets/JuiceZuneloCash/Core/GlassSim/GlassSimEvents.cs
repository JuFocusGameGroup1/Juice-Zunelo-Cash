namespace JuiceZuneloCash.Core.GlassSim
{
    public struct GlassFusionEvent
    {
        public int SourceTier;
        public int ResultTier;
        public GlassVec2 Point;
        public int ResultHandle;
        public int HandleA;
        public int HandleB;
    }

    public struct GlassSpawnEvent
    {
        public int Handle;
        public int Tier;
        public GlassVec2 Position;
        public float Growth;
        public bool FromLauncher;
    }

    public struct GlassRemoveEvent
    {
        public GlassVec2? FusionPoint;
        public int Handle;
        public int Tier;
        public GlassVec2 Position;
    }
}
