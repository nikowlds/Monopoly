namespace Monopoly.Contracts
{
    /// <summary>Body of POST /api/players.</summary>
    public sealed class CreatePlayerRequest
    {
        public string Name { get; set; } = string.Empty;
    }

    /// <summary>The new identity. The token is secret and is the only way back to this identity.</summary>
    public sealed class CreatePlayerResponse
    {
        public string PlayerId { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Token { get; set; } = string.Empty;
    }
}
