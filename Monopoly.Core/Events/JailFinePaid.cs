namespace Monopoly.Core.Events
{
    /// <summary>A jailed player paid the fine.</summary>
    public sealed class JailFinePaid : GameEvent
    {
        public JailFinePaid(string playerId, int amount) : base(playerId)
        {
            Amount = amount;
        }

        public int Amount { get; }
    }
}
