using System;
using System.Collections.Generic;
using System.Text;

namespace Monopoly.Core.Validation
{
    /// <summary>Thrown when board.json and rules.json do not fit together (e.g. wrong table lengths).</summary>
    public class GameSetupException : Exception
    {
        public GameSetupException(IReadOnlyList<string> problems) : base(BuildMessage(problems))
        {
            Problems = problems;
        }

        public IReadOnlyList<string> Problems { get; }

        private static string BuildMessage(IReadOnlyList<string> problems)
        {
            StringBuilder builder = new StringBuilder();
            builder.Append("Game setup is inconsistent (").Append(problems.Count).Append(" problem(s)):");
            foreach (string problem in problems)
            {
                builder.AppendLine().Append(" - ").Append(problem);
            }
            return builder.ToString();
        }
    }
}
