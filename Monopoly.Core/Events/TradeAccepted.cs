using Monopoly.Core.Trading;

namespace Monopoly.Core.Events
{
    /// <summary>The trade was executed. PlayerId is the proposer; Offered went to the target and Requested to the proposer.</summary>
    public sealed class TradeAccepted : GameEvent
    {
        public TradeAccepted(string playerId, int offerId, string targetId, TradeSide offered, TradeSide requested) : base(playerId)
        {
            OfferId = offerId;
            TargetId = targetId;
            Offered = offered;
            Requested = requested;
        }

        public int OfferId { get; }
        public string TargetId { get; }
        public TradeSide Offered { get; }
        public TradeSide Requested { get; }
    }
}
