namespace Monopoly.Core.Events
{
    /// <summary>A player paid rent to the owner. The payer's cash may become negative.</summary>
    public sealed class RentPaid : GameEvent
    {
        public RentPaid(string playerId, string ownerId, int spaceIndex, int amount) : base(playerId)
        {
            OwnerId = ownerId;
            SpaceIndex = spaceIndex;
            Amount = amount;
        }

        public string OwnerId { get; }

        public int SpaceIndex { get; }

        public int Amount { get; }
    }
}
