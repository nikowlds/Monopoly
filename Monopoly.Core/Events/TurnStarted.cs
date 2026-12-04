namespace Monopoly.Core.Events
{
    /// <summary>A player's turn begins.</summary>
    public sealed class TurnStarted : GameEvent
    {
        public TurnStarted(string playerId) : base(playerId)
        {
        }
    }
}
