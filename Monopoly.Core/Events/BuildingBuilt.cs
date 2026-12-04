namespace Monopoly.Core.Events
{
    /// <summary>A house (or the hotel) was built.</summary>
    public sealed class BuildingBuilt : GameEvent
    {
        public BuildingBuilt(string playerId, int spaceIndex, int newLevel, int cost, bool isHotel) : base(playerId)
        {
            SpaceIndex = spaceIndex;
            NewLevel = newLevel;
            Cost = cost;
            IsHotel = isHotel;
        }

        public int SpaceIndex { get; }

        public int NewLevel { get; }

        public int Cost { get; }

        public bool IsHotel { get; }
    }
}
