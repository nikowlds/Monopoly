using System;

namespace Monopoly.Core.Trading
{
    /// <summary>
    /// A proposal from one player (proposer, "A") to another (target, "B").
    /// Offered = what A gives, Requested = what B gives. Only TradeService changes the status.
    /// </summary>
    public sealed class TradeOffer
    {
        public TradeOffer(int id, string proposerId, string targetId, TradeSide offered, TradeSide requested, int? counterToOfferId)
        {
            if (offered == null)
            {
                throw new ArgumentNullException(nameof(offered));
            }
            if (requested == null)
            {
                throw new ArgumentNullException(nameof(requested));
            }
            Id = id;
            ProposerId = proposerId;
            TargetId = targetId;
            Offered = offered;
            Requested = requested;
            CounterToOfferId = counterToOfferId;
            Status = TradeStatus.Proposed;
        }

        public int Id { get; }
        public string ProposerId { get; }
        public string TargetId { get; }

        /// <summary>What the proposer gives.</summary>
        public TradeSide Offered { get; }

        /// <summary>What the target gives.</summary>
        public TradeSide Requested { get; }

        /// <summary>Set when this offer is a counter-offer to an earlier one.</summary>
        public int? CounterToOfferId { get; }

        public TradeStatus Status { get; internal set; }
    }
}
