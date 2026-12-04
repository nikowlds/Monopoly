namespace Monopoly.Core.Events
{
    /// <summary>A player kept a get-out-of-jail card.</summary>
    public sealed class JailCardReceived : GameEvent
    {
        public JailCardReceived(string playerId, int cardsHeld) : base(playerId)
        {
            CardsHeld = cardsHeld;
        }

        public int CardsHeld { get; }
    }
}
