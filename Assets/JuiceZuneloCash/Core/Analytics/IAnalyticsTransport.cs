namespace JuiceZuneloCash.Core.Analytics
{
    /// <summary>
    /// Sends one enriched event to the real SDK bridge. Receives the inner parameter JSON string
    /// (event name is separate — no SDK eventName/params wrapper is nested inside).
    /// </summary>
    public interface IAnalyticsTransport
    {
        void Send(string eventName, string parametersJson);
    }
}
