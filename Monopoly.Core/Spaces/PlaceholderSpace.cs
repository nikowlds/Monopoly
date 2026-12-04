using Monopoly.Core.Config;

namespace Monopoly.Core.Spaces
{
    [SpaceType(SpaceTypeNames.Placeholder)]
    public class PlaceholderSpace : Space
    {
        public PlaceholderSpace(SpaceData data) : base(data)
        {
        }
    }
}
