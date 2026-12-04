using System;
using System.Collections.Generic;
using System.Text;

namespace Monopoly.Core.Validation
{
    /// <summary>Thrown when a board breaks the structural rules. Lists every problem found.</summary>
    public class BoardValidationException : Exception
    {
        public BoardValidationException(IReadOnlyList<BoardValidationError> errors) : base(BuildMessage(errors))
        {
            Errors = errors;
        }

        public IReadOnlyList<BoardValidationError> Errors { get; }

        private static string BuildMessage(IReadOnlyList<BoardValidationError> errors)
        {
            StringBuilder builder = new StringBuilder();
            builder.Append("Board validation failed with ").Append(errors.Count).Append(" error(s):");
            foreach (BoardValidationError error in errors)
            {
                builder.AppendLine().Append(" - ").Append(error.ToString());
            }
            return builder.ToString();
        }
    }
}
