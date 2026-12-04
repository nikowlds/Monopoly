using System;
using System.Collections.Generic;
using System.Linq;
using Monopoly.Core;
using Monopoly.Core.Economy;
using Monopoly.Core.Events;
using Monopoly.Core.Trading;
using Monopoly.Core.Turns;
using Monopoly.Tests.Helpers;
using Xunit;

namespace Monopoly.Tests
{
    public class TradeTests
    {
        // Board (config/board.json): "Kraj 1" = 1, 3, 4; "Kraj 2" = 6, 8; railroads 5, 15, 25, 35; utilities 12, 28; 0 = Start (cannot be owned).

        private sealed class Fixture
        {
            public Fixture(int playerCount)
            {
                Ctx = TurnTestContext.Create(playerCount);
                Service = new TradeService(Ctx.State);
            }

            public TurnTestContext Ctx { get; }
            public TradeService Service { get; }
            public Player P1 { get { return Ctx.P1; } }
            public Player P2 { get { return Ctx.P2; } }
            public Player P3 { get { return Ctx.State.Players[2]; } }

            public TradeOffer Propose(string from, string to, TradeSide offered, TradeSide requested)
            {
                TradeOffer offer;
                Service.Propose(from, to, offered, requested, out offer);
                return offer;
            }
        }

        private static void AssertUntouched(Fixture f, int p1Cash, int p2Cash, int[] p1Spaces, int[] p2Spaces)
        {
            Assert.Equal(p1Cash, f.P1.Cash);
            Assert.Equal(p2Cash, f.P2.Cash);
            Assert.Equal(p1Spaces.OrderBy(i => i).ToArray(), f.P1.OwnedSpaces.OrderBy(i => i).ToArray());
            Assert.Equal(p2Spaces.OrderBy(i => i).ToArray(), f.P2.OwnedSpaces.OrderBy(i => i).ToArray());
        }

        // ================= proposing =================

        [Fact]
        public void Propose_CreatesAnOpenOffer_AndMovesNothing()
        {
            Fixture f = new Fixture(2);
            f.Ctx.Give(f.P1, 5);
            TradeOffer offer;

            IReadOnlyList<GameEvent> events = f.Service.Propose("p1", "p2", TradeSide.OfSpaces(5), TradeSide.OfCash(100), out offer);

            TradeProposed proposed = events.OfType<TradeProposed>().Single();
            Assert.Equal(offer.Id, proposed.OfferId);
            Assert.Equal("p1", proposed.PlayerId);
            Assert.Equal("p2", proposed.TargetId);
            Assert.Equal(TradeStatus.Proposed, offer.Status);
            Assert.Same(offer, f.Service.GetOffer(offer.Id));
            Assert.Single(f.Service.Offers);
            AssertUntouched(f, f.Ctx.Rules.StartingCash, f.Ctx.Rules.StartingCash, new int[] { 5 }, new int[0]);
        }

        [Fact]
        public void OfferIds_AreUnique()
        {
            Fixture f = new Fixture(2);
            TradeOffer a = f.Propose("p1", "p2", TradeSide.OfCash(1), TradeSide.Nothing);
            TradeOffer b = f.Propose("p1", "p2", TradeSide.OfCash(2), TradeSide.Nothing);

            Assert.NotEqual(a.Id, b.Id);
        }

        [Fact]
        public void GiftsAreAllowed_ASideMayBeEmpty()
        {
            Fixture f = new Fixture(2);
            f.Ctx.Give(f.P1, 5);

            TradeOffer offer = f.Propose("p1", "p2", TradeSide.OfSpaces(5), TradeSide.Nothing);
            f.Service.Accept(offer.Id, "p2");

            Assert.Equal(new int[] { 5 }, f.P2.OwnedSpaces.ToArray());
            Assert.Empty(f.P1.OwnedSpaces);
        }

        // ================= accepting =================

        [Fact]
        public void Accept_SwapsCashPropertiesAndJailCards_InBothDirections()
        {
            Fixture f = new Fixture(2);
            f.Ctx.Give(f.P1, 5, 1);
            f.Ctx.Give(f.P2, 15);
            f.P1.GetOutOfJailCards = 2;
            f.P2.GetOutOfJailCards = 1;
            int cash = f.Ctx.Rules.StartingCash;
            TradeOffer offer = f.Propose("p1", "p2",
                new TradeSide(50, new int[] { 5, 1 }, 1),
                new TradeSide(120, new int[] { 15 }, 1));

            IReadOnlyList<GameEvent> events = f.Service.Accept(offer.Id, "p2");

            TradeAccepted accepted = events.OfType<TradeAccepted>().Single();
            Assert.Equal(offer.Id, accepted.OfferId);
            Assert.Equal("p1", accepted.PlayerId);
            Assert.Equal("p2", accepted.TargetId);
            Assert.Equal(TradeStatus.Accepted, offer.Status);

            Assert.Equal(cash - 50 + 120, f.P1.Cash);
            Assert.Equal(cash + 50 - 120, f.P2.Cash);
            Assert.Equal(new int[] { 15 }, f.P1.OwnedSpaces.ToArray());
            Assert.Equal(new int[] { 1, 5 }, f.P2.OwnedSpaces.OrderBy(i => i).ToArray());
            Assert.Equal(2 - 1 + 1, f.P1.GetOutOfJailCards);
            Assert.Equal(1 + 1 - 1, f.P2.GetOutOfJailCards);
            Assert.Equal(f.P2, f.Ctx.State.FindOwner(5));
            Assert.Equal(f.P1, f.Ctx.State.FindOwner(15));
        }

        [Fact]
        public void Accept_DoesNotChangeTheTurn()
        {
            Fixture f = new Fixture(3);
            f.Ctx.Give(f.P2, 5);
            TradeOffer offer = f.Propose("p2", "p3", TradeSide.OfSpaces(5), TradeSide.OfCash(10));
            Player currentBefore = f.Ctx.Engine.CurrentPlayer;
            TurnPhase phaseBefore = f.Ctx.Engine.Phase;

            f.Service.Accept(offer.Id, "p3");

            Assert.Same(currentBefore, f.Ctx.Engine.CurrentPlayer);
            Assert.Equal(phaseBefore, f.Ctx.Engine.Phase);
        }

        [Fact]
        public void OnlyTheTargetCanAccept()
        {
            Fixture f = new Fixture(3);
            TradeOffer offer = f.Propose("p1", "p2", TradeSide.OfCash(10), TradeSide.Nothing);

            Assert.Throws<InvalidOperationException>(() => f.Service.Accept(offer.Id, "p1"));
            Assert.Throws<InvalidOperationException>(() => f.Service.Accept(offer.Id, "p3"));
            Assert.Equal(TradeStatus.Proposed, offer.Status);
        }

        [Fact]
        public void AnOfferCanBeAnsweredOnlyOnce()
        {
            Fixture f = new Fixture(2);
            TradeOffer offer = f.Propose("p1", "p2", TradeSide.OfCash(10), TradeSide.Nothing);
            f.Service.Accept(offer.Id, "p2");

            Assert.Throws<InvalidOperationException>(() => f.Service.Accept(offer.Id, "p2"));
            Assert.Throws<InvalidOperationException>(() => f.Service.Reject(offer.Id, "p2"));
            Assert.Throws<InvalidOperationException>(() => f.Service.Cancel(offer.Id, "p1"));
            Assert.Equal(f.Ctx.Rules.StartingCash - 10, f.P1.Cash);
        }

        [Fact]
        public void UnknownOfferId_Throws()
        {
            Fixture f = new Fixture(2);

            Assert.Throws<InvalidOperationException>(() => f.Service.Accept(42, "p2"));
            Assert.Null(f.Service.GetOffer(42));
        }

        // ================= rejecting, cancelling, countering =================

        [Fact]
        public void Reject_ClosesTheOffer_AndMovesNothing()
        {
            Fixture f = new Fixture(2);
            f.Ctx.Give(f.P1, 5);
            TradeOffer offer = f.Propose("p1", "p2", TradeSide.OfSpaces(5), TradeSide.OfCash(100));

            IReadOnlyList<GameEvent> events = f.Service.Reject(offer.Id, "p2");

            TradeRejected rejected = events.OfType<TradeRejected>().Single();
            Assert.Equal("p2", rejected.PlayerId);
            Assert.Equal("p1", rejected.ProposerId);
            Assert.Equal(TradeStatus.Rejected, offer.Status);
            AssertUntouched(f, f.Ctx.Rules.StartingCash, f.Ctx.Rules.StartingCash, new int[] { 5 }, new int[0]);
            Assert.Throws<InvalidOperationException>(() => f.Service.Accept(offer.Id, "p2"));
        }

        [Fact]
        public void OnlyTheTargetCanReject()
        {
            Fixture f = new Fixture(2);
            TradeOffer offer = f.Propose("p1", "p2", TradeSide.OfCash(10), TradeSide.Nothing);

            Assert.Throws<InvalidOperationException>(() => f.Service.Reject(offer.Id, "p1"));
        }

        [Fact]
        public void Cancel_ByTheProposer_ClosesTheOffer()
        {
            Fixture f = new Fixture(2);
            TradeOffer offer = f.Propose("p1", "p2", TradeSide.OfCash(10), TradeSide.Nothing);

            IReadOnlyList<GameEvent> events = f.Service.Cancel(offer.Id, "p1");

            TradeCancelled cancelled = events.OfType<TradeCancelled>().Single();
            Assert.Equal(TradeCancelReason.WithdrawnByProposer, cancelled.Reason);
            Assert.Equal(TradeStatus.Cancelled, offer.Status);
            Assert.Throws<InvalidOperationException>(() => f.Service.Accept(offer.Id, "p2"));
            Assert.Equal(f.Ctx.Rules.StartingCash, f.P1.Cash);
        }

        [Fact]
        public void OnlyTheProposerCanCancel()
        {
            Fixture f = new Fixture(2);
            TradeOffer offer = f.Propose("p1", "p2", TradeSide.OfCash(10), TradeSide.Nothing);

            Assert.Throws<InvalidOperationException>(() => f.Service.Cancel(offer.Id, "p2"));
            Assert.Equal(TradeStatus.Proposed, offer.Status);
        }

        [Fact]
        public void Counter_RejectsTheOriginal_AndCreatesANewOfferInTheOppositeDirection()
        {
            Fixture f = new Fixture(2);
            f.Ctx.Give(f.P1, 5);
            TradeOffer original = f.Propose("p1", "p2", TradeSide.OfSpaces(5), TradeSide.OfCash(100));
            TradeOffer counter;

            IReadOnlyList<GameEvent> events = f.Service.Counter(original.Id, "p2", TradeSide.OfCash(200), TradeSide.OfSpaces(5), out counter);

            Assert.Equal(TradeStatus.Rejected, original.Status);
            Assert.Single(events.OfType<TradeRejected>());
            TradeProposed proposed = events.OfType<TradeProposed>().Single();
            Assert.Equal(counter.Id, proposed.OfferId);
            Assert.Equal(original.Id, proposed.CounterToOfferId);
            Assert.Equal("p2", counter.ProposerId);
            Assert.Equal("p1", counter.TargetId);
            Assert.Equal(original.Id, counter.CounterToOfferId);
            Assert.Equal(TradeStatus.Proposed, counter.Status);

            f.Service.Accept(counter.Id, "p1");

            Assert.Equal(new int[] { 5 }, f.P2.OwnedSpaces.ToArray());
            Assert.Equal(f.Ctx.Rules.StartingCash + 200, f.P1.Cash);
            Assert.Equal(f.Ctx.Rules.StartingCash - 200, f.P2.Cash);
        }

        [Fact]
        public void Counter_OnlyByTheTarget()
        {
            Fixture f = new Fixture(2);
            TradeOffer original = f.Propose("p1", "p2", TradeSide.OfCash(10), TradeSide.Nothing);
            TradeOffer counter;

            Assert.Throws<InvalidOperationException>(() => f.Service.Counter(original.Id, "p1", TradeSide.OfCash(5), TradeSide.Nothing, out counter));
            Assert.Equal(TradeStatus.Proposed, original.Status);
        }

        [Fact]
        public void InvalidCounter_LeavesTheOriginalOpen()
        {
            Fixture f = new Fixture(2);
            TradeOffer original = f.Propose("p1", "p2", TradeSide.OfCash(10), TradeSide.Nothing);
            TradeOffer counter;

            // p2 does not own space 5.
            Assert.Throws<InvalidOperationException>(() => f.Service.Counter(original.Id, "p2", TradeSide.OfSpaces(5), TradeSide.Nothing, out counter));

            Assert.Equal(TradeStatus.Proposed, original.Status);
            Assert.Single(f.Service.Offers);
        }

        // ================= validation when proposing (cheating attempts) =================

        [Fact]
        public void OfferingSomeoneElsesProperty_IsRejected()
        {
            Fixture f = new Fixture(2);
            f.Ctx.Give(f.P2, 5);

            InvalidOperationException ex = Assert.Throws<InvalidOperationException>(() =>
                f.Propose("p1", "p2", TradeSide.OfSpaces(5), TradeSide.OfCash(1)));

            Assert.Contains("5", ex.Message);
            Assert.Empty(f.Service.Offers);
        }

        [Fact]
        public void RequestingAPropertyTheTargetDoesNotOwn_IsRejected()
        {
            Fixture f = new Fixture(2);
            f.Ctx.Give(f.P1, 15);

            Assert.Throws<InvalidOperationException>(() =>
                f.Propose("p1", "p2", TradeSide.OfCash(10), TradeSide.OfSpaces(15)));
        }

        [Fact]
        public void OfferingAFreeProperty_IsRejected()
        {
            Fixture f = new Fixture(2);

            Assert.Throws<InvalidOperationException>(() => f.Propose("p1", "p2", TradeSide.OfSpaces(5), TradeSide.Nothing));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(2)]
        [InlineData(10)]
        [InlineData(40)]
        [InlineData(-1)]
        public void SpacesThatCannotBeOwnedOrDoNotExist_AreRejected(int spaceIndex)
        {
            Fixture f = new Fixture(2);

            Assert.Throws<InvalidOperationException>(() => f.Propose("p1", "p2", TradeSide.OfSpaces(spaceIndex), TradeSide.Nothing));
        }

        [Fact]
        public void TheSameSpaceTwiceInOneSide_IsRejected()
        {
            Fixture f = new Fixture(2);
            f.Ctx.Give(f.P1, 5);

            Assert.Throws<InvalidOperationException>(() => f.Propose("p1", "p2", TradeSide.OfSpaces(5, 5), TradeSide.Nothing));
        }

        [Fact]
        public void MoreCashThanThePlayerHas_IsRejected()
        {
            Fixture f = new Fixture(2);
            int tooMuch = f.Ctx.Rules.StartingCash + 1;

            Assert.Throws<InvalidOperationException>(() => f.Propose("p1", "p2", TradeSide.OfCash(tooMuch), TradeSide.Nothing));
            Assert.Throws<InvalidOperationException>(() => f.Propose("p1", "p2", TradeSide.Nothing, TradeSide.OfCash(tooMuch)));
        }

        [Fact]
        public void TheWholeCashBalance_CanBeTraded()
        {
            Fixture f = new Fixture(2);

            TradeOffer offer = f.Propose("p1", "p2", TradeSide.OfCash(f.Ctx.Rules.StartingCash), TradeSide.Nothing);
            f.Service.Accept(offer.Id, "p2");

            Assert.Equal(0, f.P1.Cash);
        }

        [Fact]
        public void NegativeCash_IsRejected()
        {
            Fixture f = new Fixture(2);

            // A negative amount would let a player take money from the other side.
            Assert.Throws<InvalidOperationException>(() => f.Propose("p1", "p2", TradeSide.OfCash(-50), TradeSide.Nothing));
        }

        [Fact]
        public void PlayerWithNegativeBalance_CannotOfferCash()
        {
            Fixture f = new Fixture(2);
            f.P1.Cash = -10;

            Assert.Throws<InvalidOperationException>(() => f.Propose("p1", "p2", TradeSide.OfCash(1), TradeSide.Nothing));
        }

        [Fact]
        public void MoreJailCardsThanThePlayerHas_IsRejected()
        {
            Fixture f = new Fixture(2);
            f.P1.GetOutOfJailCards = 1;

            Assert.Throws<InvalidOperationException>(() => f.Propose("p1", "p2", TradeSide.OfJailCards(2), TradeSide.Nothing));
            Assert.Throws<InvalidOperationException>(() => f.Propose("p1", "p2", TradeSide.Nothing, TradeSide.OfJailCards(1)));
            Assert.Throws<InvalidOperationException>(() => f.Propose("p1", "p2", TradeSide.OfJailCards(-1), TradeSide.Nothing));
        }

        [Fact]
        public void EmptyTrade_IsRejected()
        {
            Fixture f = new Fixture(2);

            Assert.Throws<InvalidOperationException>(() => f.Propose("p1", "p2", TradeSide.Nothing, TradeSide.Nothing));
        }

        [Fact]
        public void TradingWithYourselfOrAStranger_IsRejected()
        {
            Fixture f = new Fixture(2);

            Assert.Throws<InvalidOperationException>(() => f.Propose("p1", "p1", TradeSide.OfCash(1), TradeSide.Nothing));
            Assert.Throws<InvalidOperationException>(() => f.Propose("p1", "nobody", TradeSide.OfCash(1), TradeSide.Nothing));
            Assert.Throws<InvalidOperationException>(() => f.Propose("nobody", "p1", TradeSide.OfCash(1), TradeSide.Nothing));
        }

        [Fact]
        public void PlayersWhoLost_CannotTrade()
        {
            Fixture f = new Fixture(3);
            f.Ctx.Engine.DeclareBankruptcy("p3");

            Assert.Throws<InvalidOperationException>(() => f.Propose("p1", "p3", TradeSide.OfCash(1), TradeSide.Nothing));
            Assert.Throws<InvalidOperationException>(() => f.Propose("p3", "p1", TradeSide.OfCash(1), TradeSide.Nothing));
        }

        // ================= buildings =================

        [Fact]
        public void PropertyWithABuilding_CannotBeTraded()
        {
            Fixture f = new Fixture(2);
            f.Ctx.Give(f.P1, 1, 3, 4);
            f.Ctx.State.SetBuildingLevel(1, 1);

            InvalidOperationException ex = Assert.Throws<InvalidOperationException>(() =>
                f.Propose("p1", "p2", TradeSide.OfSpaces(1), TradeSide.Nothing));

            Assert.Contains("1", ex.Message);
        }

        [Fact]
        public void PropertyFromACountryWithABuilding_CannotBeTradedEither()
        {
            Fixture f = new Fixture(2);
            f.Ctx.Give(f.P1, 1, 3, 4);
            f.Ctx.State.SetBuildingLevel(1, 1);

            Assert.Throws<InvalidOperationException>(() => f.Propose("p1", "p2", TradeSide.OfSpaces(3), TradeSide.Nothing));
            Assert.Throws<InvalidOperationException>(() => f.Propose("p1", "p2", TradeSide.OfSpaces(4), TradeSide.Nothing));
        }

        [Fact]
        public void BuildingsInOneCountry_DoNotBlockOtherCountriesOrRailroads()
        {
            Fixture f = new Fixture(2);
            f.Ctx.Give(f.P1, 1, 3, 4, 6, 5);
            f.Ctx.State.SetBuildingLevel(1, 1);

            TradeOffer offer = f.Propose("p1", "p2", TradeSide.OfSpaces(6, 5), TradeSide.Nothing);
            f.Service.Accept(offer.Id, "p2");

            Assert.Equal(new int[] { 5, 6 }, f.P2.OwnedSpaces.OrderBy(i => i).ToArray());
        }

        [Fact]
        public void BuildingAppearingAfterTheProposal_VoidsTheOffer()
        {
            Fixture f = new Fixture(2);
            f.Ctx.Give(f.P1, 1, 3, 4);
            TradeOffer offer = f.Propose("p1", "p2", TradeSide.OfSpaces(3), TradeSide.OfCash(50));
            f.Ctx.Engine.Build(1);

            IReadOnlyList<GameEvent> events = f.Service.Accept(offer.Id, "p2");

            TradeCancelled cancelled = events.OfType<TradeCancelled>().Single();
            Assert.Equal(TradeCancelReason.NoLongerValid, cancelled.Reason);
            Assert.Equal(TradeStatus.Cancelled, offer.Status);
            Assert.Equal(3, f.P1.OwnedSpaces.Count);
            Assert.Empty(f.P2.OwnedSpaces);
        }

        // ================= validation again when accepting =================

        [Fact]
        public void PropertySoldAfterTheProposal_VoidsTheOffer_AndNothingMoves()
        {
            Fixture f = new Fixture(2);
            f.Ctx.Give(f.P1, 5);
            TradeOffer offer = f.Propose("p1", "p2", TradeSide.OfSpaces(5), TradeSide.OfCash(100));
            f.Ctx.Engine.SellProperty(5);
            int p1Cash = f.P1.Cash;

            IReadOnlyList<GameEvent> events = f.Service.Accept(offer.Id, "p2");

            TradeCancelled cancelled = events.OfType<TradeCancelled>().Single();
            Assert.Equal(TradeCancelReason.NoLongerValid, cancelled.Reason);
            Assert.False(string.IsNullOrEmpty(cancelled.Details));
            Assert.Empty(events.OfType<TradeAccepted>());
            Assert.Equal(TradeStatus.Cancelled, offer.Status);
            AssertUntouched(f, p1Cash, f.Ctx.Rules.StartingCash, new int[0], new int[0]);
        }

        [Fact]
        public void PropertyTradedAwayInAnotherDeal_VoidsTheOlderOffer()
        {
            Fixture f = new Fixture(3);
            f.Ctx.Give(f.P1, 5);
            TradeOffer toP2 = f.Propose("p1", "p2", TradeSide.OfSpaces(5), TradeSide.Nothing);
            TradeOffer toP3 = f.Propose("p1", "p3", TradeSide.OfSpaces(5), TradeSide.Nothing);

            f.Service.Accept(toP3.Id, "p3");
            IReadOnlyList<GameEvent> events = f.Service.Accept(toP2.Id, "p2");

            Assert.Single(events.OfType<TradeCancelled>());
            Assert.Equal(new int[] { 5 }, f.P3.OwnedSpaces.ToArray());
            Assert.Empty(f.P2.OwnedSpaces);
        }

        [Fact]
        public void CashSpentAfterTheProposal_VoidsTheOffer()
        {
            Fixture f = new Fixture(2);
            TradeOffer offer = f.Propose("p1", "p2", TradeSide.OfCash(f.Ctx.Rules.StartingCash), TradeSide.Nothing);
            f.P1.Cash = f.P1.Cash - 1;
            int p1Cash = f.P1.Cash;

            IReadOnlyList<GameEvent> events = f.Service.Accept(offer.Id, "p2");

            Assert.Single(events.OfType<TradeCancelled>());
            Assert.Equal(p1Cash, f.P1.Cash);
            Assert.Equal(f.Ctx.Rules.StartingCash, f.P2.Cash);
        }

        [Fact]
        public void TargetWhoCannotPayAnymore_VoidsTheOffer()
        {
            Fixture f = new Fixture(2);
            f.Ctx.Give(f.P1, 5);
            TradeOffer offer = f.Propose("p1", "p2", TradeSide.OfSpaces(5), TradeSide.OfCash(f.Ctx.Rules.StartingCash));
            f.P2.Cash = 0;

            IReadOnlyList<GameEvent> events = f.Service.Accept(offer.Id, "p2");

            Assert.Single(events.OfType<TradeCancelled>());
            Assert.Equal(new int[] { 5 }, f.P1.OwnedSpaces.ToArray());
            Assert.Empty(f.P2.OwnedSpaces);
        }

        [Fact]
        public void PlayerWhoLostAfterTheProposal_VoidsTheOffer()
        {
            Fixture f = new Fixture(3);
            TradeOffer offer = f.Propose("p1", "p3", TradeSide.OfCash(10), TradeSide.Nothing);
            f.Ctx.Engine.DeclareBankruptcy("p3");

            // p3 is out of the game: the offer cannot be accepted any more.
            IReadOnlyList<GameEvent> events = f.Service.Accept(offer.Id, "p3");

            Assert.Single(events.OfType<TradeCancelled>());
            Assert.Equal(f.Ctx.Rules.StartingCash, f.P1.Cash);
        }

        // ================= atomicity =================

        [Fact]
        public void WhenOneHalfIsInvalid_NothingMoves()
        {
            Fixture f = new Fixture(2);
            f.Ctx.Give(f.P1, 5);
            f.P1.GetOutOfJailCards = 1;
            int cash = f.Ctx.Rules.StartingCash;

            // The proposer's half is fine, the target's half asks for a property nobody owns.
            Assert.Throws<InvalidOperationException>(() => f.Propose("p1", "p2",
                new TradeSide(100, new int[] { 5 }, 1),
                TradeSide.OfSpaces(15)));

            AssertUntouched(f, cash, cash, new int[] { 5 }, new int[0]);
            Assert.Equal(1, f.P1.GetOutOfJailCards);
            Assert.Equal(0, f.P2.GetOutOfJailCards);
        }

        [Fact]
        public void IfExecutionFailsHalfway_BothPlayersAreRestored()
        {
            Fixture f = new Fixture(2);
            // Deliberately corrupted state: both players "own" railroad 5. Validation looks at the first
            // owner (p1), so the offer passes, but handing the space over fails inside the execution.
            f.P1.AddOwnedSpace(5);
            f.P2.AddOwnedSpace(5);
            f.P1.AddOwnedSpace(15);
            f.P1.GetOutOfJailCards = 1;
            int cash = f.Ctx.Rules.StartingCash;
            TradeOffer offer = f.Propose("p1", "p2", new TradeSide(100, new int[] { 15, 5 }, 1), TradeSide.Nothing);

            Assert.Throws<InvalidOperationException>(() => f.Service.Accept(offer.Id, "p2"));

            Assert.Equal(cash, f.P1.Cash);
            Assert.Equal(cash, f.P2.Cash);
            Assert.Equal(new int[] { 5, 15 }, f.P1.OwnedSpaces.OrderBy(i => i).ToArray());
            Assert.Equal(new int[] { 5 }, f.P2.OwnedSpaces.ToArray());
            Assert.Equal(1, f.P1.GetOutOfJailCards);
            Assert.Equal(0, f.P2.GetOutOfJailCards);
            Assert.Equal(TradeStatus.Proposed, offer.Status);
        }

        // ================= effect on rent and building =================

        [Fact]
        public void CompletingACountryByTrade_AllowsBuilding()
        {
            Fixture f = new Fixture(2);
            f.Ctx.Give(f.P1, 1, 3);
            f.Ctx.Give(f.P2, 4);
            Assert.Throws<InvalidOperationException>(() => f.Ctx.Engine.Build(1));

            TradeOffer offer = f.Propose("p1", "p2", TradeSide.OfCash(30), TradeSide.OfSpaces(4));
            f.Service.Accept(offer.Id, "p2");
            f.Ctx.Engine.Build(1);

            Assert.Equal(1, f.Ctx.State.GetBuildingLevel(1));
        }

        [Fact]
        public void GivingAwayAPropertyOfACountry_TakesAwayTheRightToBuild()
        {
            Fixture f = new Fixture(2);
            f.Ctx.Give(f.P1, 1, 3, 4);

            TradeOffer offer = f.Propose("p1", "p2", TradeSide.OfSpaces(4), TradeSide.OfCash(10));
            f.Service.Accept(offer.Id, "p2");

            Assert.Throws<InvalidOperationException>(() => f.Ctx.Engine.Build(1));
        }

        [Fact]
        public void TradeChangesTheRent_ForPropertiesAndRailroads()
        {
            Fixture f = new Fixture(2);
            f.Ctx.Give(f.P1, 1, 3, 5);
            f.Ctx.Give(f.P2, 4, 15);
            RentCalculator rent = new RentCalculator(f.Ctx.State, f.Ctx.Rules);
            int propertyBefore = rent.Calculate(1);
            int railroadBefore = rent.Calculate(5);

            TradeOffer offer = f.Propose("p1", "p2", TradeSide.Nothing, new TradeSide(0, new int[] { 4, 15 }, 0));
            f.Service.Accept(offer.Id, "p2");

            Assert.True(rent.Calculate(1) > propertyBefore, "A full country should raise the rent.");
            Assert.True(rent.Calculate(5) > railroadBefore, "Two railroads should raise the rent.");
            Assert.Equal(f.P1, f.Ctx.State.FindOwner(4));
        }

        [Fact]
        public void JailCards_MoveBetweenPlayers_AndTheDeckIsNotInvolved()
        {
            Fixture f = new Fixture(2);
            f.P1.GetOutOfJailCards = 2;

            TradeOffer offer = f.Propose("p1", "p2", TradeSide.OfJailCards(1), TradeSide.OfCash(40));
            f.Service.Accept(offer.Id, "p2");

            Assert.Equal(1, f.P1.GetOutOfJailCards);
            Assert.Equal(1, f.P2.GetOutOfJailCards);
            Assert.Equal(f.Ctx.Rules.StartingCash + 40, f.P1.Cash);
        }
    }
}
