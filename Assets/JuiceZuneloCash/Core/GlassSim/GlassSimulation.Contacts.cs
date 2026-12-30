using System;

namespace JuiceZuneloCash.Core.GlassSim
{
    public partial class GlassSimulation
    {
        public event Action<int, int, GlassVec2, float> CupImpact;

        private static readonly float[] TierMaxReach = new float[17];

        private static void InitTierReachBounds()
        {
            GlassVec2[] contacts = GlassTierCatalog.ActivePairContact;
            for (int t = 1; t <= 17; t++)
            {
                // C[t] = max_j max(|M[t,j].X|, |M[j,t].Y|) bounds this tier's scale coefficient in both w1 and w2.
                float m = 0f;
                for (int j = 0; j < 17; j++)
                {
                    GlassVec2 rowCell = contacts[(t - 1) * 17 + j];
                    GlassVec2 colCell = contacts[j * 17 + (t - 1)];
                    m = MathF.Max(m, MathF.Max(MathF.Abs(rowCell.X), MathF.Abs(colCell.Y)));
                }
                TierMaxReach[t - 1] = m;
            }
        }

        public bool ProvablyApart(int slotA, int slotB, float margin)
        {
            if (CollisionMode == GlassCollisionMode.Capsule)
            {
                GlassVec2 ca = GetCapsuleCenter(in _bodies[slotA]);
                GlassVec2 cb = GetCapsuleCenter(in _bodies[slotB]);
                if (MathF.Abs(ca.X - cb.X) > _sapReachX[slotA] + _sapReachX[slotB] + margin + 0.05f) return true;
                float yReachSum = GetBodyHalfExtentY(in _bodies[slotA]) + GetBodyHalfExtentY(in _bodies[slotB]);
                if (MathF.Abs(ca.Y - cb.Y) > yReachSum + margin + 0.05f) return true;
                return false;
            }

            GlassVec2 fa = _bodies[slotA].FootCenter;
            GlassVec2 fb = _bodies[slotB].FootCenter;
            float xBound = _sapReachX[slotA] + _sapReachX[slotB] + margin * 2f + 0.1f;
            if (MathF.Abs(fa.X - fb.X) > xBound) return true;
            float scaleA = _bodies[slotA].IsBomb ? GlassTuning.Fusion.BombFootprintScale : 1f;
            float scaleB = _bodies[slotB].IsBomb ? GlassTuning.Fusion.BombFootprintScale : 1f;
            float depthSum = scaleA * _bodies[slotA].PackDepth + scaleB * _bodies[slotB].PackDepth;
            float radiusBase = depthSum > 0.02f ? depthSum : 0.02f;
            float maxTierH = MathF.Max(GetTierScale(_bodies[slotA].Tier, false), GetTierScale(_bodies[slotB].Tier, false));
            float yBound = (radiusBase + margin * 4f + 0.1f) * MathF.Max(1f, PairHeightScale * maxTierH);
            if (MathF.Abs(fa.Y - fb.Y) > yBound) return true;
            return false;
        }

        public void CollectRestingContacts(float dt)
        {
            _restingCount = 0;
            if (dt <= 0f || _count == 0) return;

            EnsureBodyCapacity(_count);
            float slop = GlassTuning.Slop;
            float sapMargin = CollisionMode == GlassCollisionMode.Capsule
                ? EffectiveFuseGap + 0.1f
                : MathF.Max(slop, EffectiveFuseGap) * 2f + 0.1f;
            float penalty = dt > 1e-6f ? 1f / dt : 0f;

            for (int i = 0; i < _count; i++)
            {
                GlassBody b = _bodies[i];
                float reach = GetBodyHalfExtentX(in b);
                _sapReachX[i] = reach;
                GlassVec2 fc = GetCollisionAnchor(in b);
                _sapLeftX[i] = fc.X - reach - sapMargin;
                _sapRightX[i] = fc.X + reach + sapMargin;
            }

            if (UseSweepAndPrune && _count > 1)
            {
                SortSapByLeft();
                for (int ii = 0; ii < _count; ii++)
                {
                    int i = _sapOrder[ii];
                    if (SkipBodyInContacts(i)) continue;
                    float rightI = _sapRightX[i];
                    for (int jj = ii + 1; jj < _count; jj++)
                    {
                        int j = _sapOrder[jj];
                        if (_sapLeftX[j] > rightI) break;
                        if (SkipBodyInContacts(j)) continue;
                        int a = i < j ? i : j;
                        int b = i < j ? j : i;
                        TryAddPairContact(a, b, slop, penalty);
                    }
                }
            }
            else
            {
                for (int i = 0; i < _count; i++)
                {
                    if (SkipBodyInContacts(i)) continue;
                    for (int j = i + 1; j < _count; j++)
                    {
                        if (SkipBodyInContacts(j)) continue;
                        TryAddPairContact(i, j, slop, penalty);
                    }
                }
            }

            for (int i = 0; i < _count; i++)
            {
                if (SkipBodyInContacts(i)) continue;
                GlassBody a = _bodies[i];
                GlassVec2 fc = GetCollisionAnchor(in a);
                float invHeft = a.Heft > 0f ? 1f / a.Heft : 0f;
                for (int e = 0; e < 4; e++)
                {
                    float clearance = Table.DepthBehindEdge(fc, e) - WallMargin(in a, e);
                    if (clearance <= slop)
                    {
                        long key = (((long)a.Handle) << 32 | (uint)e) ^ 0xffffffffL;
                        AddContact(i, -1, key, Table.InwardNormal[e], clearance, penalty, invHeft,
                            WallGrip, default(PairFootprint), e, false);
                    }
                }
            }

            SortRestingBySlots();
        }

        private bool SkipBodyInContacts(int slot)
        {
            return _bodies[slot].Retired || _bodies[slot].GrowthHeld;
        }

        private void TryAddPairContact(int slotA, int slotB, float slop, float penalty)
        {
            GlassBody a = _bodies[slotA];
            GlassBody b = _bodies[slotB];
            bool canFuse = CanFuseForFusion(in a, in b);
            float fuseGap = EffectiveFuseGap;
            float threshold = canFuse ? (fuseGap > slop ? fuseGap : slop) : slop;
            if (ProvablyApart(slotA, slotB, threshold)) return;

            float clearance;
            GlassVec2 normal;
            PairFootprint fp = default(PairFootprint);
            GlassVec2 segA = default(GlassVec2), segB = default(GlassVec2);
            float radiusSum = 0f;

            if (CollisionMode == GlassCollisionMode.Capsule)
            {
                GetCapsuleGeometry(in a, out GlassVec2 ca, out segA, out float ra);
                GetCapsuleGeometry(in b, out GlassVec2 cb, out segB, out float rb);
                radiusSum = ra + rb;
                clearance = FootprintMath.CapsuleClearance(ca, segA, cb, segB, radiusSum, out normal);
            }
            else
            {
                GetPairScales(a.Tier, b.Tier, out float ws, out float hs);
                fp = PairShape.Compute(in _bodies[slotA], in _bodies[slotB], ws, hs);
                GlassVec2 fa = a.FootCenter;
                GlassVec2 fb = b.FootCenter;
                float dx = (fb.X - fa.X) - fp.Shift.X;
                float dy = (fb.Y - fa.Y) - fp.Shift.Y;
                clearance = FootprintMath.FootprintClearance(dx, dy, in fp, out normal);
                if (!canFuse && dx * dx + dy * dy < 1e-10f)
                {
                    // At coincident centres the ellipse has no normal. Separate along
                    // the incoming path, or along the short axis for a stationary pair.
                    normal = (a.Velocity - b.Velocity).Normalize();
                    if (normal.LengthSquared == 0f) normal = new GlassVec2(0f, 1f);
                    clearance = -fp.Radius;
                }
            }

            if (clearance > threshold) return;

            float invHeftA = a.Heft > 0f ? 1f / a.Heft : 0f;
            float invHeftB = b.Heft > 0f ? 1f / b.Heft : 0f;
            long minH = a.Handle < b.Handle ? a.Handle : b.Handle;
            long maxH = a.Handle < b.Handle ? b.Handle : a.Handle;
            long key = (minH << 32) | maxH;

            if (canFuse)
            {
                AddContact(slotA, slotB, key, normal, clearance, penalty, invHeftA + invHeftB,
                    GlassTuning.Contact.Grip, in fp, -1, true);
                FillCapsuleCacheOnLast(segA, segB, radiusSum);
                return;
            }

            if (a.InFlight || b.InFlight || a.Ending == 2 || b.Ending == 2)
            {
                if (a.InFlight || b.InFlight)
                {
                    float speed = GlassVec2.Dot(a.Velocity - b.Velocity, normal);
                    if (speed > 2f)
                    {
                        // Start damping at the incoming cup. The first neighbour takes
                        // the hit, later hops move progressively less in a packed group.
                        // Bombs transfer momentum without starting a merge chain.
                        if (!a.IsBomb && !b.IsBomb)
                        {
                            if (a.InFlight) _bodies[slotA].ChainHop = 1;
                            if (b.InFlight) _bodies[slotB].ChainHop = 1;
                        }
                        CupImpact?.Invoke(a.Handle, b.Handle, normal, speed);
                    }
                }
                EndFlight(slotA, 2);
                EndFlight(slotB, 2);
            }

            a = _bodies[slotA];
            b = _bodies[slotB];
            GlassVec2 relVel = new GlassVec2(b.Velocity.X - a.Velocity.X, b.Velocity.Y - a.Velocity.Y);
            float vn = normal.X * relVel.X + normal.Y * relVel.Y;
            bool normalPair = !a.InFlight && !b.InFlight && a.Ending != 2 && b.Ending != 2;
            float friction = normalPair ? GlassTuning.Contact.Grip : LandingGrip;

            float target = clearance > 0f ? -(clearance * penalty) : 0f;
            if (vn < 0f)
            {
                float vnCapped = CapLandingApproach(normal.X, normal.Y, vn, slotA, slotB, out bool capChanged);
                if (capChanged)
                {
                    _stateVersion++;
                    _restCandidate = false;
                }
                vn = vnCapped;
            }

            float bounce = normalPair ? GlassTuning.Contact.Bounciness : LandingBounce;
            if (!normalPair && (a.IsBomb || b.IsBomb)) bounce = BombLandingBounce ?? LandingBounce;
            target = ComputeRestitutionTarget(target, clearance, vn, bounce);

            AddContact(slotA, slotB, key, normal, clearance, penalty, invHeftA + invHeftB,
                friction, in fp, -1, false, target);
            FillCapsuleCacheOnLast(segA, segB, radiusSum);
        }

        private void FillCapsuleCacheOnLast(GlassVec2 segA, GlassVec2 segB, float radiusSum)
        {
            int last = _restingCount - 1;
            _resting[last].SegHalfA = segA;
            _resting[last].SegHalfB = segB;
            _resting[last].RadiusSum = radiusSum;
        }

        private void AddContact(int slotA, int slotB, long key, GlassVec2 normal, float clearance,
            float penalty, float invHeftSum, float friction, in PairFootprint fp, int edgeIndex, bool fuses,
            float? targetOverride = null)
        {
            if (_restingCount == _resting.Length)
            {
                Array.Resize(ref _resting, _resting.Length * 2);
            }

            float target = clearance > 0f ? -(clearance * penalty) : 0f;
            RestingContact c = default(RestingContact);
            c.SlotA = slotA;
            c.SlotB = slotB;
            c.Key = key;
            c.Normal = normal;
            c.InvHeftSum = invHeftSum;
            c.Friction = friction;
            c.Footprint = fp;
            c.EdgeIndex = edgeIndex;
            c.Target = targetOverride ?? target;

            GlassVec2 warm = default(GlassVec2);
            _warm.TryGetValue(key, out warm);
            c.NormalImpulse = warm.X;
            c.TangentImpulse = warm.Y;

            if (fuses)
            {
                GlassVec2 fa = GetCollisionAnchor(in _bodies[slotA]);
                GlassVec2 fb = GetCollisionAnchor(in _bodies[slotB]);
                c.Fuses = true;
                c.FusionPoint = new GlassVec2((fa.X + fb.X) * 0.5f, (fa.Y + fb.Y) * 0.5f);
            }

            _resting[_restingCount++] = c;
        }

        private void SortSapByLeft()
        {
            int[] order = _sapOrder;
            float[] left = _sapLeftX;
            for (int i = 1; i < _count; i++)
            {
                int idx = order[i];
                float key = left[idx];
                int j = i - 1;
                while (j >= 0 && left[order[j]] > key)
                {
                    order[j + 1] = order[j];
                    j--;
                }
                order[j + 1] = idx;
            }
        }

        private void SortRestingBySlots()
        {
            int n = _restingCount;
            if (n < 2) return;
            if (_sortIdxA.Length < n)
            {
                int cap = Math.Max(n, _resting.Length * 2);
                _sortIdxA = new int[cap];
                _sortIdxB = new int[cap];
                _restingSortScratch = new RestingContact[cap];
            }

            int[] src = _sortIdxA;
            int[] dst = _sortIdxB;
            for (int i = 0; i < n; i++) src[i] = i;

            RestingContact[] arr = _resting;
            for (int width = 1; width < n; width <<= 1)
            {
                for (int start = 0; start < n; start += width * 2)
                {
                    int leftEnd = Math.Min(start + width, n);
                    int rightEnd = Math.Min(start + width * 2, n);
                    int i = start, j = leftEnd, k = start;

                    while (i < leftEnd && j < rightEnd)
                    {
                        int li = src[i];
                        int ri = src[j];
                        if (arr[li].SlotA < arr[ri].SlotA || (arr[li].SlotA == arr[ri].SlotA && arr[li].SlotB <= arr[ri].SlotB))
                        {
                            dst[k++] = src[i++];
                        }
                        else
                        {
                            dst[k++] = src[j++];
                        }
                    }
                    while (i < leftEnd) dst[k++] = src[i++];
                    while (j < rightEnd) dst[k++] = src[j++];
                }

                int[] swap = src;
                src = dst;
                dst = swap;
            }

            for (int i = 0; i < n; i++) _restingSortScratch[i] = arr[src[i]];
            Array.Copy(_restingSortScratch, arr, n);
        }
    }
}
