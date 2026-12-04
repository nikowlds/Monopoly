using Monopoly.Core.Config;

namespace Monopoly.Core.Spaces
{
    [SpaceType(SpaceTypeNames.Start)]
    public class StartSpace : Space
    {
        public StartSpace(SpaceData data) : base(data)
        {
        }
    }
}
