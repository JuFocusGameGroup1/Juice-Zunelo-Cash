namespace JuiceZuneloCash.Core.GlassSim
{
    public struct ContactHit
    {
        public int FirstHandle;
        public int SecondHandle;
        public float Moment;
        public GlassVec2 Normal;
        public GlassVec2 Point;
        public bool AgainstWall;
        public int EdgeIndex;
        public bool Ricochet;
        public float ApproachSpeed;
        public float Bounce;
    }

    public struct GlassContactEvent
    {
        public int Handle;
        public int EdgeIndex;
        public GlassVec2 Normal;
        public GlassVec2 Point;
        public float ApproachSpeed;
    }
}
