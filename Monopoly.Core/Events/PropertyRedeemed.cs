namespace Monopoly.Core.Events
{
    /// <summary>The owner paid Cost (mortgage value plus interest) and got the space back from its mortgage.</summary>
    public sealed class PropertyRedeemed : GameEvent
    {
        public PropertyRedeemed(string playerId, int spaceIndex, int cost) : base(playerId)
        {
            SpaceIndex = spaceIndex;
            Cost = cost;
        }

        public int SpaceIndex { get; }

        public int Cost { get; }
    }
}
