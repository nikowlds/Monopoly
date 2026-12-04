using System;

namespace Monopoly.Core.Cards
{
    /// <summary>Names of the card decks used in cards.json ("deck") and board.json (Chance space "deck").</summary>
    public static class DeckNames
    {
        public const string Chance = "chance";
        public const string Fund = "fund";

        /// <summary>Empty or missing means the Chance deck; the result is lower case.</summary>
        public static string Normalize(string? name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return Chance;
            }
            return name.Trim().ToLowerInvariant();
        }

        public static bool IsKnown(string name)
        {
            return string.Equals(name, Chance, StringComparison.Ordinal) || string.Equals(name, Fund, StringComparison.Ordinal);
        }
    }
}
