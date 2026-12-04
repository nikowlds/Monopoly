using System;
using Monopoly.Core.Config;
using Monopoly.Core.Spaces;
using Xunit;

namespace Monopoly.Tests
{
    /// <summary>A space type defined outside Monopoly.Core, to prove new types need no changes in existing code.</summary>
    [SpaceType("Casino")]
    public class CasinoSpace : Space
    {
        public CasinoSpace(SpaceData data) : base(data)
        {
        }
    }

    public class NoAttributeSpace : Space
    {
        public NoAttributeSpace(SpaceData data) : base(data)
        {
        }
    }

    public class SpaceTypeRegistryTests
    {
        [Fact]
        public void Default_ContainsAllBuiltInTypes()
        {
            SpaceTypeRegistry registry = SpaceTypeRegistry.Default;

            Assert.True(registry.IsRegistered(SpaceTypeNames.Start));
            Assert.True(registry.IsRegistered(SpaceTypeNames.Property));
            Assert.True(registry.IsRegistered(SpaceTypeNames.Railroad));
            Assert.True(registry.IsRegistered(SpaceTypeNames.Utility));
            Assert.True(registry.IsRegistered(SpaceTypeNames.Tax));
            Assert.True(registry.IsRegistered(SpaceTypeNames.Chance));
            Assert.True(registry.IsRegistered(SpaceTypeNames.Jail));
            Assert.True(registry.IsRegistered(SpaceTypeNames.FreeParking));
            Assert.True(registry.IsRegistered(SpaceTypeNames.GoToJail));
            Assert.True(registry.IsRegistered(SpaceTypeNames.Placeholder));
        }

        [Fact]
        public void NewSpaceType_CanBeRegisteredWithoutChangingExistingCode()
        {
            SpaceTypeRegistry registry = SpaceTypeRegistry.FromAssembly(typeof(Space).Assembly);
            registry.Register(typeof(CasinoSpace));

            Space space = registry.Create(new SpaceData { Index = 7, Type = "Casino", Name = "Kasyno" });

            Assert.IsType<CasinoSpace>(space);
            Assert.Equal("Casino", space.TypeName);
            Assert.Equal(7, space.Index);
            Assert.Equal("Kasyno", space.Name);
        }

        [Fact]
        public void FromAssembly_FindsTypesInTestAssembly()
        {
            SpaceTypeRegistry registry = SpaceTypeRegistry.FromAssembly(typeof(CasinoSpace).Assembly);

            Assert.True(registry.IsRegistered("Casino"));
        }

        [Fact]
        public void Register_RejectsDuplicateTypeName()
        {
            SpaceTypeRegistry registry = SpaceTypeRegistry.FromAssembly(typeof(Space).Assembly);

            Assert.Throws<ArgumentException>(() => registry.Register(typeof(StartSpace)));
        }

        [Fact]
        public void Register_RejectsTypeWithoutAttribute()
        {
            SpaceTypeRegistry registry = new SpaceTypeRegistry();

            Assert.Throws<ArgumentException>(() => registry.Register(typeof(NoAttributeSpace)));
        }

        [Fact]
        public void Create_ThrowsForUnknownType()
        {
            SpaceTypeRegistry registry = new SpaceTypeRegistry();

            Assert.Throws<BoardLoadException>(() => registry.Create(new SpaceData { Index = 1, Type = "Start", Name = "x" }));
        }
    }
}
