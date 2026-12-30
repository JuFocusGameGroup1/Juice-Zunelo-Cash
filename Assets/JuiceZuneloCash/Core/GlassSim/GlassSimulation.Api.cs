namespace JuiceZuneloCash.Core.GlassSim
{
    public partial class GlassSimulation
    {
        public bool SetTier(int handle, int tier)
        {
            if (tier < 1 || tier > GlassTierCatalog.PairContactTiers) return false;
            if (!_slotByHandle.TryGetValue(handle, out int slot)) return false;
            GlassBody old = _bodies[slot];
            if (old.Retired) return false;

            // Shares GlassBody.Create base-field formula (Measured or fallback); Position is preserved while
            // FootShift and Base* come from the new tier, matching SetTier position semantics.
            GlassBody nb = GlassBody.Create(handle, tier, old.Position, old.Velocity, old.Growth);
            nb.Size = old.Size;
            nb.GrowthHeld = old.GrowthHeld;
            nb.FuseCooldown = old.FuseCooldown;
            nb.NoFuse = old.NoFuse;
            nb.InFlight = old.InFlight;
            nb.FromLauncher = old.FromLauncher;
            nb.RicochetsLeft = old.RicochetsLeft;
            nb.Set = old.Set;
            nb.ChainHop = old.ChainHop;
            nb.CapsuleHalfSegX = old.CapsuleHalfSegX;
            nb.CapsuleHalfSegY = old.CapsuleHalfSegY;
            nb.CapsuleRadius = old.CapsuleRadius;
            nb.CapsuleOffset = old.CapsuleOffset;
            _bodies[slot] = nb;
            _stateVersion++;
            _restCandidate = false;
            return true;
        }

        public void Clear()
        {
            for (int i = 0; i < _count; i++) _bodies[i] = default(GlassBody);
            _count = 0;
            _slotByHandle.Clear();
            _restingCount = 0;
            _hitsCount = 0;
            _warm.Clear();
            _warmNext.Clear();
            _fusedPairs.Clear();
            _pendingTime = 0f;
            _nextHandle = 1;
            _chainActive = false;
            _restCandidate = false;
            _restedSteps = 0;
            _lastStepDt = 0f;
            RestingStepsSkipped = 0;
            RebuildSapOrder();
            _stateVersion++;
        }
    }
}
