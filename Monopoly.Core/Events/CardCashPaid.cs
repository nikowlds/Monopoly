namespace Monopoly.Core.Events
{
    /// <summary>A card made a player pay money to the bank. The balance may go negative.</summary>
    public sealed class CardCashPaid : GameEvent
    {
        public CardCashPaid(string playerId, int amount) : base(playerId)
        {
            Amount = amount;
        }

        public int Amount { get; }
    }
}
