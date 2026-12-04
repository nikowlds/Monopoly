using System;

namespace Monopoly.Core.Cards
{
    /// <summary>
    /// Marks a CardEffect subclass and gives the "type" name used in cards.json.
    /// A new card effect only needs a new class with this attribute.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
    public sealed class CardEffectTypeAttribute : Attribute
    {
        public CardEffectTypeAttribute(string name)
        {
            Name = name;
        }

        public string Name { get; }
    }
}
