namespace Monopoly.Core.Events
{
    /// <summary>The owner mortgaged a space and received Amount from the bank.</summary>
    public sealed class PropertyMortgaged : GameEvent
    {
        public PropertyMortgaged(string playerId, int spaceIndex, int amount) : base(playerId)
        {
            SpaceIndex = spaceIndex;
            Amount = amount;
        }

        public int SpaceIndex { get; }

        public int Amount { get; }
    }
}
