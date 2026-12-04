namespace Monopoly.Core.Events
{
    /// <summary>A player bid in the auction.</summary>
    public sealed class AuctionBidPlaced : GameEvent
    {
        public AuctionBidPlaced(string playerId, int spaceIndex, int amount) : base(playerId)
        {
            SpaceIndex = spaceIndex;
            Amount = amount;
        }

        public int SpaceIndex { get; }

        public int Amount { get; }
    }
}
