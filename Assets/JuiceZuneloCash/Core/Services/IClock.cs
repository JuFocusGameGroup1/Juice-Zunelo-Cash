using System;

namespace JuiceZuneloCash.Core.Services
{
    /// <summary>Real time source; injected so countdowns can be tested and fast-forwarded.</summary>
    public interface IClock
    {
        DateTime UtcNow { get; }
    }
}
