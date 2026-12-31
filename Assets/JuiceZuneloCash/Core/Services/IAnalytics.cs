using System.Collections.Generic;

namespace JuiceZuneloCash.Core.Services
{
    /// <summary>
    /// Analytics sink. Event names live in <see cref="AnalyticsEvents"/>; the real SDK is plugged in
    /// by the runtime. The referenced《网赚果汁合成_埋点文档》is not part of the summary, so the
    /// event set is provisional.
    /// </summary>
    public interface IAnalytics
    {
        void Track(string eventName, IReadOnlyDictionary<string, object> parameters = null);
    }

    /// <summary>Optional sink context carrying the player's current displayed level.</summary>
    public interface IAnalyticsUserContext
    {
        int UserLevel { get; set; }

        int LevelId { get; set; }
    }

    public static class AnalyticsExtensions
    {
        /// <summary>Track("merge", "tier", 9, "level", 3) style helper.</summary>
        public static void Track(this IAnalytics analytics, string eventName, params object[] keyValuePairs)
        {
            if (analytics == null)
            {
                return;
            }

            if (keyValuePairs == null || keyValuePairs.Length == 0)
            {
                analytics.Track(eventName, null);
                return;
            }

            var parameters = new Dictionary<string, object>();
            for (int i = 0; i + 1 < keyValuePairs.Length; i += 2)
            {
                parameters[keyValuePairs[i]?.ToString() ?? ""] = keyValuePairs[i + 1];
            }

            analytics.Track(eventName, parameters);
        }
    }
}
