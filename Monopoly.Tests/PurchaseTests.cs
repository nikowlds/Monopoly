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
    public class PurchaseTests
    {
        private static int PriceOf(TurnTestContext ctx, int index)
        {
            return ((OwnableSpace)ctx.State.Board[index]).Price;
        }

        [Fact]
        public void LandingOnFreeProperty_OffersItForSale()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);

            IReadOnlyList<GameEvent> events = ctx.Roll(1, 2);

            PurchaseOffered offer = events.OfType<PurchaseOffered>().Single();
            Assert.Equal(3, offer.SpaceIndex);
            Assert.Equal(PriceOf(ctx, 3), offer.Price);
            Assert.Equal(3, ctx.Engine.PendingPurchaseSpaceIndex);
            Assert.Null(ctx.State.FindOwner(3));
        }

        [Fact]
        public void BuyingTheOfferedSpace_TakesPriceAndMakesPlayerTheOwner()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Roll(1, 2);

            IReadOnlyList<GameEvent> events = ctx.Engine.BuyCurrentSpace();

            PropertyPurchased bought = events.OfType<PropertyPurchased>().Single();
            Assert.Equal(3, bought.SpaceIndex);
            Assert.Equal(PriceOf(ctx, 3), bought.Price);
            Assert.Equal(ctx.Rules.StartingCash - PriceOf(ctx, 3), ctx.P1.Cash);
            Assert.Contains(3, ctx.P1.OwnedSpaces);
            Assert.Same(ctx.P1, ctx.State.FindOwner(3));
            Assert.Null(ctx.Engine.PendingPurchaseSpaceIndex);
        }

        [Fact]
        public void DecliningByEndingTheTurn_ChangesNothing()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Roll(1, 2);

            ctx.Engine.EndTurn();

            Assert.Null(ctx.State.FindOwner(3));
            Assert.Equal(ctx.Rules.StartingCash, ctx.P1.Cash);
            Assert.Empty(ctx.P1.OwnedSpaces);
            Assert.Null(ctx.Engine.PendingPurchaseSpaceIndex);
            Assert.Throws<InvalidOperationException>(() => ctx.Engine.BuyCurrentSpace());
        }

        [Fact]
        public void DecliningByRollingAgain_ChangesNothing()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Roll(2, 2);
            Assert.Equal(4, ctx.Engine.PendingPurchaseSpaceIndex);

            ctx.Roll(1, 2);

            Assert.Null(ctx.Engine.PendingPurchaseSpaceIndex);
            Assert.Null(ctx.State.FindOwner(4));
            Assert.Throws<InvalidOperationException>(() => ctx.Engine.BuyCurrentSpace());
            Assert.Equal(ctx.Rules.StartingCash, ctx.P1.Cash);
        }

        [Fact]
        public void BuyingWithoutEnoughCash_IsRejectedAndOfferStays()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Roll(1, 2);
            ctx.P1.Cash = PriceOf(ctx, 3) - 1;

            Assert.Throws<InvalidOperationException>(() => ctx.Engine.BuyCurrentSpace());

            Assert.Equal(PriceOf(ctx, 3) - 1, ctx.P1.Cash);
            Assert.Null(ctx.State.FindOwner(3));
            Assert.Equal(3, ctx.Engine.PendingPurchaseSpaceIndex);
        }

        [Fact]
        public void BuyingWithExactlyEnoughCash_LeavesZero()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Roll(1, 2);
            ctx.P1.Cash = PriceOf(ctx, 3);

            ctx.Engine.BuyCurrentSpace();

            Assert.Equal(0, ctx.P1.Cash);
        }

        [Fact]
        public void BuyingTwice_IsRejected()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Roll(1, 2);
            ctx.Engine.BuyCurrentSpace();

            Assert.Throws<InvalidOperationException>(() => ctx.Engine.BuyCurrentSpace());
        }

        [Fact]
        public void BuyingBeforeAnyOffer_IsRejected()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);

            Assert.Throws<InvalidOperationException>(() => ctx.Engine.BuyCurrentSpace());
        }

        [Fact]
        public void LandingOnSpaceOwnedByAnotherPlayer_OffersNothing()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P2, 3);

            IReadOnlyList<GameEvent> events = ctx.Roll(1, 2);

            Assert.Empty(events.OfType<PurchaseOffered>());
            Assert.Null(ctx.Engine.PendingPurchaseSpaceIndex);
        }

        [Fact]
        public void LandingOnOwnSpace_OffersNothingAndChargesNothing()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P1, 3);

            IReadOnlyList<GameEvent> events = ctx.Roll(1, 2);

            Assert.Empty(events.OfType<PurchaseOffered>());
            Assert.Empty(events.OfType<RentPaid>());
            Assert.Equal(ctx.Rules.StartingCash, ctx.P1.Cash);
        }

        [Fact]
        public void RailroadAndUtility_CanBeBought()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Roll(2, 3);
            Assert.IsType<RailroadSpace>(ctx.State.Board[ctx.P1.Position]);
            ctx.Engine.BuyCurrentSpace();
            Assert.Same(ctx.P1, ctx.State.FindOwner(5));

            ctx.Engine.EndTurn();
            ctx.PlayFillerTurn();
            ctx.P1.Position = 8;
            ctx.Roll(1, 3);
            Assert.IsType<UtilitySpace>(ctx.State.Board[ctx.P1.Position]);
            ctx.Engine.BuyCurrentSpace();

            Assert.Same(ctx.P1, ctx.State.FindOwner(12));
            Assert.Equal(ctx.Rules.StartingCash - PriceOf(ctx, 5) - PriceOf(ctx, 12), ctx.P1.Cash);
        }

        [Fact]
        public void PropertyManager_RejectsBuyingOwnedSpace()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P2, 3);
            PropertyManager manager = new PropertyManager(ctx.State, ctx.Rules);

            Assert.Throws<InvalidOperationException>(() => manager.Buy(ctx.P1, 3));
        }

        [Fact]
        public void PropertyManager_RejectsBuyingNonPurchasableSpace()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            PropertyManager manager = new PropertyManager(ctx.State, ctx.Rules);

            Assert.Throws<InvalidOperationException>(() => manager.Buy(ctx.P1, 0));
            Assert.Throws<InvalidOperationException>(() => manager.Buy(ctx.P1, 9));
            Assert.Throws<InvalidOperationException>(() => manager.Buy(ctx.P1, 99));
        }
    }
}
