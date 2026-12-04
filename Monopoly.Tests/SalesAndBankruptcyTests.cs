using System;
using System.Collections.Generic;
using System.Linq;
using Monopoly.Core;
using Monopoly.Core.Config;
using Monopoly.Core.Economy;
using Monopoly.Core.Events;
using Monopoly.Core.Spaces;
using Monopoly.Core.Turns;
using Monopoly.Tests.Helpers;
using Xunit;

namespace Monopoly.Tests
{
    public class SalesAndBankruptcyTests
    {
        // Board used below (config/board.json): "Kraj 1" = 1, 3, 4; railroad 5; utility 12.
        // Purchase prices rise with the index, so the cheapest property of a player owning 1, 3, 4, 5 is 1.

        private static int Refund(TurnTestContext ctx, int amount)
        {
            return SaleCalculator.Refund(amount, ctx.Rules.SellRefundPercent);
        }

        private static int BuildCostOf(TurnTestContext ctx, int index)
        {
            return ((PropertySpace)ctx.State.Board[index]).BuildCost;
        }

        private static int PriceOf(TurnTestContext ctx, int index)
        {
            return ((OwnableSpace)ctx.State.Board[index]).Price;
        }

        private static Player Third(TurnTestContext ctx)
        {
            return ctx.State.Players[2];
        }

        private static Player Fourth(TurnTestContext ctx)
        {
            return ctx.State.Players[3];
        }

        // ================= manual sale =================

        [Fact]
        public void SellingABuilding_PaysTheConfiguredPercentAndLowersTheLevel()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P1, 1, 3, 4);
            ctx.State.SetBuildingLevel(3, 2);

            IReadOnlyList<GameEvent> events = ctx.Engine.SellBuilding(3);

            BuildingSold sold = events.OfType<BuildingSold>().Single();
            Assert.Equal(3, sold.SpaceIndex);
            Assert.Equal(1, sold.NewLevel);
            Assert.Equal(Refund(ctx, BuildCostOf(ctx, 3)), sold.Refund);
            Assert.False(sold.Automatic);
            Assert.Equal(1, ctx.State.GetBuildingLevel(3));
            Assert.Equal(ctx.Rules.StartingCash + sold.Refund, ctx.P1.Cash);
        }

        [Fact]
        public void SellingAHotel_LeavesTheHighestHouseLevel()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P1, 1, 3, 4);
            ctx.State.SetBuildingLevel(3, ctx.Rules.MaxHousesPerProperty + 1);

            ctx.Engine.SellBuilding(3);

            Assert.Equal(ctx.Rules.MaxHousesPerProperty, ctx.State.GetBuildingLevel(3));
        }

        [Fact]
        public void SellingABuilding_IsRejectedWhenThereIsNone_OrNotOwned_OrNotAProperty()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P1, 1, 3, 4, 5);
            ctx.Give(ctx.P2, 6, 8);
            ctx.State.SetBuildingLevel(6, 1);

            Assert.Throws<InvalidOperationException>(() => ctx.Engine.SellBuilding(3));
            Assert.Throws<InvalidOperationException>(() => ctx.Engine.SellBuilding(6));
            Assert.Throws<InvalidOperationException>(() => ctx.Engine.SellBuilding(5));
            Assert.Throws<InvalidOperationException>(() => ctx.Engine.SellBuilding(99));
            Assert.Equal(ctx.Rules.StartingCash, ctx.P1.Cash);
            Assert.Equal(1, ctx.State.GetBuildingLevel(6));
        }

        [Fact]
        public void SellingAProperty_PaysThePercentOfThePriceAndReturnsItToTheBank()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P1, 3);

            IReadOnlyList<GameEvent> events = ctx.Engine.SellProperty(3);

            PropertySold sold = events.OfType<PropertySold>().Single();
            Assert.Equal(3, sold.SpaceIndex);
            Assert.Equal(Refund(ctx, PriceOf(ctx, 3)), sold.Refund);
            Assert.False(sold.Automatic);
            Assert.Null(ctx.State.FindOwner(3));
            Assert.Empty(ctx.P1.OwnedSpaces);
            Assert.Equal(ctx.Rules.StartingCash + sold.Refund, ctx.P1.Cash);
        }

        [Fact]
        public void SoldProperty_CanBeBoughtAgainAndChargesNoRentToItsOldOwner()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P1, 3);
            ctx.Engine.SellProperty(3);
            ctx.Roll(1, 2);
            ctx.Engine.EndTurn();

            IReadOnlyList<GameEvent> events = ctx.Roll(1, 2);

            Assert.Empty(events.OfType<RentPaid>());
            Assert.Single(events.OfType<PurchaseOffered>());
        }

        [Fact]
        public void SellingRailroadAndUtility_Works()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P1, 5, 12);

            ctx.Engine.SellProperty(5);
            ctx.Engine.SellProperty(12);

            Assert.Empty(ctx.P1.OwnedSpaces);
            Assert.Equal(ctx.Rules.StartingCash + Refund(ctx, PriceOf(ctx, 5)) + Refund(ctx, PriceOf(ctx, 12)), ctx.P1.Cash);
        }

        [Fact]
        public void SellingAPropertyWithBuildings_IsRejectedUntilTheyAreSold()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P1, 1, 3, 4);
            ctx.State.SetBuildingLevel(3, 1);

            InvalidOperationException ex = Assert.Throws<InvalidOperationException>(() => ctx.Engine.SellProperty(3));
            Assert.Contains("sell them first", ex.Message);
            Assert.Same(ctx.P1, ctx.State.FindOwner(3));

            ctx.Engine.SellBuilding(3);
            ctx.Engine.SellProperty(3);

            Assert.Null(ctx.State.FindOwner(3));
        }

        [Fact]
        public void SellingAPropertyNotOwned_OrNotOwnable_IsRejected()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P2, 3);

            Assert.Throws<InvalidOperationException>(() => ctx.Engine.SellProperty(3));
            Assert.Throws<InvalidOperationException>(() => ctx.Engine.SellProperty(4));
            Assert.Throws<InvalidOperationException>(() => ctx.Engine.SellProperty(0));
            Assert.Throws<InvalidOperationException>(() => ctx.Engine.SellProperty(9));
        }

        [Fact]
        public void Selling_IsAllowedBeforeAndAfterRolling()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P1, 5, 12);

            ctx.Engine.SellProperty(5);
            ctx.Roll(1, 2);
            ctx.Engine.SellProperty(12);

            Assert.Empty(ctx.P1.OwnedSpaces);
        }

        [Fact]
        public void RefundPercent_ComesFromRules()
        {
            TurnTestContext full = TurnTestContext.Create(2);
            full.Rules.SellRefundPercent = 100;
            full.Give(full.P1, 3);
            full.Engine.SellProperty(3);
            Assert.Equal(full.Rules.StartingCash + PriceOf(full, 3), full.P1.Cash);

            TurnTestContext none = TurnTestContext.Create(2);
            none.Rules.SellRefundPercent = 0;
            none.Give(none.P1, 3);
            none.Engine.SellProperty(3);
            Assert.Equal(none.Rules.StartingCash, none.P1.Cash);
        }

        // ================= automatic sale at the end of the turn =================

        [Fact]
        public void EndOfTurn_WithNonNegativeCash_SellsNothing()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P1, 1, 3, 4);
            ctx.State.SetBuildingLevel(3, 2);
            ctx.Roll(1, 2);
            ctx.P1.Cash = 0;

            IReadOnlyList<GameEvent> events = ctx.Engine.EndTurn();

            Assert.Empty(events.OfType<BuildingSold>());
            Assert.Empty(events.OfType<PropertySold>());
            Assert.Equal(2, ctx.State.GetBuildingLevel(3));
            Assert.Equal(3, ctx.P1.OwnedSpaces.Count);
        }

        [Fact]
        public void AutoSell_SellsBuildingsBeforeAnyProperty()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P1, 1, 3, 4, 5);
            ctx.State.SetBuildingLevel(1, 2);
            ctx.State.SetBuildingLevel(3, 1);
            int buildings = 2 * Refund(ctx, BuildCostOf(ctx, 1)) + Refund(ctx, BuildCostOf(ctx, 3));
            ctx.Roll(1, 2);
            ctx.P1.Cash = -(buildings + 1);

            IReadOnlyList<GameEvent> events = ctx.Engine.EndTurn();

            List<GameEvent> all = events.ToList();
            Assert.Equal(new int[] { 1, 1, 3 }, events.OfType<BuildingSold>().Select(e => e.SpaceIndex).ToArray());
            Assert.True(all.FindLastIndex(e => e is BuildingSold) < all.FindIndex(e => e is PropertySold));
            Assert.All(events.OfType<BuildingSold>(), e => Assert.True(e.Automatic));
            Assert.All(events.OfType<PropertySold>(), e => Assert.True(e.Automatic));
            Assert.Equal(0, ctx.State.GetBuildingLevel(1));
            Assert.Equal(0, ctx.State.GetBuildingLevel(3));
        }

        [Fact]
        public void AutoSell_AfterBuildingsSellsTheCheapestPropertyFirst_AndNothingMore()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P1, 1, 3, 4, 5);
            ctx.State.SetBuildingLevel(1, 2);
            ctx.State.SetBuildingLevel(3, 1);
            int buildings = 2 * Refund(ctx, BuildCostOf(ctx, 1)) + Refund(ctx, BuildCostOf(ctx, 3));
            ctx.Roll(1, 2);
            ctx.P1.Cash = -(buildings + 1);

            IReadOnlyList<GameEvent> events = ctx.Engine.EndTurn();

            Assert.Equal(1, events.OfType<PropertySold>().Single().SpaceIndex);
            Assert.Equal(new int[] { 3, 4, 5 }, ctx.P1.OwnedSpaces.OrderBy(i => i).ToArray());
            Assert.Equal(Refund(ctx, PriceOf(ctx, 1)) - 1, ctx.P1.Cash);
            Assert.False(ctx.P1.IsBankrupt);
        }

        [Fact]
        public void AutoSell_StopsExactlyWhenTheBalanceReachesZero()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P1, 1, 3, 4);
            ctx.State.SetBuildingLevel(1, 2);
            ctx.State.SetBuildingLevel(3, 1);
            ctx.Roll(1, 2);
            ctx.P1.Cash = -Refund(ctx, BuildCostOf(ctx, 1));

            IReadOnlyList<GameEvent> events = ctx.Engine.EndTurn();

            BuildingSold sold = events.OfType<BuildingSold>().Single();
            Assert.Equal(1, sold.SpaceIndex);
            Assert.Equal(0, ctx.P1.Cash);
            Assert.Equal(1, ctx.State.GetBuildingLevel(1));
            Assert.Equal(1, ctx.State.GetBuildingLevel(3));
            Assert.Empty(events.OfType<PropertySold>());
            Assert.Equal(3, ctx.P1.OwnedSpaces.Count);
        }

        [Fact]
        public void AutoSell_TakesTheMostBuiltPropertyFirst_ThenTheLowerIndex()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P1, 1, 3, 4);
            ctx.State.SetBuildingLevel(3, 3);
            ctx.State.SetBuildingLevel(4, 2);
            ctx.State.SetBuildingLevel(1, 2);
            int all = 3 * Refund(ctx, BuildCostOf(ctx, 3)) + 2 * Refund(ctx, BuildCostOf(ctx, 4)) + 2 * Refund(ctx, BuildCostOf(ctx, 1));
            ctx.Roll(1, 2);
            ctx.P1.Cash = -all;

            IReadOnlyList<GameEvent> events = ctx.Engine.EndTurn();

            // levels 3,2,2 (indices 3,4,1): 3 goes first, then the tie at level 2 goes to index 1, and so on.
            Assert.Equal(new int[] { 3, 1, 4, 1, 3, 4, 3 }.Length, events.OfType<BuildingSold>().Count());
            Assert.Equal(3, events.OfType<BuildingSold>().First().SpaceIndex);
            Assert.Equal(1, events.OfType<BuildingSold>().Skip(1).First().SpaceIndex);
            Assert.Equal(0, ctx.P1.Cash);
        }

        [Fact]
        public void AutoSell_SellsPropertiesFromCheapestToMostExpensive_RegardlessOfOwnershipOrder()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P1, 5, 4, 3);
            ctx.Roll(1, 2);
            ctx.P1.Cash = -(Refund(ctx, PriceOf(ctx, 3)) + 1);

            IReadOnlyList<GameEvent> events = ctx.Engine.EndTurn();

            Assert.Equal(new int[] { 3, 4 }, events.OfType<PropertySold>().Select(e => e.SpaceIndex).ToArray());
            Assert.Equal(new int[] { 5 }, ctx.P1.OwnedSpaces.ToArray());
            Assert.Equal(Refund(ctx, PriceOf(ctx, 4)) - 1, ctx.P1.Cash);
            Assert.False(ctx.P1.IsBankrupt);
        }

        [Fact]
        public void AutoSell_MinusThreeHundredWithBuildingsThenProperties_SellsOnlyWhatIsNeeded()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P1, 1, 3, 4);
            int hotel = ctx.Rules.MaxHousesPerProperty + 1;
            ctx.State.SetBuildingLevel(1, hotel);
            ctx.State.SetBuildingLevel(3, hotel);
            ctx.State.SetBuildingLevel(4, hotel);
            int buildings = 0;
            foreach (int index in new int[] { 1, 3, 4 })
            {
                buildings += (hotel - 1) * Refund(ctx, BuildCostOf(ctx, index)) + Refund(ctx, BuildCostOf(ctx, index) * ctx.Rules.HotelCostMultiplier);
            }
            // The debt is a bit bigger than all buildings together, so some properties have to be sold too.
            int debt = buildings + 80;
            ctx.Roll(1, 2);
            ctx.P1.Cash = -debt;

            IReadOnlyList<GameEvent> events = ctx.Engine.EndTurn();

            // Every building is gone, properties go cheapest first and the sale stops the moment cash is >= 0.
            Assert.Equal(0, ctx.State.GetBuildingLevel(1));
            Assert.Equal(0, ctx.State.GetBuildingLevel(3));
            Assert.Equal(0, ctx.State.GetBuildingLevel(4));

            int expectedCash = -debt + buildings;
            List<int> expectedSold = new List<int>();
            foreach (int index in new int[] { 1, 3, 4 })
            {
                if (expectedCash >= 0)
                {
                    break;
                }
                expectedCash += Refund(ctx, PriceOf(ctx, index));
                expectedSold.Add(index);
            }
            Assert.True(expectedCash >= 0, "The three properties must be enough to cover the debt in this scenario.");

            List<int> actualSold = events.OfType<PropertySold>().Select(e => e.SpaceIndex).ToList();
            Assert.Equal(expectedSold, actualSold);
            Assert.Equal(expectedCash, ctx.P1.Cash);
            Assert.True(ctx.P1.Cash >= 0);
            Assert.True(actualSold.Count < 3, "It must not sell all three properties.");

            // Minimal: without the last sale the balance would still be negative.
            PropertySold last = events.OfType<PropertySold>().Last();
            Assert.True(ctx.P1.Cash - last.Refund < 0);
            Assert.Contains(4, ctx.P1.OwnedSpaces);
            Assert.False(ctx.P1.IsBankrupt);
        }

        [Fact]
        public void AutoSell_AlsoRunsWhenThePlayerSoldSomethingByHandButIsStillInDebt()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P1, 1, 3, 4, 5);
            ctx.Roll(1, 2);
            ctx.Engine.SellProperty(5);
            ctx.P1.Cash = -10;

            IReadOnlyList<GameEvent> events = ctx.Engine.EndTurn();

            Assert.NotEmpty(events.OfType<PropertySold>());
            Assert.True(ctx.P1.Cash >= 0);
            Assert.False(ctx.P1.IsBankrupt);
            Assert.Same(ctx.P2, ctx.Engine.CurrentPlayer);
        }

        [Fact]
        public void AutoSell_DoesNotRunWhenThePlayerCoveredTheDebtByHand()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P1, 1, 3, 4, 5);
            ctx.Roll(1, 2);
            ctx.P1.Cash = 100;

            IReadOnlyList<GameEvent> events = ctx.Engine.EndTurn();

            Assert.Empty(events.OfType<PropertySold>());
            Assert.Empty(events.OfType<BuildingSold>());
        }

        [Fact]
        public void AutoSell_RunsAgainInALaterTurnWhereNothingWasSold()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P1, 1, 3, 4, 5);
            ctx.Roll(1, 2);
            ctx.P1.Cash = -10;
            ctx.Engine.SellProperty(5);
            ctx.P1.Cash = -10;
            ctx.Engine.EndTurn();
            ctx.PlayFillerTurn();
            ctx.Roll(1, 2);
            ctx.P1.Cash = -10;

            IReadOnlyList<GameEvent> events = ctx.Engine.EndTurn();

            Assert.NotEmpty(events.OfType<PropertySold>());
            Assert.True(ctx.P1.Cash >= 0);
        }

        // ================= losing because of debt =================

        [Fact]
        public void DebtBiggerThanAllAssets_SellsEverythingAndThePlayerLoses()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P1, 1, 3, 4, 5);
            ctx.State.SetBuildingLevel(1, 2);
            ctx.Roll(1, 2);
            ctx.P1.Cash = -1000000;

            IReadOnlyList<GameEvent> events = ctx.Engine.EndTurn();

            Assert.Equal(2, events.OfType<BuildingSold>().Count());
            Assert.Equal(4, events.OfType<PropertySold>().Count());
            PlayerBankrupt bankrupt = events.OfType<PlayerBankrupt>().Single();
            Assert.Equal("p1", bankrupt.PlayerId);
            Assert.Equal(BankruptcyReason.CouldNotCoverDebt, bankrupt.Reason);
            Assert.Empty(bankrupt.ReleasedSpaces);
            Assert.True(ctx.P1.IsBankrupt);
            Assert.Empty(ctx.P1.OwnedSpaces);
            Assert.Equal(0, ctx.P1.Cash);
            Assert.Null(ctx.State.FindOwner(3));
        }

        [Fact]
        public void NegativeCashWithNothingToSell_MeansLosing()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Roll(4, 5);
            ctx.P1.Cash = -5;

            IReadOnlyList<GameEvent> events = ctx.Engine.EndTurn();

            Assert.Single(events.OfType<PlayerBankrupt>());
            Assert.Empty(events.OfType<PropertySold>());
            Assert.True(ctx.P1.IsBankrupt);
        }

        [Fact]
        public void LosingByDebtInTwoPlayerGame_EndsTheGameWithTheOtherAsWinner()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P1, 3);
            ctx.Roll(1, 2);
            ctx.P1.Cash = -1000000;

            IReadOnlyList<GameEvent> events = ctx.Engine.EndTurn();

            Assert.Equal("p2", events.OfType<GameOver>().Single().WinnerId);
            Assert.Empty(events.OfType<TurnStarted>());
            Assert.True(ctx.Engine.IsGameOver);
            Assert.Same(ctx.P2, ctx.Engine.Winner);
        }

        // ================= the bankruptcy button =================

        [Fact]
        public void DeclaringBankruptcy_TakesEverythingBackToTheBank()
        {
            TurnTestContext ctx = TurnTestContext.Create(3);
            ctx.Give(ctx.P1, 1, 3, 4, 5);
            ctx.State.SetBuildingLevel(3, 2);
            ctx.P1.GetOutOfJailCards = 2;

            IReadOnlyList<GameEvent> events = ctx.Engine.DeclareBankruptcy("p1");

            PlayerBankrupt bankrupt = events.OfType<PlayerBankrupt>().Single();
            Assert.Equal(BankruptcyReason.Declared, bankrupt.Reason);
            Assert.Equal(new int[] { 1, 3, 4, 5 }, bankrupt.ReleasedSpaces.OrderBy(i => i).ToArray());
            Assert.True(ctx.P1.IsBankrupt);
            Assert.Empty(ctx.P1.OwnedSpaces);
            Assert.Equal(0, ctx.P1.Cash);
            Assert.Equal(0, ctx.P1.GetOutOfJailCards);
            Assert.Equal(0, ctx.State.GetBuildingLevel(3));
            Assert.Null(ctx.State.FindOwner(1));
            Assert.Null(ctx.State.FindOwner(5));
        }

        [Fact]
        public void DeclaringBankruptcy_WorksEvenWithPositiveCashAndBeforeRolling()
        {
            TurnTestContext ctx = TurnTestContext.Create(3);
            Assert.Equal(TurnPhase.AwaitingRoll, ctx.Engine.Phase);
            Assert.True(ctx.P1.Cash > 0);

            ctx.Engine.DeclareBankruptcy("p1");

            Assert.True(ctx.P1.IsBankrupt);
            Assert.Equal(0, ctx.P1.Cash);
        }

        [Fact]
        public void DeclaringBankruptcyInYourOwnTurn_PassesTheTurnOn()
        {
            TurnTestContext ctx = TurnTestContext.Create(3);

            IReadOnlyList<GameEvent> events = ctx.Engine.DeclareBankruptcy("p1");

            Assert.Equal("p1", events.OfType<TurnEnded>().Single().PlayerId);
            Assert.Equal("p2", events.OfType<TurnStarted>().Single().PlayerId);
            Assert.Same(ctx.P2, ctx.Engine.CurrentPlayer);
            Assert.Equal(TurnPhase.AwaitingRoll, ctx.Engine.Phase);
            Assert.False(ctx.Engine.IsGameOver);
        }

        [Fact]
        public void DeclaringBankruptcyOutsideYourTurn_DoesNotChangeWhoseTurnItIs()
        {
            TurnTestContext ctx = TurnTestContext.Create(3);
            ctx.Roll(1, 2);

            IReadOnlyList<GameEvent> events = ctx.Engine.DeclareBankruptcy("p3");

            Assert.Single(events);
            Assert.Same(ctx.P1, ctx.Engine.CurrentPlayer);
            Assert.Equal(TurnPhase.AwaitingEndTurn, ctx.Engine.Phase);
            Assert.True(Third(ctx).IsBankrupt);
        }

        [Fact]
        public void DeclaringBankruptcyAfterADouble_StartsTheNextPlayersTurnFresh()
        {
            TurnTestContext ctx = TurnTestContext.Create(3);
            ctx.Roll(1, 1);
            Assert.Equal(TurnPhase.AwaitingRoll, ctx.Engine.Phase);

            ctx.Engine.DeclareBankruptcy("p1");
            IReadOnlyList<GameEvent> events = ctx.Roll(2, 2);

            Assert.Equal(1, events.OfType<ExtraRollGranted>().Single().ConsecutiveDoubles);
            Assert.Equal("p2", events.OfType<DiceRolled>().Single().PlayerId);
        }

        [Fact]
        public void DeclaringBankruptcyWhileInJail_ClearsTheJailStatus()
        {
            TurnTestContext ctx = TurnTestContext.Create(3);
            ctx.PutInJail(ctx.P2, 2);

            ctx.Engine.DeclareBankruptcy("p2");

            Assert.False(ctx.P2.IsInJail);
            Assert.Equal(0, ctx.P2.JailTurnsRemaining);
        }

        [Fact]
        public void DeclaringBankruptcy_IsRejectedForUnknownOrAlreadyLostPlayers()
        {
            TurnTestContext ctx = TurnTestContext.Create(3);
            ctx.Engine.DeclareBankruptcy("p3");

            Assert.Throws<InvalidOperationException>(() => ctx.Engine.DeclareBankruptcy("p3"));
            Assert.Throws<InvalidOperationException>(() => ctx.Engine.DeclareBankruptcy("nobody"));
        }

        [Fact]
        public void PropertiesOfABankruptPlayer_AreFreeToBuyAndChargeNoRent()
        {
            TurnTestContext ctx = TurnTestContext.Create(3);
            ctx.Give(ctx.P2, 3);
            ctx.Engine.DeclareBankruptcy("p2");

            IReadOnlyList<GameEvent> events = ctx.Roll(1, 2);

            Assert.Empty(events.OfType<RentPaid>());
            Assert.Single(events.OfType<PurchaseOffered>());
        }

        // ================= turn order =================

        [Fact]
        public void LostPlayers_AreSkippedInTheTurnOrder()
        {
            TurnTestContext ctx = TurnTestContext.Create(3);
            ctx.Engine.DeclareBankruptcy("p2");
            ctx.Roll(1, 2);

            IReadOnlyList<GameEvent> events = ctx.Engine.EndTurn();

            Assert.Same(Third(ctx), ctx.Engine.CurrentPlayer);
            Assert.Equal("p3", events.OfType<TurnStarted>().Single().PlayerId);

            ctx.PlayFillerTurn();

            Assert.Same(ctx.P1, ctx.Engine.CurrentPlayer);
        }

        [Fact]
        public void LostPlayers_AreSkippedInAFourPlayerGameIncludingTheWrapAround()
        {
            TurnTestContext ctx = TurnTestContext.Create(4);
            ctx.Engine.DeclareBankruptcy("p2");
            ctx.Engine.DeclareBankruptcy("p3");

            ctx.Roll(1, 2);
            ctx.Engine.EndTurn();
            Assert.Same(Fourth(ctx), ctx.Engine.CurrentPlayer);

            ctx.PlayFillerTurn();
            Assert.Same(ctx.P1, ctx.Engine.CurrentPlayer);
        }

        [Fact]
        public void WhenThePlayerWhoLostWasFirst_TheWrapAroundSkipsThemToo()
        {
            TurnTestContext ctx = TurnTestContext.Create(3);
            ctx.Engine.DeclareBankruptcy("p1");
            Assert.Same(ctx.P2, ctx.Engine.CurrentPlayer);

            ctx.PlayFillerTurn();
            ctx.PlayFillerTurn();

            Assert.Same(ctx.P2, ctx.Engine.CurrentPlayer);
        }

        [Fact]
        public void GetActivePlayers_ExcludesLostPlayers()
        {
            TurnTestContext ctx = TurnTestContext.Create(3);
            ctx.Engine.DeclareBankruptcy("p2");

            IReadOnlyList<Player> active = ctx.State.GetActivePlayers();

            Assert.Equal(new string[] { "p1", "p3" }, active.Select(p => p.Id).ToArray());
        }

        // ================= end of the game =================

        [Fact]
        public void TwoPlayers_WhenOneLoses_TheOtherWinsAndTheGameIsOver()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);

            IReadOnlyList<GameEvent> events = ctx.Engine.DeclareBankruptcy("p1");

            GameOver over = events.OfType<GameOver>().Single();
            Assert.Equal("p2", over.WinnerId);
            Assert.Equal("p2", over.PlayerId);
            Assert.Empty(events.OfType<TurnStarted>());
            Assert.True(ctx.Engine.IsGameOver);
            Assert.Same(ctx.P2, ctx.Engine.Winner);
        }

        [Fact]
        public void TwoPlayers_TheLoserCanBeTheOneWhoseTurnItIsNot()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);

            IReadOnlyList<GameEvent> events = ctx.Engine.DeclareBankruptcy("p2");

            Assert.Equal("p1", events.OfType<GameOver>().Single().WinnerId);
            Assert.Same(ctx.P1, ctx.Engine.Winner);
        }

        [Fact]
        public void FourPlayers_TheGameEndsOnlyWhenOneIsLeft()
        {
            TurnTestContext ctx = TurnTestContext.Create(4);
            ctx.Roll(1, 2);

            IReadOnlyList<GameEvent> first = ctx.Engine.DeclareBankruptcy("p2");
            Assert.Empty(first.OfType<GameOver>());
            Assert.False(ctx.Engine.IsGameOver);
            Assert.Same(ctx.P1, ctx.Engine.CurrentPlayer);

            ctx.Engine.EndTurn();
            Assert.Same(Third(ctx), ctx.Engine.CurrentPlayer);

            IReadOnlyList<GameEvent> second = ctx.Engine.DeclareBankruptcy("p3");
            Assert.Empty(second.OfType<GameOver>());
            Assert.False(ctx.Engine.IsGameOver);
            Assert.Same(Fourth(ctx), ctx.Engine.CurrentPlayer);

            IReadOnlyList<GameEvent> third = ctx.Engine.DeclareBankruptcy("p4");
            Assert.Equal("p1", third.OfType<GameOver>().Single().WinnerId);
            Assert.True(ctx.Engine.IsGameOver);
            Assert.Same(ctx.P1, ctx.Engine.Winner);
        }

        [Fact]
        public void FourPlayers_MixedLossesByDebtAndByButton_LeaveOneWinner()
        {
            TurnTestContext ctx = TurnTestContext.Create(4);
            ctx.Engine.DeclareBankruptcy("p4");
            ctx.Roll(1, 2);
            ctx.P1.Cash = -1000000;
            ctx.Engine.EndTurn();
            Assert.True(ctx.P1.IsBankrupt);
            Assert.False(ctx.Engine.IsGameOver);
            Assert.Same(ctx.P2, ctx.Engine.CurrentPlayer);

            IReadOnlyList<GameEvent> events = ctx.Engine.DeclareBankruptcy("p2");

            Assert.Equal("p3", events.OfType<GameOver>().Single().WinnerId);
        }

        [Fact]
        public void AfterTheGameIsOver_EveryActionIsRejected()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P2, 3, 5);
            ctx.Engine.DeclareBankruptcy("p1");

            Assert.Throws<InvalidOperationException>(() => ctx.Engine.Roll());
            Assert.Throws<InvalidOperationException>(() => ctx.Engine.EndTurn());
            Assert.Throws<InvalidOperationException>(() => ctx.Engine.PayJailFine());
            Assert.Throws<InvalidOperationException>(() => ctx.Engine.UseGetOutOfJailCard());
            Assert.Throws<InvalidOperationException>(() => ctx.Engine.BuyCurrentSpace());
            Assert.Throws<InvalidOperationException>(() => ctx.Engine.Build(3));
            Assert.Throws<InvalidOperationException>(() => ctx.Engine.SellBuilding(3));
            Assert.Throws<InvalidOperationException>(() => ctx.Engine.SellProperty(5));
            Assert.Throws<InvalidOperationException>(() => ctx.Engine.DeclareBankruptcy("p2"));
        }

        [Fact]
        public void OnlyOneGameOverEvent_IsProducedWhenTheGameEnds()
        {
            TurnTestContext ctx = TurnTestContext.Create(3);
            ctx.Engine.DeclareBankruptcy("p2");

            IReadOnlyList<GameEvent> events = ctx.Engine.DeclareBankruptcy("p3");

            Assert.Single(events.OfType<GameOver>());
            Assert.Equal("p1", events.OfType<GameOver>().Single().WinnerId);
        }
    }

    public class SaleRulesTests
    {
        [Fact]
        public void Refund_IsThePercentRoundedDown()
        {
            Assert.Equal(17, SaleCalculator.Refund(35, 50));
            Assert.Equal(35, SaleCalculator.Refund(35, 100));
            Assert.Equal(0, SaleCalculator.Refund(35, 0));
            Assert.Equal(0, SaleCalculator.Refund(0, 50));
            Assert.Equal(0, SaleCalculator.Refund(-10, 50));
        }

        [Fact]
        public void Refund_DoesNotOverflowOnHugeAmounts()
        {
            Assert.Equal(1000000000, SaleCalculator.Refund(2000000000, 50));
        }

        [Fact]
        public void RulesFile_HasTheRefundPercent()
        {
            GameRules rules = GameRulesLoader.LoadFromFile(TestBoards.RulesJsonPath);

            Assert.Equal(70, rules.SellRefundPercent);
        }

        [Theory]
        [InlineData(-1)]
        [InlineData(101)]
        public void RefundPercentOutsideZeroToHundred_IsRejected(int percent)
        {
            string json = "{ \"startingCash\": 1, \"startBonus\": 1, \"jailFine\": 1, \"jailTurnsFromGoToJailSpace\": 2, " +
                          "\"jailTurnsFromTripleDouble\": 3, \"tripleDoubleLimit\": 3, \"diceSides\": 6, " +
                          "\"maxHousesPerProperty\": 4, \"railroadRents\": [1], \"sellRefundPercent\": " + percent + ", " +
                          "\"utilityRent\": { \"oneOwned\": 1, \"bothOwned\": 2, \"perProperty\": 0, \"perHouse\": 0, \"perHotel\": 0 } }";

            RulesLoadException ex = Assert.Throws<RulesLoadException>(() => GameRulesLoader.LoadFromJson(json));

            Assert.Contains("sellRefundPercent", ex.Message);
        }
    }
}
