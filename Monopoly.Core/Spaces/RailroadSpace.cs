using Monopoly.Core.Config;

namespace Monopoly.Core.Spaces
{
    [SpaceType(SpaceTypeNames.Railroad)]
    public class RailroadSpace : OwnableSpace
    {
        public RailroadSpace(SpaceData data) : base(data)
        {
        }
    }
}
