namespace Monopoly.Core.Events
{
    /// <summary>A space nobody bought goes to auction. PlayerId is the player who declined to buy it.</summary>
    public sealed class AuctionStarted : GameEvent
    {
        public AuctionStarted(string playerId, int spaceIndex, int minBid) : base(playerId)
        {
            SpaceIndex = spaceIndex;
            MinBid = minBid;
        }

        public int SpaceIndex { get; }

        public int MinBid { get; }
    }
}
