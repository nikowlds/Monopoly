using Monopoly.Core.Trading;

namespace Monopoly.Core.Events
{
    /// <summary>The offer is void: withdrawn by the proposer, or no longer valid when the target tried to accept it.</summary>
    public sealed class TradeCancelled : GameEvent
    {
        public TradeCancelled(string playerId, int offerId, TradeCancelReason reason, string details) : base(playerId)
        {
            OfferId = offerId;
            Reason = reason;
            Details = details;
        }

        public int OfferId { get; }
        public TradeCancelReason Reason { get; }

        /// <summary>Readable explanation of what stopped being valid (empty for a withdrawal).</summary>
        public string Details { get; }
    }
}
