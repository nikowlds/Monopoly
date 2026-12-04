using System;
using Monopoly.Core.Config;

namespace Monopoly.Core.Cards
{
    public class Card
    {
        public Card(CardData data, CardEffect effect)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }
            if (effect == null)
            {
                throw new ArgumentNullException(nameof(effect));
            }
            Id = data.Id;
            Text = data.Text;
            TypeName = data.Type;
            Effect = effect;
            DeckName = DeckNames.Normalize(data.Deck);
        }

        public string Id { get; }

        /// <summary>Text shown to the players (Polish).</summary>
        public string Text { get; }

        public string TypeName { get; }

        /// <summary>The deck this card belongs to (see DeckNames).</summary>
        public string DeckName { get; }

        public CardEffect Effect { get; }
    }
}
