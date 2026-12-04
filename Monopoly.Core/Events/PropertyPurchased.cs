namespace Monopoly.Core.Events
{
    /// <summary>A player bought a space from the bank.</summary>
    public sealed class PropertyPurchased : GameEvent
    {
        public PropertyPurchased(string playerId, int spaceIndex, int price) : base(playerId)
        {
            SpaceIndex = spaceIndex;
            Price = price;
        }

        public int SpaceIndex { get; }

        public int Price { get; }
    }
}
