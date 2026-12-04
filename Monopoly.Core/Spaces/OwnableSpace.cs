using Monopoly.Core.Config;

namespace Monopoly.Core.Spaces
{
    /// <summary>A space that can be bought by a player.</summary>
    public abstract class OwnableSpace : Space
    {
        protected OwnableSpace(SpaceData data) : base(data)
        {
            Price = data.RequirePrice();
        }

        public int Price { get; }
    }
}
