namespace Monopoly.Core.Turns
{
    /// <summary>
    /// The private state of a TurnEngine that is not part of GameState, so a game can be saved and resumed.
    /// Plain data, safe to serialize.
    /// </summary>
    public class TurnEngineSnapshot
    {
        public TurnPhase Phase { get; set; }
        public int DoublesInRow { get; set; }
        public bool JailedThisTurn { get; set; }
        public bool SoldThisTurn { get; set; }
        public int? PendingPurchaseSpaceIndex { get; set; }
        public bool IsGameOver { get; set; }
        public string? WinnerId { get; set; }

        /// <summary>The phase to go back to when the auction ends.</summary>
        public TurnPhase PhaseAfterAuction { get; set; }

        /// <summary>Null when no auction is running.</summary>
        public AuctionSnapshot? Auction { get; set; }
    }

    /// <summary>Plain data of a running auction (for saving).</summary>
    public class AuctionSnapshot
    {
        public int SpaceIndex { get; set; }
        public int MinBid { get; set; }
        public int MinIncrement { get; set; }
        public int HighBid { get; set; }
        public string? HighBidderId { get; set; }
        public System.Collections.Generic.List<string> ParticipantIds { get; set; } = new System.Collections.Generic.List<string>();
        public System.Collections.Generic.List<string> PassedIds { get; set; } = new System.Collections.Generic.List<string>();
    }
}
