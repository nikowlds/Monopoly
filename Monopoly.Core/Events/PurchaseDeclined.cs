namespace Monopoly.Core.Events
{
    /// <summary>The player decided not to buy the space they landed on.</summary>
    public sealed class PurchaseDeclined : GameEvent
    {
        public PurchaseDeclined(string playerId, int spaceIndex) : base(playerId)
        {
            SpaceIndex = spaceIndex;
        }

        public int SpaceIndex { get; }
    }
}
