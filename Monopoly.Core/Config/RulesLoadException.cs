using System;

namespace Monopoly.Core.Config
{
    /// <summary>Thrown when rules.json cannot be read or contains nonsense values.</summary>
    public class RulesLoadException : Exception
    {
        public RulesLoadException(string message) : base(message)
        {
        }

        public RulesLoadException(string message, Exception innerException) : base(message, innerException)
        {
        }
    }
}
