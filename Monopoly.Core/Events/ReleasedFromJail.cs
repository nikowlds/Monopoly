namespace Monopoly.Core.Events
{
    /// <summary>A player left jail.</summary>
    public sealed class ReleasedFromJail : GameEvent
    {
        public ReleasedFromJail(string playerId, JailReleaseReason reason) : base(playerId)
        {
            Reason = reason;
        }

        public JailReleaseReason Reason { get; }
    }
}
