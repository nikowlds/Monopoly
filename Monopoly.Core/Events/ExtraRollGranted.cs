namespace Monopoly.Core.Events
{
    /// <summary>A double was rolled, so the same player rolls again.</summary>
    public sealed class ExtraRollGranted : GameEvent
    {
        public ExtraRollGranted(string playerId, int consecutiveDoubles) : base(playerId)
        {
            ConsecutiveDoubles = consecutiveDoubles;
        }

        public int ConsecutiveDoubles { get; }
    }
}
