using JuiceZuneloCash.Core.Analytics;
using UnityEngine;

namespace JuiceZuneloCash.Runtime.Services
{
    /// <summary>Editor/debug transport: logs the final enriched JSON payload to the console.</summary>
    public sealed class DebugAnalyticsTransport : IAnalyticsTransport
    {
        public void Send(string eventName, string parametersJson)
        {
            Debug.Log("[Analytics] " + eventName + " " + parametersJson);
        }
    }
}
