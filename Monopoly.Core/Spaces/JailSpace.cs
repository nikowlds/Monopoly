using Monopoly.Core.Config;

namespace Monopoly.Core.Spaces
{
    [SpaceType(SpaceTypeNames.Jail)]
    public class JailSpace : Space
    {
        public JailSpace(SpaceData data) : base(data)
        {
        }
    }
}
