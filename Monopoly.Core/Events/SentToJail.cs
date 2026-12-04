namespace Monopoly.Core.Events
{
    /// <summary>A player was sent to jail (teleported, no Start bonus).</summary>
    public sealed class SentToJail : GameEvent
    {
        public SentToJail(string playerId, JailReason reason, int fromIndex, int jailIndex, int turnsToServe) : base(playerId)
        {
            Reason = reason;
            FromIndex = fromIndex;
            JailIndex = jailIndex;
            TurnsToServe = turnsToServe;
        }

        public JailReason Reason { get; }

        public int FromIndex { get; }

        public int JailIndex { get; }

        public int TurnsToServe { get; }
    }
}
