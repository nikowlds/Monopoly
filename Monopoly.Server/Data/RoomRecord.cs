using System;

namespace Monopoly.Server.Data
{
    /// <summary>One saved room (lobby or game). The whole room is stored as one JSON document.</summary>
    public class RoomRecord
    {
        public string Code { get; set; } = string.Empty;
        public string HostPlayerId { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public string Json { get; set; } = string.Empty;
        public DateTime UpdatedUtc { get; set; }
    }
}
