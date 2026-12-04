using System.Collections.Generic;

namespace Monopoly.Core.Cards
{
    /// <summary>
    /// What a card does. Subclasses need [CardEffectType] and a public constructor taking CardData
    /// (where they read their own parameters).
    /// </summary>
    public abstract class CardEffect
    {
        /// <summary>
        /// True when the drawing player keeps the card until they use it (get-out-of-jail).
        /// All other cards go to the bottom of the deck right after they are drawn and applied.
        /// </summary>
        public virtual bool IsHeldByPlayer
        {
            get { return false; }
        }

        public abstract void Apply(ICardContext context);

        /// <summary>Problems with this effect on the given board (empty when fine). Called when the game is set up.</summary>
        public virtual IReadOnlyList<string> Validate(Board board)
        {
            return new List<string>();
        }
    }
}
