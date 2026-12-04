using System.Collections.Generic;

namespace Monopoly.Core.Events
{
    /// <summary>A card made a player pay the same amount to each listed player. The payer's balance may go negative.</summary>
    public sealed class CardPaidToPlayers : GameEvent
    {
        public CardPaidToPlayers(string playerId, int amountPerPlayer, IReadOnlyList<string> recipientIds) : base(playerId)
        {
            AmountPerPlayer = amountPerPlayer;
            RecipientIds = recipientIds;
        }

        public int AmountPerPlayer { get; }

        public IReadOnlyList<string> RecipientIds { get; }
    }
}
