namespace JuiceZuneloCash.Core.GlassSim
{
    public struct PairFootprint
    {
        public float HalfLength;
        public float Radius;
        public GlassVec2 Shift;
        public int PolarAB;
        public int PolarBA;
        public float ShareA;
        public float ShareB;
        public float PolarScale;
        public float PolarGap;
        public bool KeepsApart;

        public bool HasPolar => PolarAB >= 0 && PolarBA >= 0;
    }
}
