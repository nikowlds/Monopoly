namespace Monopoly.Core.Events
{
    /// <summary>One building step (a house, or the hotel back to houses) was sold to the bank.</summary>
    public sealed class BuildingSold : GameEvent
    {
        public BuildingSold(string playerId, int spaceIndex, int newLevel, int refund, bool automatic) : base(playerId)
        {
            SpaceIndex = spaceIndex;
            NewLevel = newLevel;
            Refund = refund;
            Automatic = automatic;
        }

        public int SpaceIndex { get; }

        public int NewLevel { get; }

        public int Refund { get; }

        public bool Automatic { get; }
    }
}
