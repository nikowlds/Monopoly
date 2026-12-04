namespace Monopoly.Core.Events
{
    /// <summary>A player drew a card from the deck.</summary>
    public sealed class CardDrawn : GameEvent
    {
        public CardDrawn(string playerId, string cardId, string text) : this(playerId, cardId, text, "chance")
        {
        }

        public CardDrawn(string playerId, string cardId, string text, string deck) : base(playerId)
        {
            Deck = deck;
            CardId = cardId;
            Text = text;
        }

        public string CardId { get; }

        public string Text { get; }

        /// <summary>"chance" or "fund".</summary>
        public string Deck { get; }
    }
}
