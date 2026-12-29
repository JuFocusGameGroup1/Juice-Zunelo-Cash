using System.Collections.Generic;
using System.Text;
using JuiceZuneloCash.Core.Services;
using UnityEngine;

namespace JuiceZuneloCash.Runtime.Services
{
    /// <summary>Writes analytics events to the console until a real SDK is wired in.</summary>
    public sealed class DebugLogAnalytics : IAnalytics
    {
        public void Track(string eventName, IReadOnlyDictionary<string, object> parameters = null)
        {
            var builder = new StringBuilder(96);
            builder.Append("[Analytics] ").Append(eventName);
            if (parameters != null)
            {
                foreach (KeyValuePair<string, object> pair in parameters)
                {
                    builder.Append(' ').Append(pair.Key).Append('=').Append(pair.Value);
                }
            }

            Debug.Log(builder.ToString());
        }
    }
}
