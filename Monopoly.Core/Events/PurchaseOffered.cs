namespace Monopoly.Core.Events
{
    /// <summary>A player stands on a free space and may buy it (declining needs no action).</summary>
    public sealed class PurchaseOffered : GameEvent
    {
        public PurchaseOffered(string playerId, int spaceIndex, int price) : base(playerId)
        {
            SpaceIndex = spaceIndex;
            Price = price;
        }

        public int SpaceIndex { get; }

        public int Price { get; }
    }
}
