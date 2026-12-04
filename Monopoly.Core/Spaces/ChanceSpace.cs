using Monopoly.Core.Cards;
using Monopoly.Core.Config;

namespace Monopoly.Core.Spaces
{
    /// <summary>A space that draws a card: from the Chance deck, or (deck "fund") from the Fund deck.</summary>
    [SpaceType(SpaceTypeNames.Chance)]
    public class ChanceSpace : Space
    {
        public ChanceSpace(SpaceData data) : base(data)
        {
            DeckName = DeckNames.Normalize(data.Deck);
        }

        /// <summary>The deck this space draws from (see DeckNames).</summary>
        public string DeckName { get; }
    }
}
