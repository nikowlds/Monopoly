namespace Monopoly.Core.Events
{
    /// <summary>Base class of domain events returned by the engine. Events are immutable facts, not UI commands.</summary>
    public abstract class GameEvent
    {
        protected GameEvent(string playerId)
        {
            PlayerId = playerId;
        }

        public string PlayerId { get; }
    }
}
