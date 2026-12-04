using System;

namespace Monopoly.Server.Data
{
    /// <summary>A player identity: a name and a secret token (only its hash is stored). No passwords at this stage.</summary>
    public class PlayerAccount
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string TokenHash { get; set; } = string.Empty;
        public DateTime CreatedUtc { get; set; }
    }
}
