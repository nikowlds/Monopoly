using System.Collections.Generic;

namespace Monopoly.Core.Config
{
    /// <summary>Whole content of cards.json.</summary>
    public class CardsConfig
    {
        public List<CardData> Cards { get; set; } = new List<CardData>();
    }
}
