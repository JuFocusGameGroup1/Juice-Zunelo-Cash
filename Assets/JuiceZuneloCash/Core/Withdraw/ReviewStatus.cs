namespace JuiceZuneloCash.Core.Withdraw
{
    public enum ReviewStatus
    {
        /// <summary>提取中.</summary>
        Extracting = 0,

        /// <summary>提取失败: the 7-day countdown ran out.</summary>
        Failed = 1,

        /// <summary>Only reachable through CompleteReview (future server).</summary>
        Success = 2,
    }
}
