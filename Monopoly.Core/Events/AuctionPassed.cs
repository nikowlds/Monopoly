namespace Monopoly.Core.Events
{
    /// <summary>A player gave up bidding (or time ran out for them).</summary>
    public sealed class AuctionPassed : GameEvent
    {
        public AuctionPassed(string playerId, int spaceIndex) : base(playerId)
        {
            SpaceIndex = spaceIndex;
        }

        public int SpaceIndex { get; }
    }
}
