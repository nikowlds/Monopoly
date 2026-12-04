namespace Monopoly.Core.Events
{
    /// <summary>A card paid a player money from the bank.</summary>
    public sealed class CardCashReceived : GameEvent
    {
        public CardCashReceived(string playerId, int amount) : base(playerId)
        {
            Amount = amount;
        }

        public int Amount { get; }
    }
}
