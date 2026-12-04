using System;
using System.Collections.Generic;
using System.Reflection;
using Monopoly.Core.Config;

namespace Monopoly.Core.Spaces
{
    /// <summary>Maps type names from board.json to Space classes found through [SpaceType].</summary>
    public class SpaceTypeRegistry
    {
        private static SpaceTypeRegistry? _default;

        private readonly Dictionary<string, Type> _types = new Dictionary<string, Type>();

        /// <summary>Registry with every [SpaceType] class of the Monopoly.Core assembly.</summary>
        public static SpaceTypeRegistry Default
        {
            get
            {
                if (_default == null)
                {
                    _default = FromAssembly(typeof(Space).Assembly);
                }
                return _default;
            }
        }

        public static SpaceTypeRegistry FromAssembly(Assembly assembly)
        {
            SpaceTypeRegistry registry = new SpaceTypeRegistry();
            foreach (Type type in assembly.GetTypes())
            {
                if (type.IsAbstract || !typeof(Space).IsAssignableFrom(type))
                {
                    continue;
                }
                if (type.GetCustomAttribute<SpaceTypeAttribute>(false) == null)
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
            if (type.IsAbstract || !typeof(Space).IsAssignableFrom(type))
            {
                throw new ArgumentException(type.Name + " must be a non-abstract subclass of Space.");
            }
            SpaceTypeAttribute? attribute = type.GetCustomAttribute<SpaceTypeAttribute>(false);
            if (attribute == null)
            {
                throw new ArgumentException(type.Name + " is missing the [SpaceType] attribute.");
            }
            if (type.GetConstructor(new Type[] { typeof(SpaceData) }) == null)
            {
                throw new ArgumentException(type.Name + " needs a public constructor taking SpaceData.");
            }
            if (_types.ContainsKey(attribute.Name))
            {
                throw new ArgumentException("Space type '" + attribute.Name + "' is already registered.");
            }
            _types.Add(attribute.Name, type);
        }

        public Space Create(SpaceData data)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }
            if (string.IsNullOrWhiteSpace(data.Type))
            {
                throw new BoardLoadException("Space " + data.Index + " has no 'type'.");
            }

            Type? type;
            if (!_types.TryGetValue(data.Type, out type))
            {
                throw new BoardLoadException("Space " + data.Index + " has unknown type '" + data.Type + "'.");
            }

            try
            {
                object? created = Activator.CreateInstance(type, new object[] { data });
                Space? space = created as Space;
                if (space == null)
                {
                    throw new BoardLoadException("Could not create space " + data.Index + " of type '" + data.Type + "'.");
                }
                return space;
            }
            catch (TargetInvocationException ex)
            {
                BoardLoadException? inner = ex.InnerException as BoardLoadException;
                if (inner != null)
                {
                    throw inner;
                }
                throw;
            }
        }
    }
}
