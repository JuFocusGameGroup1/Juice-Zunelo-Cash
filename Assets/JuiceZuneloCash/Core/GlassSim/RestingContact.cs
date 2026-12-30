namespace JuiceZuneloCash.Core.GlassSim
{
    public struct RestingContact
    {
        public int SlotA;
        public int SlotB;
        public long Key;
        public GlassVec2 Normal;
        public float Target;
        public float InvHeftSum;
        public float Friction;
        public float NormalImpulse;
        public float TangentImpulse;
        public bool Fuses;
        public GlassVec2 FusionPoint;
        public PairFootprint Footprint;
        public GlassVec2 SegHalfA;
        public GlassVec2 SegHalfB;
        public float RadiusSum;
        public int EdgeIndex;
    }
}
