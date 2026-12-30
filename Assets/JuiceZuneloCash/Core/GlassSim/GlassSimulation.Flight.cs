using System;

namespace JuiceZuneloCash.Core.GlassSim
{
    public partial class GlassSimulation
    {
        public int Launch(int tier, GlassVec2 position, GlassVec2 velocity, float growth = 1f)
        {
            return SpawnInternal(tier, position, velocity, growth, true, true);
        }

        public void RicochetOffTouchingRails()
        {
            float minSpeed = GlassTuning.Shooter.RicochetMinSpeed;
            float minSpeedSq = minSpeed * minSpeed;
            float toiFloor = GlassTuning.Contact.ToiFloor;

            for (int i = 0; i < _count; i++)
            {
                GlassBody b = _bodies[i];
                if (b.Retired || !b.InFlight || b.RicochetsLeft <= 0) continue;

                GlassVec2 v = b.Velocity;
                float speedSq = v.X * v.X + v.Y * v.Y;
                if (speedSq < minSpeedSq) continue;
                float speed = MathF.Sqrt(speedSq);
                GlassVec2 fc = GetCollisionAnchor(in b);

                for (int e = 0; e < 4; e++)
                {
                    if (!Table.IsSideRail(e)) continue;
                    GlassVec2 n = Table.InwardNormal[e];
                    float vn = GlassVec2.Dot(v, n);
                    if (vn >= 0f) continue;

                    float clearance = Table.DepthBehindEdge(fc, e) - WallMargin(in b, e);
                    if (clearance > toiFloor * speed + 0.001f) continue;
                    if (!Table.OnEdgeSegment(fc, e)) continue;

                    GlassVec2 nv = RicochetVelocity(v, e);
                    _bodies[i].Velocity = nv;
                    _bodies[i].RicochetsLeft = b.RicochetsLeft - 1 > 0 ? b.RicochetsLeft - 1 : 0;
                    _stateVersion++;
                    _restCandidate = false;

                    Action<GlassContactEvent> handler = Contact;
                    if (handler != null)
                    {
                        GlassContactEvent evt = default(GlassContactEvent);
                        evt.Handle = b.Handle;
                        evt.EdgeIndex = e;
                        evt.Normal = n;
                        evt.Point = new GlassVec2(fc.X - n.X * b.RimRadius, fc.Y - n.Y * b.RimRadius);
                        evt.ApproachSpeed = -vn;
                        handler(evt);
                    }
                    break;
                }
            }
        }

        public float RicochetKeepFor(GlassVec2 v, GlassVec2 n)
        {
            float speedSq = v.X * v.X + v.Y * v.Y;
            if (speedSq < 1e-12f) return 1f;
            float speed = MathF.Sqrt(speedSq);
            float cos = MathF.Abs(v.X * n.X + v.Y * n.Y) / speed;
            cos = GlassMath.Clamp01(cos);
            float sinSq = 1f - cos * cos;
            float sin = MathF.Sqrt(sinSq > 0f ? sinSq : 0f);
            float head = RicochetKeepHeadOn * cos;
            float glance = RicochetKeepGlancing * sin;
            return MathF.Sqrt(head * head + glance * glance);
        }

        public GlassVec2 RicochetVelocity(GlassVec2 v, int edge)
        {
            GlassVec2 n = Table.InwardNormal[edge];
            float vn = GlassVec2.Dot(v, n);
            GlassVec2 r = new GlassVec2(v.X - 2f * vn * n.X, v.Y - 2f * vn * n.Y);
            float vLen = v.Length;
            float rLen = r.Length;
            float keep = RicochetKeepFor(v, n);
            if (vLen < 1e-6f || rLen < 1e-6f) return new GlassVec2(0f, 0f);
            return r * ((vLen * keep) / rLen);
        }

        public void EndFlight(int slot, byte reason)
        {
            if (slot < 0 || slot >= _count) return;
            GlassBody b = _bodies[slot];
            if (!b.InFlight && b.Ending == 0) return;

            if (b.InFlight)
            {
                b.InFlight = false;
                b.RicochetsLeft = 0;
                _stateVersion++;
            }
            if (b.Ending < reason) b.Ending = reason;
            _bodies[slot] = b;
            _restCandidate = false;
        }

        partial void SettleEndedFlights()
        {
            float impactKeep = GlassTuning.Shooter.ImpactKeep;
            for (int i = 0; i < _count; i++)
            {
                GlassBody b = _bodies[i];
                if (b.Retired || b.Ending == 0) continue;
                if (b.Ending == 2)
                {
                    b.Velocity = new GlassVec2(b.Velocity.X * impactKeep, b.Velocity.Y * impactKeep);
                }
                b.Heft = GlassTierCatalog.Get(b.Tier).Heft;
                b.InFlight = false;
                b.Ending = 0;
                _bodies[i] = b;
            }
        }

        public void ApplyRadialImpulse(GlassVec2 center, float radius, float force)
        {
            if (radius <= 0f || force <= 0f) return;
            float radiusSq = radius * radius;
            bool changed = false;

            for (int i = 0; i < _count; i++)
            {
                GlassBody b = _bodies[i];
                if (b.Retired) continue;
                GlassVec2 fc = GetCollisionAnchor(in b);
                float dx = fc.X - center.X;
                float dy = fc.Y - center.Y;
                float distSq = dx * dx + dy * dy;
                if (distSq > radiusSq) continue;

                float dist = MathF.Sqrt(distSq);
                float dirX = dist <= 1e-5f ? 1f : dx / dist;
                float dirY = dist <= 1e-5f ? 0f : dy / dist;
                float heft = b.Heft > 1e-5f ? b.Heft : 1e-5f;
                float mag = (1f - dist / radius) * force / heft;
                b.Velocity = new GlassVec2(b.Velocity.X + dirX * mag, b.Velocity.Y + dirY * mag);
                _bodies[i] = b;
                changed = true;
            }

            if (changed)
            {
                _stateVersion++;
                _restCandidate = false;
            }
        }
    }
}
