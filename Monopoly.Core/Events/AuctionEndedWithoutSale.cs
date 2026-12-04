namespace Monopoly.Core.Events
{
    /// <summary>Nobody bid, so the space stays free. PlayerId is the player whose turn it is.</summary>
    public sealed class AuctionEndedWithoutSale : GameEvent
    {
        public AuctionEndedWithoutSale(string playerId, int spaceIndex) : base(playerId)
        {
            SpaceIndex = spaceIndex;
        }

        public int SpaceIndex { get; }
    }
}
