using System;

namespace JuiceZuneloCash.Core.Analytics
{
    /// <summary>
    /// Persisted state for activity_withdraw quarter reporting (0/25/50/75/100) so stage restarts
    /// or app restarts do not lose task_start or re-report reached milestones.
    /// </summary>
    [Serializable]
    public sealed class WithdrawAnalyticsState
    {
        public long TaskStart;
        public int Stage = -1;
        public int Cycle = -1;
        public int Quarter = -1;
        public bool Completed;

        public WithdrawAnalyticsState Clone() => (WithdrawAnalyticsState)MemberwiseClone();
    }
}
