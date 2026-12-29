using System;

namespace JuiceZuneloCash.Core.Withdraw
{
    /// <summary>
    /// One row of the 提取记录界面. Times are stored as UTC ticks because JsonUtility cannot
    /// serialise DateTime.
    /// </summary>
    [Serializable]
    public sealed class ReviewEntry
    {
        public string Id;
        public long SubmittedUtcTicks;
        public double Amount;
        public ReviewStatus Status;
        public long StatusChangedUtcTicks;
        public int Round;

        public ReviewEntry()
        {
        }

        public ReviewEntry(string id, DateTime submittedUtc, double amount, int round)
        {
            Id = id;
            SubmittedUtcTicks = submittedUtc.Ticks;
            Amount = amount;
            Status = ReviewStatus.Extracting;
            StatusChangedUtcTicks = submittedUtc.Ticks;
            Round = round;
        }

        public DateTime SubmittedUtc => new DateTime(SubmittedUtcTicks, DateTimeKind.Utc);

        public DateTime StatusChangedUtc => new DateTime(StatusChangedUtcTicks, DateTimeKind.Utc);

        internal void Fail(DateTime utcNow)
        {
            Status = ReviewStatus.Failed;
            StatusChangedUtcTicks = utcNow.Ticks;
        }

        internal void Complete(DateTime utcNow)
        {
            Status = ReviewStatus.Success;
            StatusChangedUtcTicks = utcNow.Ticks;
        }
    }
}
