using System;

namespace Monopoly.Core.Config
{
    /// <summary>Thrown when board configuration cannot be read or converted into a board.</summary>
    public class BoardLoadException : Exception
    {
        public BoardLoadException(string message) : base(message)
        {
        }

        public BoardLoadException(string message, Exception innerException) : base(message, innerException)
        {
        }
    }
}
