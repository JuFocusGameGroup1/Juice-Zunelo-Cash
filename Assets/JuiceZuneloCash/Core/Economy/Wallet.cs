using System;

namespace JuiceZuneloCash.Core.Economy
{
    /// <summary>
    /// Player cash. 提取界面中的可用金额会扣除提取中的金额:
    /// <see cref="Available"/> is what is left once reviews in progress are locked.
    /// </summary>
    public sealed class Wallet
    {
        private readonly int _decimals;

        public Wallet(int decimals)
        {
            _decimals = decimals;
        }

        /// <summary>Currently held cash (提取界面: 玩家当前已获得金额).</summary>
        public double Balance { get; private set; }

        /// <summary>Cash locked in reviews that are still 提取中.</summary>
        public double Extracting { get; private set; }

        public double LifetimeEarned { get; private set; }

        public double Available => Math.Max(0, Balance - Extracting);

        public event Action Changed;

        public void Credit(double amount)
        {
            if (amount <= 0)
            {
                return;
            }

            Balance = Round(Balance + amount);
            LifetimeEarned = Round(LifetimeEarned + amount);
            Changed?.Invoke();
        }

        /// <summary>Locks cash for a review. Fails when more is requested than is available.</summary>
        public bool TryLock(double amount)
        {
            if (amount <= 0 || amount > Available + 1e-9)
            {
                return false;
            }

            Extracting = Round(Extracting + amount);
            Changed?.Invoke();
            return true;
        }

        /// <summary>A review failed: the locked cash becomes available again.</summary>
        public void Release(double amount)
        {
            Extracting = Math.Max(0, Round(Extracting - amount));
            Changed?.Invoke();
        }

        /// <summary>A review succeeded: the cash leaves the wallet for good.</summary>
        public void ConfirmExtracted(double amount)
        {
            Extracting = Math.Max(0, Round(Extracting - amount));
            Balance = Math.Max(0, Round(Balance - amount));
            Changed?.Invoke();
        }

        /// <summary>
        /// 原生提现层回传最新余额时直接覆盖（对齐 Casual TxSuccessCallBack：覆盖余额而非自己加减）。
        /// 原生层接管审核锁定后本地不再保留锁定金额，因此 Extracting 清零、Available 与 Balance 一致。
        /// </summary>
        public void OverwriteFromNative(double balance)
        {
            if (double.IsNaN(balance) || double.IsInfinity(balance))
            {
                return;
            }

            Balance = Round(Math.Max(0d, balance));
            Extracting = 0d;
            Changed?.Invoke();
        }

        public void SetState(double balance, double extracting, double lifetimeEarned)
        {
            Balance = balance;
            Extracting = extracting;
            LifetimeEarned = lifetimeEarned;
            Changed?.Invoke();
        }

        /// <summary>Cash rounds half away from zero, the way people expect money to round.</summary>
        private double Round(double value)
        {
            return Math.Round(value, _decimals, MidpointRounding.AwayFromZero);
        }
    }
}
