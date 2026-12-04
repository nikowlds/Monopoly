using System;
using System.Collections.Generic;
using System.Text;

namespace Monopoly.Core.Cards
{
    /// <summary>Thrown when the cards do not fit the board (e.g. a move card aims outside the board).</summary>
    public class CardSetupException : Exception
    {
        public CardSetupException(IReadOnlyList<string> problems) : base(BuildMessage(problems))
        {
            Problems = problems;
        }

        public IReadOnlyList<string> Problems { get; }

        private static string BuildMessage(IReadOnlyList<string> problems)
        {
            StringBuilder builder = new StringBuilder();
            builder.Append("Card setup is invalid (").Append(problems.Count).Append(" problem(s)):");
            foreach (string problem in problems)
            {
                builder.AppendLine().Append(" - ").Append(problem);
            }
            return builder.ToString();
        }
    }
}
