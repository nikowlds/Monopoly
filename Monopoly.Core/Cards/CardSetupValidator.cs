using System.Collections.Generic;

namespace Monopoly.Core.Cards
{
    /// <summary>Checks the cards against the board: at least one card, unique ids, and each effect's own rules.</summary>
    public static class CardSetupValidator
    {
        public static void Validate(IReadOnlyList<Card> cards, Board board)
        {
            IReadOnlyList<string> problems = GetProblems(cards, board);
            if (problems.Count > 0)
            {
                throw new CardSetupException(problems);
            }
        }

        public static IReadOnlyList<string> GetProblems(IReadOnlyList<Card> cards, Board board)
        {
            List<string> problems = new List<string>();
            if (cards.Count == 0)
            {
                problems.Add("The deck has no cards.");
            }

            HashSet<string> ids = new HashSet<string>();
            foreach (Card card in cards)
            {
                if (!ids.Add(card.Id))
                {
                    problems.Add("Card id '" + card.Id + "' is used more than once.");
                }
                if (!DeckNames.IsKnown(card.DeckName))
                {
                    problems.Add("Card '" + card.Id + "': unknown deck '" + card.DeckName + "' (use \"chance\" or \"fund\").");
                }
                problems.AddRange(card.Effect.Validate(board));
            }
            return problems;
        }
    }
}
