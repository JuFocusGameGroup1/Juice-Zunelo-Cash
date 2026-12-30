using System;
using System.Collections.Generic;

namespace JuiceZuneloCash.Core.GlassSim
{
    public partial class GlassSimulation
    {
        private const int MaxFusionWavesPerStep = 32;
        private const int MaxFusionsPerStep = 256;

        private readonly HashSet<long> _fusedPairs = new HashSet<long>(512);

        public bool MaxTierVanishes { get; set; } = true;

        public Action<GlassFusionEvent> Fused;

        public static bool CanFuseWith(in GlassBody a, in GlassBody b)
        {
            return !a.Retired && !b.Retired
                && !a.IsBomb && !b.IsBomb
                && !a.NoFuse && !b.NoFuse
                && a.Tier == b.Tier
                && a.Set == b.Set
                && a.FuseCooldown <= 0f && b.FuseCooldown <= 0f;
        }

        public static bool CanUpgradeWith(in GlassBody a, in GlassBody b)
        {
            return CanFuseWith(in a, in b) && a.Tier < 16;
        }

        private bool CanFuseForFusion(in GlassBody a, in GlassBody b)
        {
            if (!CanFuseWith(in a, in b)) return false;
            return a.Tier < 16 || MaxTierVanishes;
        }

        partial void FuseTouchingPairs()
        {
            _fusedPairs.Clear();
            if (_restingCount == 0 || _count == 0) return;

            int totalFusions = 0;
            for (int wave = 0; wave < MaxFusionWavesPerStep; wave++)
            {
                int fusedThisWave = 0;

                int scanCount = _restingCount;
                for (int i = 0; i < scanCount && totalFusions < MaxFusionsPerStep; i++)
                {
                    RestingContact c = _resting[i];
                    if (!c.Fuses || c.SlotB < 0) continue;
                    if (c.SlotA < 0 || c.SlotA >= _count || c.SlotB < 0 || c.SlotB >= _count) continue;
                    if (_bodies[c.SlotA].Retired || _bodies[c.SlotB].Retired) continue;

                    if (ExecuteFusionAtSlots(c.SlotA, c.SlotB, c.FusionPoint))
                    {
                        totalFusions++;
                        fusedThisWave++;
                    }
                }

                if (fusedThisWave == 0 || totalFusions >= MaxFusionsPerStep) break;

                AppendWaveFusionContacts();
            }
        }

        public bool ExecuteFusion(int handleA, int handleB)
        {
            if (!_slotByHandle.TryGetValue(handleA, out int slotA)) return false;
            if (!_slotByHandle.TryGetValue(handleB, out int slotB)) return false;
            GlassVec2 fa = GetCollisionAnchor(in _bodies[slotA]);
            GlassVec2 fb = GetCollisionAnchor(in _bodies[slotB]);
            var point = new GlassVec2((fa.X + fb.X) * 0.5f, (fa.Y + fb.Y) * 0.5f);
            return ExecuteFusionAtSlots(slotA, slotB, point);
        }

        private bool ExecuteFusionAtSlots(int slotA, int slotB, GlassVec2 fusionPoint)
        {
            if (slotA == slotB || slotA < 0 || slotB < 0 || slotA >= _count || slotB >= _count) return false;
            GlassBody a = _bodies[slotA];
            GlassBody b = _bodies[slotB];
            if (!CanFuseForFusion(in a, in b)) return false;

            int hA = a.Handle;
            int hB = b.Handle;
            long minH = hA < hB ? hA : hB;
            long maxH = hA < hB ? hB : hA;
            long pairKey = (minH << 32) | maxH;
            if (!_fusedPairs.Add(pairKey)) return false;

            int sourceTier = a.Tier;
            GlassVec2 vel = (a.Velocity + b.Velocity) * 0.5f;
            bool fromLauncher = a.FromLauncher || b.FromLauncher;
            byte set = a.Set;

            // A direct merge bypasses the non-matching landing speed limiter. Bound
            // carry-through so the new cup still slides without shooting through the pile.
            if ((a.InFlight || b.InFlight) && LandingSpeedCap > 0f)
            {
                float limit = LandingSpeedCap * 0.5f;
                if (vel.LengthSquared > limit * limit) vel *= limit / vel.Length;
            }

            RemoveGlass(hA, fusionPoint);
            RemoveGlass(hB, fusionPoint);

            int resultHandle = -1;
            int resultTier = 0;
            if (sourceTier < 16)
            {
                resultTier = sourceTier + 1;
                GlassVec2 spawnPos = CollisionMode == GlassCollisionMode.Capsule
                    ? new GlassVec2((a.Position.X + b.Position.X) * 0.5f, (a.Position.Y + b.Position.Y) * 0.5f)
                    : fusionPoint;
                resultHandle = SpawnFusionBody(resultTier, spawnPos, vel, fromLauncher, set);

                int hopA = a.ChainHop, hopB = b.ChainHop;
                int hop = hopA == 0 ? hopB : (hopB == 0 ? hopA : (hopA < hopB ? hopA : hopB));
                if (hop > 0 && _slotByHandle.TryGetValue(resultHandle, out int resultSlot))
                {
                    GlassBody rb = _bodies[resultSlot];
                    rb.ChainHop = hop;
                    _bodies[resultSlot] = rb;
                }
            }

            _stateVersion++;
            _restCandidate = false;

            Action<GlassFusionEvent> handler = Fused;
            if (handler != null)
            {
                GlassFusionEvent evt = default(GlassFusionEvent);
                evt.SourceTier = sourceTier;
                evt.ResultTier = resultTier;
                evt.Point = fusionPoint;
                evt.ResultHandle = resultHandle;
                evt.HandleA = hA;
                evt.HandleB = hB;
                handler(evt);
            }
            return true;
        }

        private void AppendWaveFusionContacts()
        {
            float slop = GlassTuning.Slop;
            float fuseGap = MathF.Max(slop, EffectiveFuseGap);
            float dt = DefaultStepDuration;
            float penalty = dt > 1e-6f ? 1f / dt : 0f;

            for (int i = 0; i < _count; i++)
            {
                GlassBody a = _bodies[i];
                if (a.Retired || a.GrowthHeld) continue;
                for (int j = i + 1; j < _count; j++)
                {
                    GlassBody b = _bodies[j];
                    if (b.Retired || b.GrowthHeld) continue;
                    if (!CanFuseForFusion(in a, in b)) continue;

                    long minH = a.Handle < b.Handle ? a.Handle : b.Handle;
                    long maxH = a.Handle < b.Handle ? b.Handle : a.Handle;
                    long key = (minH << 32) | maxH;
                    if (HasFuseContact(key)) continue;

                    PairFootprint fp = default(PairFootprint);
                    float clearance = ComputePairClearance(in a, in b, out GlassVec2 normal);
                    if (clearance > fuseGap) continue;

                    float invHeftA = a.Heft > 0f ? 1f / a.Heft : 0f;
                    float invHeftB = b.Heft > 0f ? 1f / b.Heft : 0f;
                    AddContact(i, j, key, normal, clearance, penalty, invHeftA + invHeftB,
                        GlassTuning.Contact.Grip, in fp, -1, true);
                    if (CollisionMode == GlassCollisionMode.Capsule)
                    {
                        GetCapsuleGeometry(in a, out _, out GlassVec2 segA, out float ra);
                        GetCapsuleGeometry(in b, out _, out GlassVec2 segB, out float rb);
                        int last = _restingCount - 1;
                        _resting[last].SegHalfA = segA;
                        _resting[last].SegHalfB = segB;
                        _resting[last].RadiusSum = ra + rb;
                    }
                }
            }
        }

        private bool HasFuseContact(long key)
        {
            for (int i = 0; i < _restingCount; i++)
            {
                if (_resting[i].Fuses && _resting[i].Key == key) return true;
            }
            return false;
        }

        public bool CompleteGrowth(int handle)
        {
            if (!_slotByHandle.TryGetValue(handle, out int slot) || _bodies[slot].Retired) return false;
            _bodies[slot].Growth = 1f;
            _bodies[slot].GrowthHeld = false;
            _stateVersion++;
            return true;
        }

        public bool HoldGrowth(int handle)
        {
            if (!_slotByHandle.TryGetValue(handle, out int slot) || _bodies[slot].Retired) return false;
            if (!_bodies[slot].GrowthHeld)
            {
                _bodies[slot].GrowthHeld = true;
                _stateVersion++;
                _restCandidate = false;
            }
            return true;
        }

        public bool ReleaseHeldGrowth(int handle)
        {
            if (!_slotByHandle.TryGetValue(handle, out int slot) || _bodies[slot].Retired) return false;
            if (_bodies[slot].GrowthHeld)
            {
                _bodies[slot].GrowthHeld = false;
                _stateVersion++;
                _restCandidate = false;
            }
            return true;
        }
    }
}
