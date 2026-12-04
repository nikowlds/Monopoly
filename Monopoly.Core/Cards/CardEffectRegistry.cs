using System;
using System.Collections.Generic;
using System.Reflection;
using Monopoly.Core.Config;

namespace Monopoly.Core.Cards
{
    /// <summary>Maps "type" names from cards.json to CardEffect classes found through [CardEffectType].</summary>
    public class CardEffectRegistry
    {
        private static CardEffectRegistry? _default;

        private readonly Dictionary<string, Type> _types = new Dictionary<string, Type>();

        /// <summary>Registry with every [CardEffectType] class of the Monopoly.Core assembly.</summary>
        public static CardEffectRegistry Default
        {
            get
            {
                if (_default == null)
                {
                    _default = FromAssembly(typeof(CardEffect).Assembly);
                }
                return _default;
            }
        }

        public static CardEffectRegistry FromAssembly(Assembly assembly)
        {
            CardEffectRegistry registry = new CardEffectRegistry();
            foreach (Type type in assembly.GetTypes())
            {
                if (type.IsAbstract || !typeof(CardEffect).IsAssignableFrom(type))
                {
                    continue;
                }
                if (type.GetCustomAttribute<CardEffectTypeAttribute>(false) == null)
                {
                    continue;
                }
                registry.Register(type);
            }
            return registry;
        }

        public bool IsRegistered(string typeName)
        {
            return _types.ContainsKey(typeName);
        }

        public void Register(Type type)
        {
            if (type == null)
            {
                throw new ArgumentNullException(nameof(type));
            }
            if (type.IsAbstract || !typeof(CardEffect).IsAssignableFrom(type))
            {
                throw new ArgumentException(type.Name + " must be a non-abstract subclass of CardEffect.");
            }
            CardEffectTypeAttribute? attribute = type.GetCustomAttribute<CardEffectTypeAttribute>(false);
            if (attribute == null)
            {
                throw new ArgumentException(type.Name + " is missing the [CardEffectType] attribute.");
            }
            if (type.GetConstructor(new Type[] { typeof(CardData) }) == null)
            {
                throw new ArgumentException(type.Name + " needs a public constructor taking CardData.");
            }
            if (_types.ContainsKey(attribute.Name))
            {
                throw new ArgumentException("Card effect '" + attribute.Name + "' is already registered.");
            }
            _types.Add(attribute.Name, type);
        }

        public CardEffect Create(CardData data)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }
            if (string.IsNullOrWhiteSpace(data.Type))
            {
                throw new CardLoadException("Card '" + data.Id + "' has no 'type'.");
            }

            Type? type;
            if (!_types.TryGetValue(data.Type, out type))
            {
                throw new CardLoadException("Card '" + data.Id + "' has unknown type '" + data.Type + "'.");
            }

            try
            {
                object? created = Activator.CreateInstance(type, new object[] { data });
                CardEffect? effect = created as CardEffect;
                if (effect == null)
                {
                    throw new CardLoadException("Could not create the effect of card '" + data.Id + "'.");
                }
                return effect;
            }
            catch (TargetInvocationException ex)
            {
                CardLoadException? inner = ex.InnerException as CardLoadException;
                if (inner != null)
                {
                    throw inner;
                }
                throw;
            }
        }
    }
}
