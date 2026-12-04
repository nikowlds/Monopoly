using Monopoly.Core.Config;

namespace Monopoly.Core.Spaces
{
    [SpaceType(SpaceTypeNames.GoToJail)]
    public class GoToJailSpace : Space
    {
        public GoToJailSpace(SpaceData data) : base(data)
        {
        }
    }
}
