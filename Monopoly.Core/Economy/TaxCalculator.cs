using System;
using Monopoly.Core.Config;

namespace Monopoly.Core.Economy
{
    /// <summary>Tax = percent of the player's current cash, rounded as configured in rules.json.</summary>
    public static class TaxCalculator
    {
        private const long PercentBase = 100;

        public static int Calculate(int cash, int percent, TaxRoundingMode rounding)
        {
            if (cash <= 0 || percent <= 0)
            {
                return 0;
            }

            long scaled = (long)cash * percent;
            long tax;
            switch (rounding)
            {
                case TaxRoundingMode.Down:
                    tax = scaled / PercentBase;
                    break;
                case TaxRoundingMode.Up:
                    tax = (scaled + PercentBase - 1) / PercentBase;
                    break;
                case TaxRoundingMode.Nearest:
                    tax = (scaled + PercentBase / 2) / PercentBase;
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(rounding), "Unknown tax rounding mode.");
            }
            return (int)tax;
        }
    }
}
