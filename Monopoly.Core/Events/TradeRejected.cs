namespace Monopoly.Core.Events
{
    /// <summary>PlayerId (the target of the offer) rejected it. A counter-offer also rejects the original.</summary>
    public sealed class TradeRejected : GameEvent
    {
        public TradeRejected(string playerId, int offerId, string proposerId) : base(playerId)
        {
            OfferId = offerId;
            ProposerId = proposerId;
        }

        public int OfferId { get; }
        public string ProposerId { get; }
    }
}
