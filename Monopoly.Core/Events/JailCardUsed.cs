namespace Monopoly.Core.Events
{
    /// <summary>A jailed player used a get-out-of-jail card.</summary>
    public sealed class JailCardUsed : GameEvent
    {
        public JailCardUsed(string playerId, int cardsLeft) : base(playerId)
        {
            CardsLeft = cardsLeft;
        }

        public int CardsLeft { get; }
    }
}
