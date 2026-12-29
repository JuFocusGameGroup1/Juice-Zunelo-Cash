using System;

namespace JuiceZuneloCash.Core.Withdraw
{
    /// <summary>
    /// 提现方式. The doc only says it must be filled in before withdrawing and never defines the
    /// fields, so these three are placeholders to be replaced by whatever the payment provider needs.
    /// </summary>
    [Serializable]
    public sealed class WithdrawMethod
    {
        public string MethodType = "";
        public string AccountName = "";
        public string AccountNumber = "";

        public bool IsFilled =>
            !string.IsNullOrWhiteSpace(MethodType) &&
            !string.IsNullOrWhiteSpace(AccountName) &&
            !string.IsNullOrWhiteSpace(AccountNumber);

        public WithdrawMethod Clone()
        {
            return new WithdrawMethod
            {
                MethodType = MethodType,
                AccountName = AccountName,
                AccountNumber = AccountNumber,
            };
        }
    }
}
