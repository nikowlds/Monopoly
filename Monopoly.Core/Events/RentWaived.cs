namespace Monopoly.Core.Events
{
    /// <summary>No rent was charged.</summary>
    public sealed class RentWaived : GameEvent
    {
        public RentWaived(string playerId, string ownerId, int spaceIndex, RentWaivedReason reason) : base(playerId)
        {
            OwnerId = ownerId;
            SpaceIndex = spaceIndex;
            Reason = reason;
        }

        public string OwnerId { get; }

        public int SpaceIndex { get; }

        public RentWaivedReason Reason { get; }
    }
}
