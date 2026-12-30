using System;

namespace JuiceZuneloCash.Core.GlassSim
{
    public partial class GlassSimulation
    {
        private const float SweepMinTime = 0.001f;
        private const float MaxSweepPasses = 30;
        private const float MomentEpsilon = 1e-4f;

        public void SweepIntegrate(float dt)
        {
            float remaining = dt;
            for (int pass = 0; pass < MaxSweepPasses; pass++)
            {
                if (remaining <= SweepMinTime) return;
                CollectHits(remaining);
                if (_hitsCount == 0)
                {
                    Advance(remaining);
                    return;
                }

                SortHitsByMoment();
                float t = _hits[0].Moment;
                if (t > SweepMinTime) Advance(t);
                ResolveHitsAt(t);
                remaining -= t;
            }
        }

        private void CollectHits(float dt)
        {
            _hitsCount = 0;
            for (int i = 0; i < _count; i++)
            {
                if (_bodies[i].GrowthHeld || _bodies[i].Retired) continue;
                SweepTableEdges(dt, i);
            }
        }

        private float EdgeToi(int bodySlot, int edge, float dt)
        {
            GlassBody b = _bodies[bodySlot];
            GlassVec2 n = Table.InwardNormal[edge];
            float vn = GlassVec2.Dot(n, b.Velocity);
            if (vn >= -1e-6f) return -1f;

            GlassVec2 fc = GetCollisionAnchor(in b);
            float depth = Table.DepthBehindEdge(fc, edge);
            float margin = WallMargin(in b, edge);
            float gap = depth - margin;
            if (gap < 0f) return -1f;

            float t = gap / -vn;
            if (t > dt || t < GlassTuning.Contact.ToiFloor || float.IsNaN(t)) return -1f;

            GlassVec2 at = new GlassVec2(fc.X + b.Velocity.X * t, fc.Y + b.Velocity.Y * t);
            if (!Table.OnEdgeSegment(at, edge)) return -1f;
            return t;
        }

        private void SweepTableEdges(float dt, int bodySlot)
        {
            for (int e = 0; e < 4; e++)
            {
                float t = EdgeToi(bodySlot, e, dt);
                if (t >= 0f)
                {
                    if (_hitsCount == _hits.Length)
                    {
                        Array.Resize(ref _hits, _hits.Length * 2);
                    }
                    GlassBody b = _bodies[bodySlot];
                    GlassVec2 n = Table.InwardNormal[e];
                    GlassVec2 fc = GetCollisionAnchor(in b);
                    ContactHit h = default(ContactHit);
                    h.FirstHandle = b.Handle;
                    h.SecondHandle = -1;
                    h.Moment = t;
                    h.Normal = n;
                    h.Point = new GlassVec2(
                        fc.X + b.Velocity.X * t - n.X * b.RimRadius,
                        fc.Y + b.Velocity.Y * t - n.Y * b.RimRadius);
                    h.AgainstWall = true;
                    h.EdgeIndex = e;
                    h.ApproachSpeed = -GlassVec2.Dot(b.Velocity, n);
                    h.Bounce = GlassTuning.Table.WallBounce;
                    _hits[_hitsCount++] = h;
                }
            }
        }

        private void SortHitsByMoment()
        {
            for (int i = 1; i < _hitsCount; i++)
            {
                ContactHit h = _hits[i];
                int j = i - 1;
                while (j >= 0 && _hits[j].Moment > h.Moment)
                {
                    _hits[j + 1] = _hits[j];
                    j--;
                }
                _hits[j + 1] = h;
            }
        }

        private void ResolveHitsAt(float t)
        {
            for (int i = 0; i < _hitsCount; i++)
            {
                ContactHit h = _hits[i];
                if (MathF.Abs(h.Moment - t) <= MomentEpsilon)
                {
                    if (h.AgainstWall) ResolveWallHit(in h);
                }
            }
        }

        private void ResolveWallHit(in ContactHit hit)
        {
            if (!_slotByHandle.TryGetValue(hit.FirstHandle, out int slot)) return;
            GlassBody b = _bodies[slot];
            if (b.Retired) return;

            GlassVec2 n = Table.InwardNormal[hit.EdgeIndex];
            GlassVec2 v = b.Velocity;
            float vn = n.X * v.X + n.Y * v.Y;
            if (vn >= 0f) return;

            float minRicochetSpeed = GlassTuning.Shooter.RicochetMinSpeed;
            if (b.InFlight && b.RicochetsLeft > 0 && Table.IsSideRail(hit.EdgeIndex) &&
                v.X * v.X + v.Y * v.Y >= minRicochetSpeed * minRicochetSpeed)
            {
                GlassVec2 rv = RicochetVelocity(v, hit.EdgeIndex);
                b.Velocity = rv;
                b.RicochetsLeft = b.RicochetsLeft - 1 > 0 ? b.RicochetsLeft - 1 : 0;
                _bodies[slot] = b;
                _stateVersion++;
                _restCandidate = false;

                Action<GlassContactEvent> ricochetHandler = Contact;
                if (ricochetHandler != null)
                {
                    GlassContactEvent evt = default(GlassContactEvent);
                    evt.Handle = b.Handle;
                    evt.EdgeIndex = hit.EdgeIndex;
                    evt.Normal = n;
                    evt.Point = hit.Point;
                    evt.ApproachSpeed = -vn;
                    ricochetHandler(evt);
                }
                return;
            }

            float bounce = GlassTuning.Table.WallBounce;
            float vtx = v.X - n.X * vn;
            float vty = v.Y - n.Y * vn;
            float vtLen = MathF.Sqrt(vtx * vtx + vty * vty);
            if (vtLen > 0.001f)
            {
                float cap = MathF.Min(vtLen, (1f + bounce) * (-vn) * WallGrip);
                float scale = (vtLen - cap) / vtLen;
                vtx *= scale;
                vty *= scale;
            }

            float normalScale = -(vn * bounce);
            GlassVec2 newV = new GlassVec2(vtx + n.X * normalScale, vty + n.Y * normalScale);
            _bodies[slot].Velocity = newV;
            _stateVersion++;
            _restCandidate = false;

            Action<GlassContactEvent> handler = Contact;
            if (handler != null)
            {
                GlassContactEvent evt = default(GlassContactEvent);
                evt.Handle = b.Handle;
                evt.EdgeIndex = hit.EdgeIndex;
                evt.Normal = n;
                evt.Point = hit.Point;
                evt.ApproachSpeed = -vn;
                handler(evt);
            }
        }

        private void Advance(float dt)
        {
            for (int i = 0; i < _count; i++)
            {
                if (_bodies[i].Retired || _bodies[i].GrowthHeld) continue;
                GlassBody b = _bodies[i];
                b.Position = new GlassVec2(b.Position.X + b.Velocity.X * dt, b.Position.Y + b.Velocity.Y * dt);
                _bodies[i] = b;
            }
        }
    }
}
