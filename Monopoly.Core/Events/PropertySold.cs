namespace Monopoly.Core.Events
{
    /// <summary>A property was sold back to the bank and is free to buy again.</summary>
    public sealed class PropertySold : GameEvent
    {
        public PropertySold(string playerId, int spaceIndex, int refund, bool automatic) : base(playerId)
        {
            SpaceIndex = spaceIndex;
            Refund = refund;
            Automatic = automatic;
        }

        public int SpaceIndex { get; }

        public int Refund { get; }

        public bool Automatic { get; }
    }
}
