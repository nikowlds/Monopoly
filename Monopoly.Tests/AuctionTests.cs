using System;
using System.Collections.Generic;
using System.Linq;
using Monopoly.Core;
using Monopoly.Core.Events;
using Monopoly.Core.Turns;
using Monopoly.Tests.Helpers;
using Xunit;

namespace Monopoly.Tests
{
    /// <summary>Auctions after "Nie kupuj", automatic end of the turn and the turn clock (ForceEndTurn).</summary>
    public class AuctionTests
    {
        private static TurnTestContext CreateWithAuctions(int players, bool autoEnd)
        {
            TurnTestContext ctx = TurnTestContext.Create(players);
            ctx.Engine.AuctionsEnabled = true;
            ctx.Engine.AutoEndTurn = autoEnd;
            return ctx;
        }

        // Space 3 is a free property; a roll of (1,2) from Start lands on it.

        [Fact]
        public void Decline_StartsAnAuction()
        {
            TurnTestContext ctx = CreateWithAuctions(3, false);
            ctx.Roll(1, 2);

            IReadOnlyList<GameEvent> events = ctx.Engine.DeclinePurchase();

            Assert.Equal(TurnPhase.Auction, ctx.Engine.Phase);
            Assert.NotNull(ctx.Engine.Auction);
            Assert.Equal(3, ctx.Engine.Auction!.SpaceIndex);
            Assert.Single(events.OfType<AuctionStarted>());
        }

        [Fact]
        public void Auction_HighestBidderWinsWhenOthersPass()
        {
            TurnTestContext ctx = CreateWithAuctions(3, false);
            ctx.Roll(1, 2);
            ctx.Engine.DeclinePurchase();
            int bid = ctx.Rules.AuctionMinBid;
            int cashBefore = ctx.State.FindPlayer("p2")!.Cash;

            ctx.Engine.PlaceBid("p2", bid);
            ctx.Engine.PassAuction("p1");
            IReadOnlyList<GameEvent> events = ctx.Engine.PassAuction("p3");

            AuctionWon won = events.OfType<AuctionWon>().Single();
            Assert.Equal("p2", won.PlayerId);
            Assert.Equal(bid, won.Amount);
            Assert.Contains(3, ctx.State.FindPlayer("p2")!.OwnedSpaces);
            Assert.Equal(cashBefore - bid, ctx.State.FindPlayer("p2")!.Cash);
            Assert.Null(ctx.Engine.Auction);
            Assert.Equal(TurnPhase.AwaitingEndTurn, ctx.Engine.Phase);
        }

        [Fact]
        public void Auction_NobodyBids_SpaceStaysFree()
        {
            TurnTestContext ctx = CreateWithAuctions(2, false);
            ctx.Roll(1, 2);
            ctx.Engine.DeclinePurchase();

            ctx.Engine.PassAuction("p1");
            IReadOnlyList<GameEvent> events = ctx.Engine.PassAuction("p2");

            Assert.Single(events.OfType<AuctionEndedWithoutSale>());
            Assert.Null(ctx.State.FindOwner(3));
        }

        [Fact]
        public void Auction_BidMustRaiseByIncrement()
        {
            TurnTestContext ctx = CreateWithAuctions(3, false);
            ctx.Roll(1, 2);
            ctx.Engine.DeclinePurchase();
            int bid = ctx.Rules.AuctionMinBid;
            ctx.Engine.PlaceBid("p2", bid);

            Assert.Throws<InvalidOperationException>(() => ctx.Engine.PlaceBid("p3", bid));
            ctx.Engine.PlaceBid("p3", bid + ctx.Rules.AuctionMinIncrement);
        }

        [Fact]
        public void Auction_CannotBidMoreThanCash_OrAfterPassing()
        {
            TurnTestContext ctx = CreateWithAuctions(3, false);
            ctx.Roll(1, 2);
            ctx.Engine.DeclinePurchase();

            Assert.Throws<InvalidOperationException>(() => ctx.Engine.PlaceBid("p2", ctx.State.FindPlayer("p2")!.Cash + 1));
            ctx.Engine.PassAuction("p2");
            Assert.Throws<InvalidOperationException>(() => ctx.Engine.PlaceBid("p2", ctx.Rules.AuctionMinBid));
        }

        [Fact]
        public void Auction_ExpireGivesTheSpaceToTheHighBidder()
        {
            TurnTestContext ctx = CreateWithAuctions(3, false);
            ctx.Roll(1, 2);
            ctx.Engine.DeclinePurchase();
            ctx.Engine.PlaceBid("p3", ctx.Rules.AuctionMinBid);

            IReadOnlyList<GameEvent> events = ctx.Engine.ExpireAuction();

            Assert.Equal("p3", events.OfType<AuctionWon>().Single().PlayerId);
        }

        [Fact]
        public void Auction_ExpireWithoutBids_EndsWithoutSale()
        {
            TurnTestContext ctx = CreateWithAuctions(2, false);
            ctx.Roll(1, 2);
            ctx.Engine.DeclinePurchase();

            IReadOnlyList<GameEvent> events = ctx.Engine.ExpireAuction();

            Assert.Single(events.OfType<AuctionEndedWithoutSale>());
            Assert.Equal(TurnPhase.AwaitingEndTurn, ctx.Engine.Phase);
        }

        [Fact]
        public void WithAuctions_RollingOrEndingWithAnOpenOffer_Throws()
        {
            TurnTestContext ctx = CreateWithAuctions(2, false);
            ctx.Roll(1, 2);

            Assert.Throws<InvalidOperationException>(() => ctx.Engine.EndTurn());
        }

        [Fact]
        public void AutoEnd_EndsTheTurnAfterARollWithNothingToDecide()
        {
            TurnTestContext ctx = CreateWithAuctions(2, true);

            ctx.Roll(2, 3); // space 5: a railway, so there is an offer
            Assert.Equal("p1", ctx.Engine.CurrentPlayer.Id);
            ctx.Engine.DeclinePurchase();
            ctx.Engine.PassAuction("p1");
            ctx.Engine.PassAuction("p2");

            Assert.Equal("p2", ctx.Engine.CurrentPlayer.Id);
        }

        [Fact]
        public void AutoEnd_EndsTheTurnAfterBuying()
        {
            TurnTestContext ctx = CreateWithAuctions(2, true);
            ctx.Roll(1, 2);

            ctx.Engine.BuyCurrentSpace();

            Assert.Equal("p2", ctx.Engine.CurrentPlayer.Id);
            Assert.Equal(TurnPhase.AwaitingRoll, ctx.Engine.Phase);
        }

        [Fact]
        public void AutoEnd_DoesNotEndTheTurnAfterADouble()
        {
            TurnTestContext ctx = CreateWithAuctions(2, true);
            ctx.Roll(1, 1); // space 2, a double

            Assert.Equal("p1", ctx.Engine.CurrentPlayer.Id);
        }

        [Fact]
        public void ForceEndTurn_DeclinesTheOffer_ThenEndsAfterTheAuction()
        {
            TurnTestContext ctx = CreateWithAuctions(2, false);
            ctx.Roll(1, 2);

            IReadOnlyList<GameEvent> first = ctx.Engine.ForceEndTurn();
            Assert.Single(first.OfType<AuctionStarted>());
            Assert.Equal(TurnPhase.Auction, ctx.Engine.Phase);

            ctx.Engine.ForceEndTurn();
            Assert.Equal("p2", ctx.Engine.CurrentPlayer.Id);
        }

        [Fact]
        public void Snapshot_KeepsTheAuction()
        {
            TurnTestContext ctx = CreateWithAuctions(3, false);
            ctx.Roll(1, 2);
            ctx.Engine.DeclinePurchase();
            ctx.Engine.PlaceBid("p2", ctx.Rules.AuctionMinBid);

            TurnEngineSnapshot snapshot = ctx.Engine.CreateSnapshot();
            ctx.Engine.RestoreSnapshot(snapshot);

            Assert.Equal(TurnPhase.Auction, ctx.Engine.Phase);
            Assert.Equal("p2", ctx.Engine.Auction!.HighBidderId);
        }
    }
}
