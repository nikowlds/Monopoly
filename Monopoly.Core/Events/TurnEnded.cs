namespace Monopoly.Core.Events
{
    /// <summary>A player's turn ended.</summary>
    public sealed class TurnEnded : GameEvent
    {
        public TurnEnded(string playerId) : base(playerId)
        {
        }
    }
}
