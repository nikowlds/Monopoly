namespace Monopoly.Core.Events
{
    /// <summary>A player passed or landed on Start and received the bonus.</summary>
    public sealed class PassedStart : GameEvent
    {
        public PassedStart(string playerId, int amount, bool landedExactly) : base(playerId)
        {
            Amount = amount;
            LandedExactly = landedExactly;
        }

        public int Amount { get; }

        public bool LandedExactly { get; }
    }
}
