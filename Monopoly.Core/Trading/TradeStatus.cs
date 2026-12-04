namespace Monopoly.Core.Trading
{
    /// <summary>Life cycle of a trade offer: Proposed, then exactly one of the other three.</summary>
    public enum TradeStatus
    {
        Proposed,
        Accepted,
        Rejected,
        Cancelled
    }
}
