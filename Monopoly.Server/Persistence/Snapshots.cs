using System.Collections.Generic;
using Monopoly.Core.Turns;
using Monopoly.Server.Game;

namespace Monopoly.Server.Persistence
{
    /// <summary>The JSON document saved for a room. Plain data only.</summary>
    public class RoomSnapshot
    {
        public int Format { get; set; } = 1;
        public string Code { get; set; } = string.Empty;
        public string HostPlayerId { get; set; } = string.Empty;
        public RoomStatus Status { get; set; }
        public int Version { get; set; }
        public List<MemberSnapshot> Members { get; set; } = new List<MemberSnapshot>();
        public GameSnapshot? Game { get; set; }
        public int ConfigVersion { get; set; }
        public string? CustomBoardJson { get; set; }
        public string? CustomCardsJson { get; set; }
        public string? CustomRulesJson { get; set; }
    }

    public class MemberSnapshot
    {
        public string PlayerId { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
    }

    public class GameSnapshot
    {
        public int CurrentPlayerIndex { get; set; }
        public List<PlayerSnapshot> Players { get; set; } = new List<PlayerSnapshot>();
        public List<BuildingSnapshot> Buildings { get; set; } = new List<BuildingSnapshot>();
        public List<int> MortgagedSpaces { get; set; } = new List<int>();
        public List<string> DeckPile { get; set; } = new List<string>();
        public List<string> DeckHeld { get; set; } = new List<string>();
        public List<string> FundPile { get; set; } = new List<string>();
        public List<string> FundHeld { get; set; } = new List<string>();
        public TurnEngineSnapshot Engine { get; set; } = new TurnEngineSnapshot();
    }

    public class PlayerSnapshot
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public int Cash { get; set; }
        public int Position { get; set; }
        public int GetOutOfJailCards { get; set; }
        public bool IsInJail { get; set; }
        public int JailTurnsRemaining { get; set; }
        public bool IsBankrupt { get; set; }
        public List<int> OwnedSpaces { get; set; } = new List<int>();
    }

    public class BuildingSnapshot
    {
        public int SpaceIndex { get; set; }
        public int Level { get; set; }
    }
}
