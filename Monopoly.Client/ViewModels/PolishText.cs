using System.Text;

namespace Monopoly.Client.ViewModels
{
    /// <summary>Small helpers for Polish texts: money and plural forms.</summary>
    public static class PolishText
    {
        // The currency is not decided yet (TODO: ustalić); it is written in this one place.
        private const string CurrencySuffix = " zł";
        private const int GroupSize = 3;

        public static string Money(int amount)
        {
            string digits = (amount < 0 ? -(long)amount : amount).ToString();
            StringBuilder builder = new StringBuilder();
            for (int i = 0; i < digits.Length; i++)
            {
                if (i > 0 && (digits.Length - i) % GroupSize == 0)
                {
                    builder.Append(' ');
                }
                builder.Append(digits[i]);
            }
            return (amount < 0 ? "-" : string.Empty) + builder + CurrencySuffix;
        }

        /// <summary>Polish plural: 1 domek, 2 domki, 5 domków, 22 domki.</summary>
        public static string Plural(int count, string one, string few, string many)
        {
            if (count == 1)
            {
                return one;
            }
            int lastDigit = count % 10;
            int lastTwo = count % 100;
            if (lastDigit >= 2 && lastDigit <= 4 && !(lastTwo >= 12 && lastTwo <= 14))
            {
                return few;
            }
            return many;
        }
    }
}
