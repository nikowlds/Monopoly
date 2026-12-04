namespace Monopoly.Contracts
{
    /// <summary>Paths and method names of the server protocol, shared by the server and the client.</summary>
    public static class ContractNames
    {
        public const string HubPath = "/game";
        public const string CreatePlayerPath = "/api/players";

        /// <summary>The message the server sends to everybody in a room after every change.</summary>
        public const string UpdateMethod = "Update";

        // Hub commands (the method names of GameHub).
        public const string CreateRoom = "CreateRoom";
        public const string JoinRoom = "JoinRoom";
        public const string StartGame = "StartGame";
        public const string RollDice = "RollDice";
        public const string BuyProperty = "BuyProperty";
        public const string DeclineBuy = "DeclineBuy";
        public const string BuildHouse = "BuildHouse";
        public const string SellHouse = "SellHouse";
        public const string SellProperty = "SellProperty";
        public const string PayJailFine = "PayJailFine";
        public const string UseJailCard = "UseJailCard";
        public const string EndTurn = "EndTurn";
        public const string MortgageProperty = "MortgageProperty";
        public const string RedeemProperty = "RedeemProperty";
        public const string Bid = "Bid";
        public const string PassAuction = "PassAuction";
        public const string SetAvatar = "SetAvatar";
        public const string GetRoomConfig = "GetRoomConfig";
        public const string SetRoomConfig = "SetRoomConfig";

        /// <summary>Host only, lobby only: throws away the room's custom settings and goes back to the server's defaults.</summary>
        public const string ResetRoomConfig = "ResetRoomConfig";

        /// <summary>GET /api/avatars/{playerId} returns the player's pawn picture (PNG).</summary>
        public const string AvatarPath = "/api/avatars/";
        public const string DeclareBankruptcy = "DeclareBankruptcy";

        /// <summary>Leaves the room for good: removed in the lobby, bankruptcy in a running game.</summary>
        public const string LeaveRoom = "LeaveRoom";
        public const string ProposeTrade = "ProposeTrade";
        public const string AcceptTrade = "AcceptTrade";
        public const string RejectTrade = "RejectTrade";
        public const string CancelTrade = "CancelTrade";

        // Game phases as they appear in GameStateDto.Phase.
        public const string PhaseAwaitingRoll = "AwaitingRoll";
        public const string PhaseAwaitingEndTurn = "AwaitingEndTurn";
        public const string PhaseAuction = "Auction";

        // Room statuses as they appear in RoomStateDto.Status.
        public const string RoomLobby = "Lobby";
        public const string RoomInProgress = "InProgress";
        public const string RoomFinished = "Finished";
    }
}
