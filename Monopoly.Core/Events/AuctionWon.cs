namespace Monopoly.Core.Events
{
    /// <summary>The auction is over: PlayerId won the space and paid the bid.</summary>
    public sealed class AuctionWon : GameEvent
    {
        public AuctionWon(string playerId, int spaceIndex, int amount) : base(playerId)
        {
            SpaceIndex = spaceIndex;
            Amount = amount;
        }

        public int SpaceIndex { get; }

        public int Amount { get; }
    }
}
