using System.Collections.Generic;

namespace Monopoly.Core.Events
{
    /// <summary>A player lost. Their properties went back to the bank and are free to buy again.</summary>
    public sealed class PlayerBankrupt : GameEvent
    {
        public PlayerBankrupt(string playerId, BankruptcyReason reason, IReadOnlyList<int> releasedSpaces) : base(playerId)
        {
            Reason = reason;
            ReleasedSpaces = releasedSpaces;
        }

        public BankruptcyReason Reason { get; }

        /// <summary>Indices of the spaces that returned to the bank.</summary>
        public IReadOnlyList<int> ReleasedSpaces { get; }
    }
}
