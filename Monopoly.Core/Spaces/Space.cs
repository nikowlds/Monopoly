using System;
using System.Reflection;
using Monopoly.Core.Config;

namespace Monopoly.Core.Spaces
{
    /// <summary>Base class of every board space. Subclasses need [SpaceType] and a constructor taking SpaceData.</summary>
    public abstract class Space
    {
        protected Space(SpaceData data)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            SpaceTypeAttribute? attribute = GetType().GetCustomAttribute<SpaceTypeAttribute>(false);
            if (attribute == null)
            {
                throw new InvalidOperationException(GetType().Name + " is missing the [SpaceType] attribute.");
            }

            Index = data.Index;
            Name = data.Name;
            TypeName = attribute.Name;
        }

        public int Index { get; }
        public string Name { get; }
        public string TypeName { get; }
    }
}
