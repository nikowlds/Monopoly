using Monopoly.Core.Config;

namespace Monopoly.Core.Spaces
{
    [SpaceType(SpaceTypeNames.Utility)]
    public class UtilitySpace : OwnableSpace
    {
        public UtilitySpace(SpaceData data) : base(data)
        {
        }
    }
}
