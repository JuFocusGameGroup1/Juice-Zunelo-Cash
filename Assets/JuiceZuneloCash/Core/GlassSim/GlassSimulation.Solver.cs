using System;
using System.Collections.Generic;

namespace JuiceZuneloCash.Core.GlassSim
{
    public partial class GlassSimulation
    {
        public void PropagateChain()
        {
            _chainActive = false;
            bool chainDamping = GlassTuning.Contact.ChainDamping;
            if (!chainDamping) return;

            for (int i = 0; i < _count; i++) _solveHeft[i] = _bodies[i].Heft;

            bool hasSeed = false;
            for (int i = 0; i < _count; i++)
            {
                if (!_bodies[i].GrowthHeld && !_bodies[i].Retired && _bodies[i].ChainHop > 0)
                {
                    hasSeed = true;
                    break;
                }
            }

            if (hasSeed)
            {
                bool changed = true;
                int maxPasses = _count + 1;
                for (int pass = 0; pass < maxPasses && changed; pass++)
                {
                    changed = false;
                    for (int k = 0; k < _restingCount; k++)
                    {
                        int sa = _resting[k].SlotA;
                        int sb = _resting[k].SlotB;
                        if (sb < 0) continue;
                        int hopA = _bodies[sa].ChainHop;
                        int hopB = _bodies[sb].ChainHop;

                        if (hopA >= 1 && (hopB == 0 || hopB > hopA + 1))
                        {
                            _bodies[sb].ChainHop = hopA + 1;
                            changed = true;
                        }
                        else if (hopB >= 1 && (hopA == 0 || hopA > hopB + 1))
                        {
                            _bodies[sa].ChainHop = hopB + 1;
                            changed = true;
                        }
                    }
                }

                float hopHeft = MathF.Max(GlassTuning.Contact.ChainHopHeft, 1f);
                int freeHops = Math.Max(GlassTuning.Contact.ChainFreeHops, 0);
                for (int i = 0; i < _count; i++)
                {
                    float heft = _bodies[i].Heft;
                    int hop = _bodies[i].ChainHop;
                    if (hopHeft > 1f && hop > 0)
                    {
                        int exp = hop - freeHops - 1;
                        if (exp >= 1)
                        {
                            if (exp > 8) exp = 8;
                            heft *= MathF.Pow(hopHeft, exp);
                            _chainActive = true;
                        }
                    }
                    _solveHeft[i] = heft;
                }
            }

            for (int k = 0; k < _restingCount; k++)
            {
                int sa = _resting[k].SlotA;
                int sb = _resting[k].SlotB;
                float hA = SolveHeft(sa);
                float invA = hA > 0f ? 1f / hA : 0f;
                float invB = 0f;
                if (sb >= 0)
                {
                    float hB = SolveHeft(sb);
                    if (hB > 0f) invB = 1f / hB;
                }
                float invHeftSum = invA + invB;
                _resting[k].InvHeftSum = invHeftSum;
                if (invHeftSum > 0f)
                {
                    _resting[k].NormalImpulse = _resting[k].NormalImpulse / invHeftSum;
                    _resting[k].TangentImpulse = _resting[k].TangentImpulse / invHeftSum;
                }
            }
        }

        private float SolveHeft(int slot)
        {
            return _chainActive ? _solveHeft[slot] : _bodies[slot].Heft;
        }

        public void SolveContactVelocities()
        {
            GlassBody[] bodies = _bodies;
            float[] invHeft = _invSolveHeft;
            int count = _count;
            for (int i = 0; i < count; i++)
            {
                invHeft[i] = 1f / SolveHeft(i);
            }

            RestingContact[] arr = _resting;
            int rc = _restingCount;
            for (int i = 0; i < rc; i++)
            {
                float jn = arr[i].NormalImpulse;
                float jt = arr[i].TangentImpulse;
                if (jn != 0f || jt != 0f)
                {
                    int sa = arr[i].SlotA;
                    int sb = arr[i].SlotB;
                    ApplyContactImpulse(bodies, sa, sb, invHeft[sa], sb >= 0 ? invHeft[sb] : 0f, arr[i].Normal.X, arr[i].Normal.Y, jn, jt);
                }
            }

            int iterations = GlassTuning.Solver.VelocityIterations;
            for (int iter = 0; iter < iterations; iter++)
            {
                for (int i = 0; i < rc; i++)
                {
                    float nx = arr[i].Normal.X;
                    float ny = arr[i].Normal.Y;
                    float invSum = arr[i].InvHeftSum;
                    if (invSum <= 0f) continue;
                    int sa = arr[i].SlotA;
                    int sb = arr[i].SlotB;
                    float invHa = invHeft[sa];
                    float invHb = sb >= 0 ? invHeft[sb] : 0f;

                    float jnOld = arr[i].NormalImpulse;
                    float jtOld = arr[i].TangentImpulse;

                    GlassVec2 rel;
                    GlassVec2 va = bodies[sa].Velocity;
                    if (sb < 0) rel = va;
                    else { GlassVec2 vb = bodies[sb].Velocity; rel = new GlassVec2(vb.X - va.X, vb.Y - va.Y); }

                    float vt = rel.X * (-ny) + rel.Y * nx;
                    float jtNew = jtOld - vt / invSum;
                    float maxFric = arr[i].Friction * jnOld;
                    if (jtNew < -maxFric) jtNew = -maxFric;
                    else if (jtNew > maxFric) jtNew = maxFric;
                    float djt = jtNew - jtOld;
                    arr[i].TangentImpulse = jtNew;
                    if (djt != 0f)
                    {
                        ApplyContactImpulse(bodies, sa, sb, invHa, invHb, nx, ny, 0f, djt);
                    }

                    GlassVec2 rel2;
                    GlassVec2 va2 = bodies[sa].Velocity;
                    if (sb < 0) rel2 = va2;
                    else { GlassVec2 vb2 = bodies[sb].Velocity; rel2 = new GlassVec2(vb2.X - va2.X, vb2.Y - va2.Y); }

                    float vn = nx * rel2.X + ny * rel2.Y;
                    float jnNew = jnOld + (arr[i].Target - vn) / invSum;
                    if (jnNew < 0f) jnNew = 0f;
                    float djn = jnNew - jnOld;
                    arr[i].NormalImpulse = jnNew;
                    if (djn != 0f)
                    {
                        ApplyContactImpulse(bodies, sa, sb, invHa, invHb, nx, ny, djn, 0f);
                    }
                }
            }

            _warmNext.Clear();
            for (int i = 0; i < rc; i++)
            {
                float f = GlassTuning.Contact.ChainDamping ? arr[i].InvHeftSum : 1f;
                _warmNext[arr[i].Key] = new GlassVec2(arr[i].NormalImpulse * f, arr[i].TangentImpulse * f);
            }
            Dictionary<long, GlassVec2> swap = _warm;
            _warm = _warmNext;
            _warmNext = swap;
        }

        private static void ApplyContactImpulse(GlassBody[] bodies, int sa, int sb, float invHa, float invHb, float nx, float ny, float jn, float jt)
        {
            float vx = nx * jn - ny * jt;
            float vy = ny * jn + nx * jt;

            GlassVec2 va = bodies[sa].Velocity;
            if (sb < 0)
            {
                bodies[sa].Velocity = new GlassVec2(va.X + vx * invHa, va.Y + vy * invHa);
            }
            else
            {
                bodies[sa].Velocity = new GlassVec2(va.X - vx * invHa, va.Y - vy * invHa);
                GlassVec2 vb = bodies[sb].Velocity;
                bodies[sb].Velocity = new GlassVec2(vb.X + vx * invHb, vb.Y + vy * invHb);
            }
        }

        public void SolveContactPositions()
        {
            int iterations = GlassTuning.Solver.PositionIterations;
            float positionBias = GlassTuning.Solver.PositionBias;
            const float slop = GlassTuning.Slop;

            GlassBody[] bodies = _bodies;
            int bodyCount = _count;
            RestingContact[] arr = _resting;
            int rc = _restingCount;
            for (int i = 0; i < bodyCount; i++) _edgeClean[i] = false;

            for (int iter = 0; iter < iterations; iter++)
            {
                float worst = 0f;

                bool capsuleMode = CollisionMode == GlassCollisionMode.Capsule;
                for (int i = 0; i < rc; i++)
                {
                    int sbSlot = arr[i].SlotB;
                    if (sbSlot < 0) continue;
                    int saSlot = arr[i].SlotA;
                    if (bodies[saSlot].GrowthHeld || bodies[sbSlot].GrowthHeld ||
                        bodies[saSlot].Retired || bodies[sbSlot].Retired) continue;

                    float clr;
                    GlassVec2 normal;
                    if (capsuleMode)
                    {
                        GlassVec2 ca = GetCapsuleCenter(in bodies[saSlot]);
                        GlassVec2 cb = GetCapsuleCenter(in bodies[sbSlot]);
                        clr = FootprintMath.CapsuleClearance(ca, arr[i].SegHalfA, cb, arr[i].SegHalfB, arr[i].RadiusSum, out normal);
                    }
                    else
                    {
                        GlassVec2 fa = bodies[saSlot].FootCenter;
                        GlassVec2 fb = bodies[sbSlot].FootCenter;
                        float dx = (fb.X - fa.X) - arr[i].Footprint.Shift.X;
                        float dy = (fb.Y - fa.Y) - arr[i].Footprint.Shift.Y;
                        float d2 = dx * dx + dy * dy;
                        if (d2 < 1e-10f)
                        {
                            if (arr[i].Fuses) continue;
                            normal = arr[i].Normal;
                            clr = -arr[i].Footprint.Radius;
                        }
                        else
                        {
                            clr = FootprintMath.FootprintClearance(dx, dy, in arr[i].Footprint, out normal);
                        }
                    }
                    if (clr < -slop)
                    {
                        if (clr < worst) worst = clr;
                        float corr = MathF.Min((-slop - clr) * positionBias, 0.2f);
                        float hA = SolveHeft(saSlot);
                        float hB = SolveHeft(sbSlot);
                        float shareA = hB / (hA + hB);
                        float moveA = corr * shareA;
                        float moveB = corr * (1f - shareA);
                        _edgeClean[saSlot] = false;
                        _edgeClean[sbSlot] = false;
                        GlassVec2 pa = bodies[saSlot].Position;
                        bodies[saSlot].Position = new GlassVec2(pa.X - normal.X * moveA, pa.Y - normal.Y * moveA);
                        GlassVec2 pb = bodies[sbSlot].Position;
                        bodies[sbSlot].Position = new GlassVec2(pb.X + normal.X * moveB, pb.Y + normal.Y * moveB);
                    }
                }

                for (int i = 0; i < bodyCount; i++)
                {
                    if (_edgeClean[i] || bodies[i].GrowthHeld || bodies[i].Retired) continue;
                    float residual = PushOffEdges(i);
                    if (residual <= GlassTuning.Slop) _edgeClean[i] = true;
                    float neg = -residual;
                    if (neg < worst) worst = neg;
                }

                if (worst >= -0.0015f) return;
            }
        }

        private float PushOffEdges(int slot)
        {
            GlassBody b = _bodies[slot];
            GlassVec2 fc = GetCollisionAnchor(in b);
            GlassVec2 nf = ComputeInsideAnchor(in b);
            float ddx = nf.X - fc.X;
            float ddy = nf.Y - fc.Y;
            float dist = MathF.Sqrt(ddx * ddx + ddy * ddy);
            float residual = dist;
            if (dist > GlassTuning.Slop)
            {
                float step = MathF.Min((dist - GlassTuning.Slop) * GlassTuning.Solver.PositionBias, 0.2f);
                float scale = step / dist;
                _bodies[slot].Position = new GlassVec2(b.Position.X + ddx * scale, b.Position.Y + ddy * scale);
                residual = dist - step;
            }
            return residual;
        }

        private void ForgetSettledChains()
        {
            bool chainDamping = GlassTuning.Contact.ChainDamping;
            if (!chainDamping) return;
            _chainActive = false;
            float settleSq = GlassTuning.Contact.ChainSettleSpeed * GlassTuning.Contact.ChainSettleSpeed;
            for (int i = 0; i < _count; i++)
            {
                if (_bodies[i].ChainHop != 0)
                {
                    GlassVec2 v = _bodies[i].Velocity;
                    if (v.X * v.X + v.Y * v.Y < settleSq)
                    {
                        _bodies[i].ChainHop = 0;
                    }
                }
            }
        }

        public void ClampAllToTable(float margin)
        {
            float thr2 = MathF.Max(margin * margin, 1e-12f);
            for (int i = 0; i < _count; i++)
            {
                if (_bodies[i].Retired || _bodies[i].GrowthHeld) continue;
                GlassBody b = _bodies[i];
                GlassVec2 fc = GetCollisionAnchor(in b);
                GlassVec2 nf = ComputeInsideAnchor(in b);
                float dx = nf.X - fc.X;
                float dy = nf.Y - fc.Y;
                if (dx * dx + dy * dy > thr2)
                {
                    _bodies[i].Position = new GlassVec2(b.Position.X + dx, b.Position.Y + dy);
                    _stateVersion++;
                    _restCandidate = false;
                }
            }
        }
    }
}
