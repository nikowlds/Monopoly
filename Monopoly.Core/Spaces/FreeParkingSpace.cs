using Monopoly.Core.Config;

namespace Monopoly.Core.Spaces
{
    [SpaceType(SpaceTypeNames.FreeParking)]
    public class FreeParkingSpace : Space
    {
        public FreeParkingSpace(SpaceData data) : base(data)
        {
        }
    }
}
