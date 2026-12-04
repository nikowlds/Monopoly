using System;
using System.Collections.Generic;
using System.Threading;

namespace Monopoly.Server.Game
{
    /// <summary>A room: the lobby first, then (after StartGame) one running game. All access goes through Gate.</summary>
    public sealed class Room
    {
        public Room(string code, string hostPlayerId)
        {
            Code = code;
            HostPlayerId = hostPlayerId;
            Status = RoomStatus.Lobby;
        }

        public string Code { get; }
        public string HostPlayerId { get; set; }
        public RoomStatus Status { get; set; }
        public List<RoomMember> Members { get; } = new List<RoomMember>();
        public GameSession? Game { get; set; }

        /// <summary>The host's custom config as text (null = the server's default). Saved with the room.</summary>
        public Monopoly.Contracts.RoomConfigDto? CustomConfig { get; set; }

        /// <summary>The game content built from CustomConfig (null = the server's default).</summary>
        public Monopoly.Server.Services.GameContent? CustomContent { get; set; }

        /// <summary>0 = default; grows with every saved custom config.</summary>
        public int ConfigVersion { get; set; }

        /// <summary>Grows with every change, so clients can tell which update is newer.</summary>
        public int Version { get; set; }

        /// <summary>When the player on turn runs out of time (UTC); null while the clock is not running. Not saved.</summary>
        public DateTime? TurnDeadlineUtc { get; set; }

        /// <summary>When the running auction ends by itself (UTC); null when there is none. Not saved.</summary>
        public DateTime? AuctionDeadlineUtc { get; set; }

        /// <summary>When each player was first seen disconnected during a running game (UTC). Not saved.</summary>
        public Dictionary<string, DateTime> DisconnectedSinceUtc { get; } = new Dictionary<string, DateTime>();

        /// <summary>One command at a time per room.</summary>
        public SemaphoreSlim Gate { get; } = new SemaphoreSlim(1, 1);

        public RoomMember? FindMember(string playerId)
        {
            foreach (RoomMember member in Members)
            {
                if (member.PlayerId == playerId)
                {
                    return member;
                }
            }
            return null;
        }
    }
}
