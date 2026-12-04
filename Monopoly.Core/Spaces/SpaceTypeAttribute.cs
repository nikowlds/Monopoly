using System;

namespace Monopoly.Core.Spaces
{
    /// <summary>
    /// Marks a Space subclass and gives the type name used in board.json.
    /// A new space type only needs a new class with this attribute.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
    public sealed class SpaceTypeAttribute : Attribute
    {
        public SpaceTypeAttribute(string name)
        {
            Name = name;
        }

        public string Name { get; }
    }
}
