namespace Monopoly.Core.Turns
{
    public enum TurnPhase
    {
        /// <summary>The current player has to roll the dice (first roll, or after a double). A jailed player may pay the fine first.</summary>
        AwaitingRoll,

        /// <summary>Nothing more to roll. Only EndTurn (and, right after being jailed, a get-out-of-jail card) is allowed.</summary>
        AwaitingEndTurn,

        /// <summary>A space nobody bought is being auctioned. Only bids, passes and trades are allowed until it ends.</summary>
        Auction
    }
}
