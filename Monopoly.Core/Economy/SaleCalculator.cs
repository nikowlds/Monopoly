namespace Monopoly.Core.Economy
{
    /// <summary>Money paid back by the bank when a player sells a property or one building step.</summary>
    public static class SaleCalculator
    {
        private const long PercentBase = 100;

        /// <summary>Percent of the amount, rounded down. Never negative.</summary>
        public static int Refund(int amount, int percent)
        {
            if (amount <= 0 || percent <= 0)
            {
                return 0;
            }
            return (int)((long)amount * percent / PercentBase);
        }
    }
}
