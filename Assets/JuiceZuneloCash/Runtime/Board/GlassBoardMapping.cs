using JuiceZuneloCash.Core.GlassSim;

namespace JuiceZuneloCash.Runtime.Board
{
    /// <summary>
    /// Uniform similarity transform between GlassSimulation physics units and Unity world units:
    /// unity = physics * k + offset. Pure C# (GlassVec2 only) so mapping math is unit-testable off-Unity.
    /// </summary>
    public sealed class GlassBoardMapping
    {
        private readonly float _k;
        private readonly float _invK;
        private readonly GlassVec2 _offset;

        public GlassBoardMapping(float unityPerPhysics, GlassVec2 physicsAnchor, GlassVec2 unityAnchor)
        {
            _k = unityPerPhysics;
            _invK = unityPerPhysics != 0f ? 1f / unityPerPhysics : 0f;
            _offset = unityAnchor - physicsAnchor * _k;
        }

        public float UnityPerPhysics => _k;
        public float PhysicsPerUnity => _invK;
        public GlassVec2 Offset => _offset;

        public static GlassBoardMapping Compute(
            float unityTrayHeight,
            float unityTopWorldY,
            float unityCenterWorldX,
            GlassVec2 physicsFarMid,
            float physicsNearMidY)
        {
            float physicsHeight = physicsFarMid.Y - physicsNearMidY;
            float k = unityTrayHeight / physicsHeight;
            return new GlassBoardMapping(k, physicsFarMid, new GlassVec2(unityCenterWorldX, unityTopWorldY));
        }

        public static GlassBoardMapping FromTable(
            TableGeometry table,
            float unityTopWorldY,
            float unityBottomWallWorldY,
            float unityCenterWorldX)
        {
            GlassVec2 farMid = (table.Corners[0] + table.Corners[1]) * 0.5f;
            GlassVec2 nearMid = (table.Corners[3] + table.Corners[2]) * 0.5f;
            return Compute(unityTopWorldY - unityBottomWallWorldY, unityTopWorldY, unityCenterWorldX, farMid, nearMid.Y);
        }

        public static GlassBoardMapping CreateDefault()
        {
            TableGeometry table = TableGeometry.CreateDefault();
            const float designHeight = 1080f;
            const float pixelsPerUnit = 100f;
            float topWorldY = (designHeight - 330f) / pixelsPerUnit;
            float bottomWallWorldY = (designHeight - 890f) / pixelsPerUnit;
            float centerX = (45f + 495f) * 0.5f / pixelsPerUnit;
            return FromTable(table, topWorldY, bottomWallWorldY, centerX);
        }

        public GlassVec2 ToUnity(GlassVec2 physicsPoint) => physicsPoint * _k + _offset;

        public GlassVec2 ToPhysics(GlassVec2 unityPoint) => (unityPoint - _offset) * _invK;

        public GlassVec2 ToUnityDirection(GlassVec2 physicsDir) => physicsDir * _k;

        public GlassVec2 ToPhysicsDirection(GlassVec2 unityDir) => unityDir * _invK;

        public static GlassVec2 DesignPxToUnity(GlassVec2 designPx, float pixelsPerUnit, float designHeight)
        {
            return new GlassVec2(designPx.X / pixelsPerUnit, (designHeight - designPx.Y) / pixelsPerUnit);
        }

        public static GlassVec2 UnityToDesignPx(GlassVec2 unityPos, float pixelsPerUnit, float designHeight)
        {
            return new GlassVec2(unityPos.X * pixelsPerUnit, designHeight - unityPos.Y * pixelsPerUnit);
        }

        public TableGeometry BuildTableFromUnityCorners(GlassVec2 uFL, GlassVec2 uFR, GlassVec2 uNR, GlassVec2 uNL)
        {
            return new TableGeometry(ToPhysics(uFL), ToPhysics(uFR), ToPhysics(uNR), ToPhysics(uNL));
        }

        public TableGeometry BuildTableFromDesignCorners(
            GlassVec2 dFL, GlassVec2 dFR, GlassVec2 dNR, GlassVec2 dNL, float pixelsPerUnit, float designHeight)
        {
            return BuildTableFromUnityCorners(
                DesignPxToUnity(dFL, pixelsPerUnit, designHeight),
                DesignPxToUnity(dFR, pixelsPerUnit, designHeight),
                DesignPxToUnity(dNR, pixelsPerUnit, designHeight),
                DesignPxToUnity(dNL, pixelsPerUnit, designHeight));
        }

        public static bool IsTableQuadValid(TableGeometry table)
        {
            GlassVec2 center = (table.Corners[0] + table.Corners[1] + table.Corners[2] + table.Corners[3]) * 0.25f;
            for (int e = 0; e < 4; e++)
            {
                if (table.DepthBehindEdge(center, e) <= 0f) return false;
            }
            return true;
        }
    }
}
