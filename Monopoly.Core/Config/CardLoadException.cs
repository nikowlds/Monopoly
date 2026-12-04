using System;

namespace Monopoly.Core.Config
{
    /// <summary>Thrown when cards.json cannot be read or a card cannot be built from it.</summary>
    public class CardLoadException : Exception
    {
        public CardLoadException(string message) : base(message)
        {
        }

        public CardLoadException(string message, Exception innerException) : base(message, innerException)
        {
        }
    }
}
