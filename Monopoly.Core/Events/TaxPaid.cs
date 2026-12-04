namespace Monopoly.Core.Events
{
    /// <summary>A player paid tax to the bank.</summary>
    public sealed class TaxPaid : GameEvent
    {
        public TaxPaid(string playerId, int spaceIndex, int amount) : base(playerId)
        {
            SpaceIndex = spaceIndex;
            Amount = amount;
        }

        public int SpaceIndex { get; }

        public int Amount { get; }
    }
}
