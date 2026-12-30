using System;

namespace JuiceZuneloCash.Core.GlassSim
{
    public partial class GlassSimulation
    {
        public void ApplySlideDecay(float dt)
        {
            float flightDecay = MathF.Pow(FlightDecayBase, dt);
            float slideDecay = MathF.Pow(SlideDecayBase, dt);
            float cornerDecay = MathF.Pow(GlassTuning.Table.CornerCalm, dt);
            float restSpeedSq = GlassTuning.Slide.RestSpeed * GlassTuning.Slide.RestSpeed;
            float cap = GlassTuning.Slide.SpeedCap;
            float capSq = cap * cap;

            for (int i = 0; i < _count; i++)
            {
                GlassBody b = _bodies[i];
                if (b.Retired || b.GrowthHeld) continue;

                float vx = b.Velocity.X;
                float vy = b.Velocity.Y;
                float speedCap = b.InFlight ? float.MaxValue : cap;
                float decay = b.InFlight ? flightDecay : slideDecay;

                float vSq = vx * vx + vy * vy;
                if (speedCap < float.MaxValue && vSq > capSq && vSq > 0f)
                {
                    float s = cap / MathF.Sqrt(vSq);
                    vx *= s;
                    vy *= s;
                }

                vx *= decay;
                vy *= decay;

                if (vx * vx + vy * vy < restSpeedSq)
                {
                    if (vx != 0f || vy != 0f)
                    {
                        vx = 0f;
                        vy = 0f;
                        _stateVersion++;
                    }
                }
                else if (cornerDecay != 1f)
                {
                    GlassVec2 fc = new GlassVec2(b.Position.X + b.FootShift.X, b.Position.Y + b.FootShift.Y);
                    if (Table.NearAnyCorner(fc, GlassTuning.Table.CornerReach))
                    {
                        vx *= cornerDecay;
                        vy *= cornerDecay;
                    }
                }

                b.Velocity = new GlassVec2(vx, vy);
                _bodies[i] = b;
            }
        }
    }
}
