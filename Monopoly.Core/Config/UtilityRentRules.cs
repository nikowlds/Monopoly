namespace Monopoly.Core.Config
{
    /// <summary>
    /// Rent of Utility spaces: (OneOwned or BothOwned) + PerProperty * owner's properties
    /// + PerHouse * owner's houses + PerHotel * owner's hotels. Only properties (not railroads or utilities) count.
    /// </summary>
    public class UtilityRentRules
    {
        public int OneOwned { get; set; }
        public int BothOwned { get; set; }
        public int PerProperty { get; set; }
        public int PerHouse { get; set; }
        public int PerHotel { get; set; }
    }
}
