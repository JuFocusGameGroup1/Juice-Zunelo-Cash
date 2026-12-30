namespace JuiceZuneloCash.Core.GlassSim
{
    public class TableGeometry
    {
        public readonly GlassVec2[] Corners;
        public readonly GlassVec2[] EdgeStart;
        public readonly GlassVec2[] EdgeDir;
        public readonly float[] EdgeLength;
        public readonly GlassVec2[] InwardNormal;
        public readonly int FarEdge = 0;
        public readonly int NearEdge = 2;

        public TableGeometry(GlassVec2 farLeft, GlassVec2 farRight, GlassVec2 nearRight, GlassVec2 nearLeft)
        {
            Corners = new[] { farLeft, farRight, nearRight, nearLeft };
            EdgeStart = new GlassVec2[4];
            EdgeDir = new GlassVec2[4];
            EdgeLength = new float[4];
            InwardNormal = new GlassVec2[4];

            for (int i = 0; i < 4; i++)
            {
                GlassVec2 start = Corners[i];
                GlassVec2 delta = Corners[(i + 1) & 3] - start;
                float len = delta.Length;
                GlassVec2 dir = GlassMath.SafeNormalize(delta);
                EdgeStart[i] = start;
                EdgeDir[i] = dir;
                EdgeLength[i] = len;
                InwardNormal[i] = new GlassVec2(dir.Y, -dir.X);
            }
        }

        public static TableGeometry CreateDefault()
        {
            return new TableGeometry(
                new GlassVec2(-6.24f, 8.50f),
                new GlassVec2(6.36f, 8.42f),
                new GlassVec2(9.22f, -10.57f),
                new GlassVec2(-9.08f, -10.52f));
        }

        public bool IsDepthEdge(int e) => e == 0 || e == 2;
        public bool IsSideRail(int e) => e == 1 || e == 3;

        public float DepthBehindEdge(GlassVec2 p, int e)
        {
            return GlassVec2.Dot(p - EdgeStart[e], InwardNormal[e]);
        }

        public GlassVec2 PushInside(GlassVec2 p, float sideReach, float depthReach, float farReach)
        {
            for (int e = 0; e < 4; e++)
            {
                float reach = e == 0 ? farReach : (e == 2 ? depthReach : sideReach);
                float push = reach - DepthBehindEdge(p, e);
                if (push > 0f)
                {
                    p += push * InwardNormal[e];
                }
            }
            return p;
        }

        public float MinClearance(GlassVec2 p, float sideReach, float depthReach, float farReach)
        {
            float min = float.MaxValue;
            for (int e = 0; e < 4; e++)
            {
                float reach = e == 0 ? farReach : (e == 2 ? depthReach : sideReach);
                float c = DepthBehindEdge(p, e) - reach;
                if (c < min)
                {
                    min = c;
                }
            }
            return min;
        }

        public float ProjectOnEdge(GlassVec2 p, int e)
        {
            return GlassVec2.Dot(p - EdgeStart[e], EdgeDir[e]);
        }

        public bool OnEdgeSegment(GlassVec2 p, int e)
        {
            float t = ProjectOnEdge(p, e);
            return t >= -0.5f && t <= EdgeLength[e] + 0.5f;
        }

        public bool NearAnyCorner(GlassVec2 p, float cornerReach)
        {
            float rSq = cornerReach * cornerReach;
            for (int i = 0; i < 4; i++)
            {
                GlassVec2 d = p - Corners[i];
                if (d.X * d.X + d.Y * d.Y <= rSq)
                {
                    return true;
                }
            }
            return false;
        }

        public float EdgeRim(in GlassBody b, int edge)
        {
            return edge == FarEdge ? b.FarReach : b.EdgeReach;
        }
    }
}
