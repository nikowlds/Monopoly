using System;
using System.Collections.Generic;
using System.Linq;
using Monopoly.Core;
using Monopoly.Core.Economy;
using Monopoly.Core.Events;
using Monopoly.Core.Spaces;
using Monopoly.Core.Turns;
using Monopoly.Tests.Helpers;
using Xunit;

namespace Monopoly.Tests
{
    public class BuildingTests
    {
        // "Kraj 1" = spaces 1, 3, 4 (three properties). "Kraj 2" = spaces 6, 8 (two properties).

        private static PropertySpace Prop(TurnTestContext ctx, int index)
        {
            return (PropertySpace)ctx.State.Board[index];
        }

        private static void AssertNothingBuilt(TurnTestContext ctx, int cashBefore, params int[] spaces)
        {
            foreach (int space in spaces)
            {
                Assert.Equal(0, ctx.State.GetBuildingLevel(space));
            }
            Assert.Equal(cashBefore, ctx.P1.Cash);
        }

        // ---------- the rule: no houses without the whole country ----------

        [Fact]
        public void OneOfThreeProperties_BlocksBuilding()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P1, 1);

            InvalidOperationException ex = Assert.Throws<InvalidOperationException>(() => ctx.Engine.Build(1));

            Assert.Contains("all properties", ex.Message);
            AssertNothingBuilt(ctx, ctx.Rules.StartingCash, 1);
        }

        [Fact]
        public void TwoOfThreeProperties_BlockBuilding()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P1, 1, 3);

            Assert.Throws<InvalidOperationException>(() => ctx.Engine.Build(1));
            Assert.Throws<InvalidOperationException>(() => ctx.Engine.Build(3));

            AssertNothingBuilt(ctx, ctx.Rules.StartingCash, 1, 3);
        }

        [Fact]
        public void ThirdPropertyOwnedBySomeoneElse_BlocksBuilding()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P1, 1, 3);
            ctx.Give(ctx.P2, 4);

            Assert.Throws<InvalidOperationException>(() => ctx.Engine.Build(1));

            AssertNothingBuilt(ctx, ctx.Rules.StartingCash, 1, 3);
        }

        [Fact]
        public void OneOfTwoProperties_BlocksBuildingInSmallCountry()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P1, 6);

            Assert.Throws<InvalidOperationException>(() => ctx.Engine.Build(6));

            AssertNothingBuilt(ctx, ctx.Rules.StartingCash, 6);
        }

        [Fact]
        public void WholeCountryOfThree_AllowsBuilding()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P1, 1, 3, 4);

            IReadOnlyList<GameEvent> events = ctx.Engine.Build(3);

            Assert.Equal(1, ctx.State.GetBuildingLevel(3));
            BuildingBuilt built = events.OfType<BuildingBuilt>().Single();
            Assert.Equal(3, built.SpaceIndex);
            Assert.Equal(1, built.NewLevel);
            Assert.Equal(Prop(ctx, 3).BuildCost, built.Cost);
            Assert.False(built.IsHotel);
            Assert.Equal(ctx.Rules.StartingCash - Prop(ctx, 3).BuildCost, ctx.P1.Cash);
        }

        [Fact]
        public void WholeCountryOfTwo_AllowsBuilding()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P1, 6, 8);

            ctx.Engine.Build(8);

            Assert.Equal(1, ctx.State.GetBuildingLevel(8));
        }

        [Fact]
        public void GetBuildProblem_ExplainsWhyAndIsNullWhenAllowed()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            PropertyManager manager = new PropertyManager(ctx.State, ctx.Rules);
            ctx.Give(ctx.P1, 1, 3);

            Assert.NotNull(manager.GetBuildProblem(ctx.P1, 1));

            ctx.Give(ctx.P1, 4);

            Assert.Null(manager.GetBuildProblem(ctx.P1, 1));
        }

        // ---------- levels and hotel ----------

        [Fact]
        public void Building_ProgressesThroughHousesToHotelAndStops()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P1, 1, 3, 4);
            ctx.P1.Cash = 1000000;
            int maxLevel = ctx.Rules.MaxHousesPerProperty + 1;

            for (int level = 1; level <= maxLevel; level++)
            {
                IReadOnlyList<GameEvent> events = ctx.Engine.Build(3);
                BuildingBuilt built = events.OfType<BuildingBuilt>().Single();
                Assert.Equal(level, built.NewLevel);
                Assert.Equal(level == maxLevel, built.IsHotel);
            }

            Assert.Equal(maxLevel, ctx.State.GetBuildingLevel(3));
            Assert.Equal(1000000 - (maxLevel - 1) * Prop(ctx, 3).BuildCost - Prop(ctx, 3).BuildCost * ctx.Rules.HotelCostMultiplier, ctx.P1.Cash);
            InvalidOperationException ex = Assert.Throws<InvalidOperationException>(() => ctx.Engine.Build(3));
            Assert.Contains("hotel", ex.Message);
            Assert.Equal(maxLevel, ctx.State.GetBuildingLevel(3));
        }

        [Fact]
        public void Building_OnOnePropertyDoesNotTouchItsNeighbours()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P1, 1, 3, 4);

            ctx.Engine.Build(3);

            Assert.Equal(0, ctx.State.GetBuildingLevel(1));
            Assert.Equal(0, ctx.State.GetBuildingLevel(4));
        }

        // ---------- other rejections ----------

        [Fact]
        public void BuildingOnSomeoneElsesProperty_IsRejected()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P2, 1, 3, 4);

            Assert.Throws<InvalidOperationException>(() => ctx.Engine.Build(3));

            AssertNothingBuilt(ctx, ctx.Rules.StartingCash, 3);
        }

        [Fact]
        public void BuildingOnAFreeProperty_IsRejected()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);

            Assert.Throws<InvalidOperationException>(() => ctx.Engine.Build(3));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(5)]
        [InlineData(9)]
        [InlineData(12)]
        [InlineData(99)]
        public void BuildingOnSpacesThatAreNotProperties_IsRejected(int spaceIndex)
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P1, 5, 12);

            Assert.Throws<InvalidOperationException>(() => ctx.Engine.Build(spaceIndex));
        }

        [Fact]
        public void BuildingWithoutEnoughCash_IsRejected_AndExactCashIsEnough()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P1, 1, 3, 4);
            int cost = Prop(ctx, 3).BuildCost;

            ctx.P1.Cash = cost - 1;
            Assert.Throws<InvalidOperationException>(() => ctx.Engine.Build(3));
            AssertNothingBuilt(ctx, cost - 1, 3);

            ctx.P1.Cash = cost;
            ctx.Engine.Build(3);
            Assert.Equal(0, ctx.P1.Cash);
        }

        [Fact]
        public void Building_IsAllowedAfterRollingInTheSameTurn()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P1, 1, 3, 4);
            ctx.Roll(1, 2);
            Assert.Equal(TurnPhase.AwaitingEndTurn, ctx.Engine.Phase);

            ctx.Engine.Build(1);

            Assert.Equal(1, ctx.State.GetBuildingLevel(1));
        }

        [Fact]
        public void Building_ActsOnlyForTheCurrentPlayer()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P2, 1, 3, 4);

            // It is P1's turn, so building P2's property through the engine is rejected.
            Assert.Throws<InvalidOperationException>(() => ctx.Engine.Build(3));
        }

        // ---------- effect on rent ----------

        [Fact]
        public void BuiltHouse_RaisesTheRentOtherPlayersPay()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P2, 1, 3, 4);
            PropertyManager manager = new PropertyManager(ctx.State, ctx.Rules);
            manager.Build(ctx.P2, 3);
            int cashAfterBuilding = ctx.P2.Cash;

            IReadOnlyList<GameEvent> events = ctx.Roll(1, 2);

            int expected = Prop(ctx, 3).RentByBuildings[0];
            Assert.Equal(expected, events.OfType<RentPaid>().Single().Amount);
            Assert.Equal(cashAfterBuilding + expected, ctx.P2.Cash);
        }

        // ---------- game state ----------

        [Fact]
        public void BuildingLevels_DefaultToZeroAndRejectNegativeValues()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);

            Assert.Equal(0, ctx.State.GetBuildingLevel(3));
            ctx.State.SetBuildingLevel(3, 2);
            Assert.Equal(2, ctx.State.GetBuildingLevel(3));
            Assert.Throws<ArgumentOutOfRangeException>(() => ctx.State.SetBuildingLevel(3, -1));
        }

        [Fact]
        public void FindOwner_ReturnsOwnerOrNull()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P2, 3);

            Assert.Same(ctx.P2, ctx.State.FindOwner(3));
            Assert.Null(ctx.State.FindOwner(4));
        }
    }
}
