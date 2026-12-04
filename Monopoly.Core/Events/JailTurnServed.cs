namespace Monopoly.Core.Events
{
    /// <summary>A jailed player waited one turn.</summary>
    public sealed class JailTurnServed : GameEvent
    {
        public JailTurnServed(string playerId, int turnsRemaining) : base(playerId)
        {
            TurnsRemaining = turnsRemaining;
        }

        public int TurnsRemaining { get; }
    }
}
