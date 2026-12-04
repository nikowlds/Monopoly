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
    public class RentTests
    {
        // Board layout used below (config/board.json): "Kraj 1" = spaces 1, 3, 4; "Kraj 2" = 6, 8;
        // railroads 5, 15, 25, 35; utilities 12 and 28.

        private static PropertySpace Prop(TurnTestContext ctx, int index)
        {
            return (PropertySpace)ctx.State.Board[index];
        }

        private static void AssertRentTransferred(TurnTestContext ctx, IReadOnlyList<GameEvent> events, int expectedRent)
        {
            RentPaid paid = events.OfType<RentPaid>().Single();
            Assert.Equal(expectedRent, paid.Amount);
            Assert.Equal("p1", paid.PlayerId);
            Assert.Equal("p2", paid.OwnerId);
            Assert.Equal(ctx.Rules.StartingCash - expectedRent, ctx.P1.Cash);
            Assert.Equal(ctx.Rules.StartingCash + expectedRent, ctx.P2.Cash);
        }

        // ---------- properties ----------

        [Theory]
        [InlineData(1)]
        [InlineData(2)]
        [InlineData(3)]
        public void PropertyRent_DependsOnHowManyPropertiesOfTheCountryTheOwnerHolds(int ownedCount)
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            int[] country = new int[] { 3, 4, 1 };
            ctx.Give(ctx.P2, country.Take(ownedCount).ToArray());

            IReadOnlyList<GameEvent> events = ctx.Roll(1, 2);

            AssertRentTransferred(ctx, events, Prop(ctx, 3).RentByOwnedProperties[ownedCount - 1]);
        }

        [Fact]
        public void PropertyRent_IgnoresPropertiesOfOtherCountries()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P2, 3, 6, 8);

            IReadOnlyList<GameEvent> events = ctx.Roll(1, 2);

            AssertRentTransferred(ctx, events, Prop(ctx, 3).RentByOwnedProperties[0]);
        }

        [Fact]
        public void PropertyRent_IgnoresPropertiesOfTheCountryOwnedByOthers()
        {
            TurnTestContext ctx = TurnTestContext.Create(3);
            ctx.Give(ctx.P2, 3);
            ctx.Give(ctx.State.Players[2], 4, 1);

            IReadOnlyList<GameEvent> events = ctx.Roll(1, 2);

            AssertRentTransferred(ctx, events, Prop(ctx, 3).RentByOwnedProperties[0]);
        }

        [Fact]
        public void PropertyRent_WorksForCountryOfTwo()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P2, 6, 8);

            IReadOnlyList<GameEvent> events = ctx.Roll(3, 3); // a double, but only the rent matters here

            AssertRentTransferred(ctx, events, Prop(ctx, 6).RentByOwnedProperties[1]);
        }

        [Theory]
        [InlineData(1)]
        [InlineData(2)]
        [InlineData(3)]
        [InlineData(4)]
        [InlineData(5)]
        public void PropertyRent_WithBuildings_UsesTheBuildingTable(int level)
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P2, 1, 3, 4);
            ctx.State.SetBuildingLevel(3, level);

            IReadOnlyList<GameEvent> events = ctx.Roll(1, 2);

            AssertRentTransferred(ctx, events, Prop(ctx, 3).RentByBuildings[level - 1]);
        }

        [Fact]
        public void ConfiguredRents_GrowWithCountryAndWithBuildings()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);

            foreach (PropertySpace property in ctx.State.Board.Spaces.OfType<PropertySpace>())
            {
                for (int i = 1; i < property.RentByOwnedProperties.Count; i++)
                {
                    Assert.True(property.RentByOwnedProperties[i] >= property.RentByOwnedProperties[i - 1],
                        "rentByOwnedProperties must not fall: space " + property.Index);
                }
                Assert.Equal(2 * property.RentByOwnedProperties[0], property.RentByOwnedProperties[property.RentByOwnedProperties.Count - 1]);
                Assert.Equal(new int[] { 10, 15, 20, 25, 50 },
                    property.RentByBuildings.Select(rent => rent / property.RentByOwnedProperties[0]).ToArray());
                for (int i = 1; i < property.RentByBuildings.Count; i++)
                {
                    Assert.True(property.RentByBuildings[i] > property.RentByBuildings[i - 1],
                        "rentByBuildings must grow: space " + property.Index);
                }
                Assert.True(property.RentByBuildings[0] > property.RentByOwnedProperties[property.RentByOwnedProperties.Count - 1],
                    "a first house must raise the rent above the full-set rent: space " + property.Index);
            }
        }

        // ---------- railroads ----------

        [Fact]
        public void Railroad_WithNoOwner_ChargesNothingAndIsOffered()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);

            IReadOnlyList<GameEvent> events = ctx.Roll(2, 3);

            Assert.Empty(events.OfType<RentPaid>());
            Assert.Single(events.OfType<PurchaseOffered>());
            Assert.Equal(ctx.Rules.StartingCash, ctx.P1.Cash);
        }

        [Theory]
        [InlineData(1)]
        [InlineData(2)]
        [InlineData(3)]
        [InlineData(4)]
        public void Railroad_RentGrowsWithNumberOfRailroadsOwned(int owned)
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            int[] railroads = new int[] { 5, 15, 25, 35 };
            ctx.Give(ctx.P2, railroads.Take(owned).ToArray());

            IReadOnlyList<GameEvent> events = ctx.Roll(2, 3);

            AssertRentTransferred(ctx, events, ctx.Rules.RailroadRents[owned - 1]);
        }

        [Fact]
        public void ConfiguredRailroadRents_GrowStrictly()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);

            Assert.Equal(4, ctx.Rules.RailroadRents.Count);
            for (int i = 1; i < ctx.Rules.RailroadRents.Count; i++)
            {
                Assert.True(ctx.Rules.RailroadRents[i] > ctx.Rules.RailroadRents[i - 1]);
            }
        }

        [Fact]
        public void Railroad_RentIgnoresOtherKindsOfSpaces()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P2, 5, 12, 1, 3);

            IReadOnlyList<GameEvent> events = ctx.Roll(2, 3);

            AssertRentTransferred(ctx, events, ctx.Rules.RailroadRents[0]);
        }

        // ---------- utilities ----------

        private static IReadOnlyList<GameEvent> LandOnUtility(TurnTestContext ctx, int utilityIndex)
        {
            ctx.P1.Position = utilityIndex - 4;
            return ctx.Roll(1, 3);
        }

        [Fact]
        public void Utility_WithOneOwned_ChargesTheBaseAmount()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P2, 12);

            IReadOnlyList<GameEvent> events = LandOnUtility(ctx, 12);

            AssertRentTransferred(ctx, events, ctx.Rules.UtilityRent.OneOwned);
        }

        [Fact]
        public void Utility_WithBothOwned_ChargesMoreThanWithOne()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P2, 12, 28);

            IReadOnlyList<GameEvent> events = LandOnUtility(ctx, 12);

            AssertRentTransferred(ctx, events, ctx.Rules.UtilityRent.BothOwned);
            Assert.True(ctx.Rules.UtilityRent.BothOwned > ctx.Rules.UtilityRent.OneOwned);
        }

        [Fact]
        public void BothUtilities_ChargeTheSameAmount()
        {
            TurnTestContext first = TurnTestContext.Create(2);
            first.Give(first.P2, 12, 28);
            int rentAtPowerPlant = LandOnUtility(first, 12).OfType<RentPaid>().Single().Amount;

            TurnTestContext second = TurnTestContext.Create(2);
            second.Give(second.P2, 12, 28);
            int rentAtWaterworks = LandOnUtility(second, 28).OfType<RentPaid>().Single().Amount;

            Assert.Equal(rentAtPowerPlant, rentAtWaterworks);
        }

        [Fact]
        public void Utility_WithOneOwned_ChargesTheSameAtEitherUtility()
        {
            TurnTestContext first = TurnTestContext.Create(2);
            first.Give(first.P2, 12);
            int atPowerPlant = LandOnUtility(first, 12).OfType<RentPaid>().Single().Amount;

            TurnTestContext second = TurnTestContext.Create(2);
            second.Give(second.P2, 28);
            int atWaterworks = LandOnUtility(second, 28).OfType<RentPaid>().Single().Amount;

            Assert.Equal(atPowerPlant, atWaterworks);
        }

        [Fact]
        public void Utility_RentGrowsWithPropertiesHousesAndHotels_AndIgnoresRailroads()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            // Utility + full "Kraj 1" (3 properties: 2 houses, none, hotel) + two railroads that must not count.
            ctx.Give(ctx.P2, 12, 1, 3, 4, 5, 15);
            ctx.State.SetBuildingLevel(1, 2);
            ctx.State.SetBuildingLevel(4, ctx.Rules.MaxHousesPerProperty + 1);

            IReadOnlyList<GameEvent> events = LandOnUtility(ctx, 12);

            int expected = ctx.Rules.UtilityRent.OneOwned
                + 3 * ctx.Rules.UtilityRent.PerProperty
                + 2 * ctx.Rules.UtilityRent.PerHouse
                + 1 * ctx.Rules.UtilityRent.PerHotel;
            AssertRentTransferred(ctx, events, expected);
        }

        [Fact]
        public void Utility_RentIgnoresRailroadsAlone()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P2, 12, 5, 15, 25);

            IReadOnlyList<GameEvent> events = LandOnUtility(ctx, 12);

            AssertRentTransferred(ctx, events, ctx.Rules.UtilityRent.OneOwned);
        }

        [Fact]
        public void Utility_RentWithBothOwnedAddsPropertyBonus()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P2, 12, 28, 6);

            IReadOnlyList<GameEvent> events = LandOnUtility(ctx, 28);

            AssertRentTransferred(ctx, events, ctx.Rules.UtilityRent.BothOwned + ctx.Rules.UtilityRent.PerProperty);
        }

        // ---------- no rent / debt ----------

        [Fact]
        public void OwnerInJail_CollectsNoRent()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P2, 3);
            ctx.PutInJail(ctx.P2, 2);

            IReadOnlyList<GameEvent> events = ctx.Roll(1, 2);

            Assert.Empty(events.OfType<RentPaid>());
            RentWaived waived = events.OfType<RentWaived>().Single();
            Assert.Equal(RentWaivedReason.OwnerInJail, waived.Reason);
            Assert.Equal("p2", waived.OwnerId);
            Assert.Equal(ctx.Rules.StartingCash, ctx.P1.Cash);
            Assert.Equal(ctx.Rules.StartingCash, ctx.P2.Cash);
        }

        [Fact]
        public void OwnerInJail_CollectsNoRentOnRailroadsOrUtilities()
        {
            TurnTestContext railroad = TurnTestContext.Create(2);
            railroad.Give(railroad.P2, 5);
            railroad.PutInJail(railroad.P2, 2);
            Assert.Empty(railroad.Roll(2, 3).OfType<RentPaid>());

            TurnTestContext utility = TurnTestContext.Create(2);
            utility.Give(utility.P2, 12);
            utility.PutInJail(utility.P2, 2);
            Assert.Empty(LandOnUtility(utility, 12).OfType<RentPaid>());
        }

        [Fact]
        public void RentDueAgain_AfterOwnerLeavesJail()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P2, 3);
            ctx.PutInJail(ctx.P2, 2);
            ctx.P2.IsInJail = false;
            ctx.P2.JailTurnsRemaining = 0;

            IReadOnlyList<GameEvent> events = ctx.Roll(1, 2);

            Assert.Single(events.OfType<RentPaid>());
        }

        [Fact]
        public void UnpayableRent_LeavesNegativeBalanceWithoutThrowingOrStoppingTheTurn()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P2, 3);
            ctx.P1.Cash = 1;
            int rent = Prop(ctx, 3).RentByOwnedProperties[0];

            IReadOnlyList<GameEvent> events = ctx.Roll(1, 2);

            Assert.Equal(1 - rent, ctx.P1.Cash);
            Assert.True(ctx.P1.Cash < 0);
            Assert.Equal(rent, events.OfType<RentPaid>().Single().Amount);
            Assert.Equal(ctx.Rules.StartingCash + rent, ctx.P2.Cash);
            // The turn is not interrupted. What happens to the debt at the end of the turn
            // (automatic sale, loss) is covered by SalesAndBankruptcyTests.
            Assert.Equal(TurnPhase.AwaitingEndTurn, ctx.Engine.Phase);
            Assert.Same(ctx.P1, ctx.Engine.CurrentPlayer);
            Assert.False(ctx.P1.IsBankrupt);
        }

        [Fact]
        public void PayingRentOnADouble_StillGrantsTheExtraRoll()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P2, 4);

            IReadOnlyList<GameEvent> events = ctx.Roll(2, 2);

            Assert.Single(events.OfType<RentPaid>());
            Assert.Single(events.OfType<ExtraRollGranted>());
            Assert.Equal(TurnPhase.AwaitingRoll, ctx.Engine.Phase);
        }

        [Fact]
        public void RentCalculator_RejectsSpaceWithoutOwner()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            RentCalculator calculator = new RentCalculator(ctx.State, ctx.Rules);

            Assert.Throws<InvalidOperationException>(() => calculator.Calculate(3));
        }
    }
}
