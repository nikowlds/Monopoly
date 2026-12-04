namespace Monopoly.Core.Events
{
    /// <summary>A player moved forward along the board.</summary>
    public sealed class PlayerMoved : GameEvent
    {
        public PlayerMoved(string playerId, int fromIndex, int toIndex, int steps) : base(playerId)
        {
            FromIndex = fromIndex;
            ToIndex = toIndex;
            Steps = steps;
        }

        public int FromIndex { get; }

        public int ToIndex { get; }

        public int Steps { get; }
    }
}
