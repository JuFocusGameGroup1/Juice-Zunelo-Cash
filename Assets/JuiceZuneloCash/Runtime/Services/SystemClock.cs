using System;
using JuiceZuneloCash.Core.Services;

namespace JuiceZuneloCash.Runtime.Services
{
    public sealed class SystemClock : IClock
    {
        public DateTime UtcNow => DateTime.UtcNow;
    }
}
