using System.Collections.Generic;
using System.Text.Json;

namespace Monopoly.Contracts
{
    /// <summary>Sent to everybody in a room after every command: the new domain events plus the full state.</summary>
    public class RoomUpdateDto
    {
        /// <summary>Which command caused this update ("RollDice", "JoinRoom", ...; "Connected"/"Disconnected" for presence changes).</summary>
        public string Command { get; set; } = string.Empty;
        public string RoomCode { get; set; } = string.Empty;

        /// <summary>Grows with every change of the room. Presence updates keep the same version.</summary>
        public int Version { get; set; }

        public List<EventDto> Events { get; set; } = new List<EventDto>();
        public RoomStateDto State { get; set; } = new RoomStateDto();
    }

    /// <summary>One domain event from Monopoly.Core: its class name and its public properties as JSON.</summary>
    public class EventDto
    {
        public string Type { get; set; } = string.Empty;
        public JsonElement Data { get; set; }
    }

    public class RoomStateDto
    {
        public string RoomCode { get; set; } = string.Empty;

        /// <summary>Lobby, InProgress or Finished.</summary>
        public string Status { get; set; } = string.Empty;
        public string HostPlayerId { get; set; } = string.Empty;
        public int MinPlayers { get; set; }
        public int MaxPlayers { get; set; }

        /// <summary>0 = the server's default config; grows each time the host saves a custom one.</summary>
        public int ConfigVersion { get; set; }
        public List<MemberDto> Members { get; set; } = new List<MemberDto>();

        /// <summary>Null until the game starts.</summary>
        public GameStateDto? Game { get; set; }
    }

    public class MemberDto
    {
        public string PlayerId { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public int Seat { get; set; }
        public bool Connected { get; set; }

        /// <summary>Changes whenever the player's pawn picture changes; empty = no picture.</summary>
        public string AvatarHash { get; set; } = string.Empty;
    }

    /// <summary>The three config files of a room as JSON text (the host can edit them in the lobby).</summary>
    public class RoomConfigDto
    {
        public string BoardJson { get; set; } = string.Empty;
        public string CardsJson { get; set; } = string.Empty;
        public string RulesJson { get; set; } = string.Empty;
    }

    public class GameStateDto
    {
        public string CurrentPlayerId { get; set; } = string.Empty;

        /// <summary>AwaitingRoll, AwaitingEndTurn or Auction.</summary>
        public string Phase { get; set; } = string.Empty;
        public int? PendingPurchaseSpaceIndex { get; set; }
        public bool IsGameOver { get; set; }
        public string? WinnerId { get; set; }
        public List<PlayerStateDto> Players { get; set; } = new List<PlayerStateDto>();

        /// <summary>Only spaces that have at least one house (level = houses, or maxHouses + 1 for a hotel).</summary>
        public List<BuildingDto> Buildings { get; set; } = new List<BuildingDto>();

        /// <summary>Indices of mortgaged spaces.</summary>
        public List<int> MortgagedSpaces { get; set; } = new List<int>();
        public List<TradeOfferDto> OpenTrades { get; set; } = new List<TradeOfferDto>();

        /// <summary>
        /// Commands (ContractNames) the player on turn can send right now: RollDice, BuyProperty, DeclineBuy, PayJailFine,
        /// UseJailCard, EndTurn. Chosen by the server; the client only shows or hides buttons from it.
        /// </summary>
        public List<string> AllowedCommands { get; set; } = new List<string>();

        /// <summary>The auction in progress, or null.</summary>
        public AuctionDto? Auction { get; set; }

        /// <summary>Seconds left on the turn clock (it runs after the roll), or null when it is not running.</summary>
        public int? TurnSecondsLeft { get; set; }
    }

    public class AuctionDto
    {
        public int SpaceIndex { get; set; }
        public int HighBid { get; set; }
        public string? HighBidderId { get; set; }
        public int NextMinimumBid { get; set; }
        public List<string> ParticipantIds { get; set; } = new List<string>();
        public List<string> PassedIds { get; set; } = new List<string>();

        /// <summary>Seconds until the auction ends by itself; every bid resets it.</summary>
        public int SecondsLeft { get; set; }
    }

    public class PlayerStateDto
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public int Cash { get; set; }
        public int Position { get; set; }
        public List<int> OwnedSpaces { get; set; } = new List<int>();
        public int JailCards { get; set; }
        public bool IsInJail { get; set; }
        public int JailTurnsRemaining { get; set; }
        public bool IsBankrupt { get; set; }
    }

    public class BuildingDto
    {
        public int SpaceIndex { get; set; }
        public int Level { get; set; }
    }

    public class TradeOfferDto
    {
        public int Id { get; set; }
        public string ProposerId { get; set; } = string.Empty;
        public string TargetId { get; set; } = string.Empty;
        public TradeSideDto Offered { get; set; } = new TradeSideDto();
        public TradeSideDto Requested { get; set; } = new TradeSideDto();
        public int? CounterToOfferId { get; set; }
    }

    /// <summary>What one player gives in a trade. Also the input of the ProposeTrade command.</summary>
    public class TradeSideDto
    {
        public int Cash { get; set; }
        public List<int> SpaceIndices { get; set; } = new List<int>();
        public int JailCards { get; set; }
    }
}
