namespace Monopoly.Core.Events
{
    /// <summary>PlayerId proposed a trade to TargetId.</summary>
    public sealed class TradeProposed : GameEvent
    {
        public TradeProposed(string playerId, int offerId, string targetId, int? counterToOfferId) : base(playerId)
        {
            OfferId = offerId;
            TargetId = targetId;
            CounterToOfferId = counterToOfferId;
        }

        public int OfferId { get; }
        public string TargetId { get; }
        public int? CounterToOfferId { get; }
    }
}
