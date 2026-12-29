using System;
using JuiceZuneloCash.Core.Services;

namespace JuiceZuneloCash.Runtime.Services
{
    /// <summary>
    /// Real clock plus a manual offset, so the debug panel can fast-forward the 7-day review
    /// countdown without touching the system clock.
    /// </summary>
    public sealed class DebugClock : IClock
    {
        private readonly IClock _inner;

        public DebugClock(IClock inner)
        {
            _inner = inner;
        }

        public TimeSpan Offset { get; set; }

        public DateTime UtcNow => _inner.UtcNow + Offset;

        public void Advance(TimeSpan span)
        {
            Offset += span;
        }
    }
}
