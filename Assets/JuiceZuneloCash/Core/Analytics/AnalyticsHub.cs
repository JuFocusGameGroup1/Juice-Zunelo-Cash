using Newtonsoft.Json.Linq;

namespace JuiceZuneloCash.Core.Analytics
{
    /// <summary>
    /// Static access to the running session's tracker (equivalent to RingAnalytics.Track for
    /// callers that do not hold IAnalytics, such as ad/SDK bridges). GameBoot owns Current.
    /// </summary>
    public static class AnalyticsHub
    {
        public static JuiceAnalytics Current { get; set; }

        public static void Track(string eventName, JObject business = null)
        {
            Current?.Track(eventName, business);
        }

        public static void TrackV2Event(string eventName, JObject parameters = null) => Track(eventName, parameters);

        public static void AppCustomEvent(string eventName, JObject parameters = null) => Track(eventName, parameters);
    }
}
