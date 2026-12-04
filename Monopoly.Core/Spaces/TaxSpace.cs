using Monopoly.Core.Config;

namespace Monopoly.Core.Spaces
{
    [SpaceType(SpaceTypeNames.Tax)]
    public class TaxSpace : Space
    {
        public TaxSpace(SpaceData data) : base(data)
        {
            Percent = data.RequireTaxPercent();
        }

        /// <summary>Percent of the player's current cash taken as tax.</summary>
        public int Percent { get; }
    }
}
