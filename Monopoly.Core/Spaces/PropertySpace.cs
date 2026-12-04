using System.Collections.Generic;
using Monopoly.Core.Config;

namespace Monopoly.Core.Spaces
{
    [SpaceType(SpaceTypeNames.Property)]
    public class PropertySpace : OwnableSpace
    {
        public PropertySpace(SpaceData data) : base(data)
        {
            Country = data.RequireCountry();

            // Tables are optional at construction; BoardValidator and GameSetupValidator check them.
            RentByOwnedProperties = new List<int>(data.RentByOwnedProperties ?? new List<int>());
            RentByBuildings = new List<int>(data.RentByBuildings ?? new List<int>());
            BuildCost = data.BuildCost ?? 0;
        }

        public string Country { get; }

        /// <summary>Rent when the owner holds 1, 2, 3... properties of this country and the property has no buildings.</summary>
        public IReadOnlyList<int> RentByOwnedProperties { get; }

        /// <summary>Rent at building level 1 (first house) up to the last level (hotel).</summary>
        public IReadOnlyList<int> RentByBuildings { get; }

        /// <summary>Price of one building step.</summary>
        public int BuildCost { get; }
    }
}
