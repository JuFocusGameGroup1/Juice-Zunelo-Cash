using System;
using System.Collections.Generic;

namespace JuiceZuneloCash.Core.GlassSim
{
    public partial class GlassSimulation
    {
        public const float DefaultStepDuration = 1f / 60f;

        private GlassBody[] _bodies;
        private int _count;
        private readonly Dictionary<int, int> _slotByHandle;
        private int _nextHandle = 1;
        private int _stateVersion;
        private float _pendingTime;

        private RestingContact[] _resting;
        private RestingContact[] _restingSortScratch;
        private int[] _sortIdxA;
        private int[] _sortIdxB;
        private int _restingCount;
        private ContactHit[] _hits;
        private int _hitsCount;

        private float[] _solveHeft;
        private float[] _invSolveHeft;
        private bool[] _edgeClean;
        private bool _chainActive;
        private Dictionary<long, GlassVec2> _warm;
        private Dictionary<long, GlassVec2> _warmNext;

        private int[] _sapOrder;
        private float[] _sapLeftX;
        private float[] _sapRightX;
        private float[] _sapReachX;

        private GlassBody[] _restSnapshot;
        private bool _restCandidate;
        private int _restedSteps;
        private float _lastStepDt;

        public TableGeometry Table { get; set; }
        public bool Frozen { get; set; }
        public bool SkipRestingSteps { get; set; } = true;
        public bool UseSweepAndPrune { get; set; } = true;
        public float StepDuration { get; set; } = DefaultStepDuration;
        public int StateVersion => _stateVersion;
        public int BodyCount => _count;
        public int RestingContactCount => _restingCount;
        public int RestingStepsSkipped { get; private set; }
        public int RestedSteps => _restedSteps;
        public bool ChainActive => _chainActive;

        public Action<GlassContactEvent> Contact;
        public Action<GlassSpawnEvent> Spawned;
        public Action<GlassRemoveEvent> Removed;

        public GlassSimulation() : this(TableGeometry.CreateDefault())
        {
        }

        public GlassSimulation(TableGeometry table)
        {
            Table = table ?? TableGeometry.CreateDefault();
            _bodies = new GlassBody[128];
            _slotByHandle = new Dictionary<int, int>(128);
            _resting = new RestingContact[2048];
            _restingSortScratch = new RestingContact[2048];
            _sortIdxA = new int[2048];
            _sortIdxB = new int[2048];
            _hits = new ContactHit[512];
            _solveHeft = new float[128];
            _invSolveHeft = new float[128];
            _edgeClean = new bool[128];
            _warm = new Dictionary<long, GlassVec2>(512);
            _warmNext = new Dictionary<long, GlassVec2>(512);
            _sapOrder = new int[128];
            _sapLeftX = new float[128];
            _sapRightX = new float[128];
            _sapReachX = new float[128];
            _restSnapshot = new GlassBody[128];
            for (int i = 0; i < _sapOrder.Length; i++) _sapOrder[i] = i;
            InitTierReachBounds();
        }

        public GlassBody GetBodyAt(int slot) => _bodies[slot];

        public void SetBodyAt(int slot, GlassBody body)
        {
            body.Handle = _bodies[slot].Handle;
            _bodies[slot] = body;
            _stateVersion++;
            _restCandidate = false;
        }

        public ref GlassBody GetBodyRef(int slot) => ref _bodies[slot];

        public bool TryGetSlot(int handle, out int slot) => _slotByHandle.TryGetValue(handle, out slot);

        public bool TryGetBody(int handle, out GlassBody body)
        {
            if (_slotByHandle.TryGetValue(handle, out int slot))
            {
                body = _bodies[slot];
                return true;
            }
            body = default(GlassBody);
            return false;
        }

        public RestingContact GetRestingContact(int index) => _resting[index];

        public int SpawnGlass(int tier, GlassVec2 position, GlassVec2 velocity, float growth = 1f)
        {
            return SpawnInternal(tier, position, velocity, growth, false, false);
        }

        private int SpawnInternal(int tier, GlassVec2 position, GlassVec2 velocity, float growth,
            bool fromLauncher, bool inFlight)
        {
            GlassBody b = GlassBody.Create(0, tier, position, velocity, growth);
            if (inFlight)
            {
                b.FromLauncher = true;
                b.InFlight = true;
                b.RicochetsLeft = MaxRicochets;
                b.Ending = 0;
            }
            else
            {
                b.FromLauncher = fromLauncher;
            }
            return CommitSpawn(in b);
        }

        private int SpawnFusionBody(int tier, GlassVec2 position, GlassVec2 velocity, bool fromLauncher, byte set)
        {
            GlassBody b = GlassBody.Create(0, tier, position, velocity, 0f);
            // In ellipse mode the fusion event carries the contact midpoint, not the sprite pivot.
            if (CollisionMode == GlassCollisionMode.PairFootprint) b.Position -= b.FootShift;
            b.Growth = 0f;
            b.GrowthHeld = false;
            b.FuseCooldown = GlassTuning.Fusion.Cooldown;
            b.FromLauncher = fromLauncher;
            b.Set = set;
            b.ChainHop = 0;
            b.Heft = GlassTierCatalog.Get(tier).Heft;
            return CommitSpawn(in b);
        }

        private int CommitSpawn(in GlassBody template)
        {
            EnsureBodyCapacity(_count + 1);
            int handle = _nextHandle++;
            GlassBody b = template;
            b.Handle = handle;
            int slot = _count++;
            _bodies[slot] = b;
            _slotByHandle.Add(handle, slot);
            _stateVersion++;
            _restCandidate = false;

            Action<GlassSpawnEvent> handler = Spawned;
            if (handler != null)
            {
                GlassSpawnEvent evt = default(GlassSpawnEvent);
                evt.Handle = handle;
                evt.Tier = b.Tier;
                evt.Position = b.Position;
                evt.Growth = b.Growth;
                evt.FromLauncher = b.FromLauncher;
                handler(evt);
            }
            return handle;
        }


        public void RemoveGlass(int handle) => RemoveGlass(handle, null);

        private void RemoveGlass(int handle, GlassVec2? fusionPoint)
        {
            if (_slotByHandle.TryGetValue(handle, out int slot) && !_bodies[slot].Retired)
            {
                GlassBody b = _bodies[slot];
                b.Retired = true;
                _bodies[slot] = b;
                _stateVersion++;
                _restCandidate = false;

                Action<GlassRemoveEvent> handler = Removed;
                if (handler != null)
                {
                    GlassRemoveEvent evt = default(GlassRemoveEvent);
                    evt.Handle = handle;
                    evt.Tier = b.Tier;
                    evt.Position = b.Position;
                    evt.FusionPoint = fusionPoint;
                    handler(evt);
                }
            }
        }

        public void FlushRetired()
        {
            int write = 0;
            bool removed = false;
            for (int read = 0; read < _count; read++)
            {
                GlassBody b = _bodies[read];
                if (b.Retired)
                {
                    _slotByHandle.Remove(b.Handle);
                    removed = true;
                    continue;
                }
                if (write != read)
                {
                    _bodies[write] = b;
                    _slotByHandle[b.Handle] = write;
                }
                write++;
            }
            for (int k = write; k < _count; k++)
            {
                _bodies[k] = default(GlassBody);
            }
            _count = write;
            if (removed)
            {
                RebuildSapOrder();
                _stateVersion++;
            }
        }

        private void RebuildSapOrder()
        {
            for (int i = 0; i < _sapOrder.Length; i++)
            {
                _sapOrder[i] = i;
            }
        }

        public void AdvanceFrame(float dt)
        {
            if (Frozen) return;
            _pendingTime += dt;
            if (_pendingTime >= StepDuration)
            {
                int maxSteps = GlassTuning.MaxStepsPerFrame;
                for (int i = 0; i < maxSteps; i++)
                {
                    Step(StepDuration);
                    _pendingTime -= StepDuration;
                    if (_pendingTime < StepDuration) return;
                }
                _pendingTime = 0f;
            }
        }

        public void Step(float dt = DefaultStepDuration)
        {
            if (SkipRestingSteps && _restCandidate && _restedSteps < 30 && _lastStepDt == dt && StillAsLeft())
            {
                _restedSteps++;
                RestingStepsSkipped++;
                return;
            }

            if (!SkipRestingSteps || !CanRest())
            {
                StepOnce(dt);
                _restCandidate = false;
            }
            else
            {
                RememberState();
                int v = _stateVersion;
                StepOnce(dt);
                _restCandidate = v == _stateVersion && StillAsLeft();
            }
            _restedSteps = 0;
            _lastStepDt = dt;
        }

        private bool CanRest()
        {
            for (int i = 0; i < _count; i++)
            {
                GlassBody b = _bodies[i];
                if (!b.Retired && !b.GrowthHeld && b.Growth < 1f) return false;
            }
            return true;
        }

        private void RememberState()
        {
            if (_restSnapshot.Length < _count)
            {
                Array.Resize(ref _restSnapshot, Math.Max(_count * 2, _restSnapshot.Length));
            }
            for (int i = 0; i < _count; i++)
            {
                _restSnapshot[i] = _bodies[i];
            }
        }

        private bool StillAsLeft()
        {
            if (!CanRest()) return false;
            for (int i = 0; i < _count; i++)
            {
                GlassBody a = _bodies[i];
                GlassBody b = _restSnapshot[i];
                if (a.Handle != b.Handle || a.Retired != b.Retired) return false;
                if (MathF.Abs(a.Position.X - b.Position.X) > 1e-5f || MathF.Abs(a.Position.Y - b.Position.Y) > 1e-5f) return false;
                if (MathF.Abs(a.Velocity.X - b.Velocity.X) > 1e-4f || MathF.Abs(a.Velocity.Y - b.Velocity.Y) > 1e-4f) return false;
            }
            return true;
        }

        public void StepOnce(float dt = DefaultStepDuration)
        {
            TickCooldowns(dt);
            // Split only the first incoming hit. Growth, cooldowns and event order stay on the fixed clock.
            float hit = FirstFlightImpact(dt);
            if (hit < dt)
            {
                SolveInterval(hit);
                dt -= hit;
            }
            SolveInterval(dt);
        }

        private void SolveInterval(float dt)
        {
            RicochetOffTouchingRails();
            CollectRestingContacts(dt);
            PropagateChain();
            SolveContactVelocities();
            LimitLandingSlide();
            TurnRailStrikesInward();
            EaseTowardFloors(dt);
            SweepIntegrate(dt);
            ApplySlideDecay(dt);
            ApplyPull(dt);
            SolveContactPositions();
            FuseTouchingPairs();
            ClampAllToTable(GlassTuning.Slop);
            ForgetSettledChains();
            SettleEndedFlights();
            FlushRetired();
        }

        private void TickCooldowns(float dt)
        {
            for (int i = 0; i < _count; i++)
            {
                if (_bodies[i].Retired) continue;
                if (_bodies[i].FuseCooldown > 0f)
                {
                    float v = _bodies[i].FuseCooldown - dt;
                    _bodies[i].FuseCooldown = v > 0f ? v : 0f;
                }
                if (_bodies[i].RecoilSlideTime > 0f)
                {
                    float v = _bodies[i].RecoilSlideTime - dt;
                    _bodies[i].RecoilSlideTime = v > 0f ? v : 0f;
                }
                if (!_bodies[i].GrowthHeld && _bodies[i].Growth < 1f)
                {
                    float g = _bodies[i].Growth + GlassTuning.Slide.GrowthRate * dt;
                    _bodies[i].Growth = g < 1f ? g : 1f;
                }
            }
        }

        private void TurnRailStrikesInward()
        {
            // railInwardBias = 0 and InFlight is unused in Phase 2: no-op.
        }

        private void EaseTowardFloors(float dt)
        {
            // No floor tiers in Phase 2: no-op.
        }

        private void ApplyPull(float dt)
        {
            float pullStrength = GlassTuning.Fusion.PullStrength;
            if (pullStrength <= 0f || dt <= 0f) return;
            // Phase 3 fusion pull path (Fuses contacts are only produced once CanUpgradeWith gating is enabled).
        }

        partial void FuseTouchingPairs();
        partial void SettleEndedFlights();

        public float MeasurePairClearance(int slotA, int slotB, out GlassVec2 normal)
        {
            return ComputePairClearance(in _bodies[slotA], in _bodies[slotB], out normal);
        }

        public float MinTableClearance(in GlassBody b)
        {
            return MinInsideClearance(in b);
        }

        private void GetTableReaches(in GlassBody b, out float sideReach, out float depthReach, out float farReach)
        {
            float rim = b.RimRadius;
            float edge = b.EdgeReach;
            sideReach = rim + edge;
            depthReach = rim + edge;
            farReach = rim + b.FarReach;
        }

        private float WallMargin(in GlassBody b, int edge)
        {
            if (CollisionMode == GlassCollisionMode.Capsule)
            {
                GlassVec2 n = Table.InwardNormal[edge];
                float r = MathF.Max(0f, b.CapsuleRadius * b.Growth);
                float sx = b.CapsuleHalfSegX * b.Growth;
                float sy = b.CapsuleHalfSegY * b.Growth;
                return r + MathF.Abs(sx * n.X + sy * n.Y);
            }
            return b.RimRadius + Table.EdgeRim(in b, edge);
        }

        private void EnsureBodyCapacity(int needed)
        {
            if (_bodies.Length >= needed) return;
            int newCap = Math.Max(needed, _bodies.Length * 2);
            Array.Resize(ref _bodies, newCap);
            Array.Resize(ref _solveHeft, newCap);
            Array.Resize(ref _invSolveHeft, newCap);
            Array.Resize(ref _edgeClean, newCap);
            Array.Resize(ref _sapLeftX, newCap);
            Array.Resize(ref _sapRightX, newCap);
            Array.Resize(ref _sapReachX, newCap);
            int[] oldOrder = _sapOrder;
            int[] newOrder = new int[newCap];
            for (int i = 0; i < _count && i < oldOrder.Length; i++) newOrder[i] = oldOrder[i];
            for (int i = _count; i < newCap; i++) newOrder[i] = i;
            _sapOrder = newOrder;
        }
    }
}
