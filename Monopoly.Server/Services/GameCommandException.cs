using System;

namespace Monopoly.Server.Services
{
    /// <summary>A command the server refuses (wrong turn, not allowed now, bad input). The message is shown to the player.</summary>
    public class GameCommandException : Exception
    {
        public GameCommandException(string message) : base(message)
        {
        }
    }
}
