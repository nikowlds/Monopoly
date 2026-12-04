using System.Collections.Generic;

namespace Monopoly.Core.Config
{
    /// <summary>Raw description of one board space, as stored in board.json.</summary>
    public class SpaceData
    {
        public int Index { get; set; }
        public string Type { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public int? Price { get; set; }
        public string? Country { get; set; }
        public int? TaxPercent { get; set; }

        /// <summary>Property only: rent with 1, 2, 3... properties of the country owned (no buildings).</summary>
        public List<int>? RentByOwnedProperties { get; set; }

        /// <summary>Property only: rent at building level 1 (first house) up to the hotel.</summary>
        public List<int>? RentByBuildings { get; set; }

        /// <summary>Property only: price of one building step (house, or the upgrade to a hotel).</summary>
        public int? BuildCost { get; set; }

        public string? Status { get; set; }

        /// <summary>Chance space only: which deck it draws from ("chance" by default, or "fund").</summary>
        public string? Deck { get; set; }

        public int RequirePrice()
        {
            if (!Price.HasValue)
            {
                throw new BoardLoadException("Space " + Index + " (" + Type + ") requires 'price'.");
            }
            return Price.Value;
        }

        public string RequireCountry()
        {
            if (string.IsNullOrWhiteSpace(Country))
            {
                throw new BoardLoadException("Space " + Index + " (" + Type + ") requires 'country'.");
            }
            return Country;
        }

        public int RequireTaxPercent()
        {
            if (!TaxPercent.HasValue)
            {
                throw new BoardLoadException("Space " + Index + " (" + Type + ") requires 'taxPercent'.");
            }
            return TaxPercent.Value;
        }
    }
}
