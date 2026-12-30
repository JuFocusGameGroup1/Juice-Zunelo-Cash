using System;
using JuiceZuneloCash.Core.GlassSim;

namespace JuiceZuneloCash.Runtime.Board
{
    /// <summary>Pure C# helpers mapping GlassSimulation results to board business rules.</summary>
    public static class GlassBoardRules
    {
        public static float LaunchSpeedForTier(int tier)
        {
            return tier == 1 ? GlassTuning.Launch.Tier1Speed : GlassTuning.Launch.Speed;
        }

        public static bool IsVanishResult(in GlassFusionEvent evt)
        {
            return evt.ResultHandle == -1 && evt.ResultTier == 0;
        }

        public static int SessionResultingTier(in GlassFusionEvent evt)
        {
            return IsVanishResult(in evt) ? evt.SourceTier + 1 : evt.ResultTier;
        }

        /// <summary>
        /// Physical point of the collision ellipse for B's FootCenter given A's FootCenter (fcA).
        /// Matches kernel dx=(fcB-fcA)-fp.Shift and EllipseClearance a=HalfLength+Radius along X, b=Radius along Y:
        /// ellipse center in physics space = fcA + fp.Shift, point = center + (a*cos(theta), b*sin(theta)).
        /// </summary>
        public static GlassVec2 EvaluateCollisionEllipsePoint(GlassVec2 fcA, in PairFootprint fp, float theta)
        {
            return EvaluateCollisionEllipsePoint(fcA, in fp, 0f, theta);
        }

        /// <summary>Optional uniform semi-axis expansion (physics units) used only for fuseGap visual approximation.</summary>
        public static GlassVec2 EvaluateCollisionEllipsePoint(GlassVec2 fcA, in PairFootprint fp, float expandSemiAxes, float theta)
        {
            float a = fp.HalfLength + fp.Radius + expandSemiAxes;
            float b = fp.Radius + expandSemiAxes;
            float cx = fcA.X + fp.Shift.X;
            float cy = fcA.Y + fp.Shift.Y;
            return new GlassVec2(cx + a * MathF.Cos(theta), cy + b * MathF.Sin(theta));
        }
    }
}
