using System;
using System.Collections.Generic;
using System.Linq;
using Monopoly.Core;
using Monopoly.Core.Cards;
using Monopoly.Core.Config;
using Monopoly.Core.Economy;
using Monopoly.Core.Events;
using Monopoly.Core.Spaces;
using Monopoly.Core.Turns;
using Monopoly.Tests.Helpers;
using Xunit;

namespace Monopoly.Tests
{
    /// <summary>
    /// Chance spaces on the board: 2, 17, 22, 34. The helper LandOnChance() puts the current player on space 17.
    /// Other indices used: railroad 25, last property 39, GoToJail 30, Start 0.
    /// </summary>
    public class CardEffectTests
    {
        private static int PriceOf(CardTestContext ctx, int index)
        {
            return ((OwnableSpace)ctx.State.Board[index]).Price;
        }

        // ================= Reward =================

        [Fact]
        public void Reward_PaysTheAmountFromTheBank()
        {
            CardTestContext ctx = CardTestContext.Create(2, CardTestContext.Json(CardTestContext.RewardCard("prize", 100)));

            IReadOnlyList<GameEvent> events = ctx.LandOnChance();

            CardDrawn drawn = events.OfType<CardDrawn>().Single();
            Assert.Equal("prize", drawn.CardId);
            Assert.Equal("p1", drawn.PlayerId);
            Assert.Equal(100, events.OfType<CardCashReceived>().Single().Amount);
            Assert.Equal(ctx.Rules.StartingCash + 100, ctx.P1.Cash);
            Assert.Equal(TurnPhase.AwaitingEndTurn, ctx.Engine.Phase);
        }

        [Fact]
        public void Reward_OnADoubleStillGrantsTheExtraRoll()
        {
            CardTestContext ctx = CardTestContext.Create(2, CardTestContext.Json(CardTestContext.RewardCard("prize", 100)));
            ctx.P1.Position = 11;
            ctx.Dice.Enqueue(3, 3);

            IReadOnlyList<GameEvent> events = ctx.Engine.Roll();

            Assert.Equal(17, ctx.P1.Position);
            Assert.Single(events.OfType<CardCashReceived>());
            Assert.Single(events.OfType<ExtraRollGranted>());
            Assert.Equal(TurnPhase.AwaitingRoll, ctx.Engine.Phase);
        }

        // ================= Penalty =================

        [Fact]
        public void Penalty_TakesTheAmountAndMayLeaveANegativeBalance()
        {
            CardTestContext ctx = CardTestContext.Create(2, CardTestContext.Json(CardTestContext.PenaltyCard("fine", 50)));
            ctx.P1.Cash = 10;

            IReadOnlyList<GameEvent> events = ctx.LandOnChance();

            Assert.Equal(50, events.OfType<CardCashPaid>().Single().Amount);
            Assert.Equal(-40, ctx.P1.Cash);
            Assert.Equal(TurnPhase.AwaitingEndTurn, ctx.Engine.Phase);
            Assert.False(ctx.P1.IsBankrupt);
        }

        [Fact]
        public void PenaltyDebt_IsSettledByTheAutomaticSaleAtTheEndOfTheTurn()
        {
            CardTestContext ctx = CardTestContext.Create(2, CardTestContext.Json(CardTestContext.PenaltyCard("fine", 50)));
            ctx.Give(ctx.P1, 5);
            ctx.P1.Cash = 10;
            ctx.LandOnChance();
            int refund = SaleCalculator.Refund(PriceOf(ctx, 5), ctx.Rules.SellRefundPercent);
            Assert.True(refund >= 40, "This scenario needs the railroad to cover the debt.");

            IReadOnlyList<GameEvent> events = ctx.Engine.EndTurn();

            Assert.Equal(5, events.OfType<PropertySold>().Single().SpaceIndex);
            Assert.Equal(-40 + refund, ctx.P1.Cash);
            Assert.False(ctx.P1.IsBankrupt);
        }

        [Fact]
        public void PenaltyDebtWithNothingToSell_MeansLosing()
        {
            CardTestContext ctx = CardTestContext.Create(2, CardTestContext.Json(CardTestContext.PenaltyCard("fine", 50)));
            ctx.P1.Cash = 10;
            ctx.LandOnChance();

            ctx.Engine.EndTurn();

            Assert.True(ctx.P1.IsBankrupt);
        }

        // ================= PayOtherPlayers =================

        [Fact]
        public void PayOtherPlayers_PaysEachOtherPlayer()
        {
            CardTestContext ctx = CardTestContext.Create(3, CardTestContext.Json(CardTestContext.PayPlayersCard("pay", 20)));

            IReadOnlyList<GameEvent> events = ctx.LandOnChance();

            CardPaidToPlayers paid = events.OfType<CardPaidToPlayers>().Single();
            Assert.Equal(20, paid.AmountPerPlayer);
            Assert.Equal(new string[] { "p2", "p3" }, paid.RecipientIds.ToArray());
            Assert.Equal(ctx.Rules.StartingCash - 40, ctx.P1.Cash);
            Assert.Equal(ctx.Rules.StartingCash + 20, ctx.P2.Cash);
            Assert.Equal(ctx.Rules.StartingCash + 20, ctx.P3.Cash);
        }

        [Fact]
        public void PayOtherPlayers_SkipsPlayersWhoLost()
        {
            CardTestContext ctx = CardTestContext.Create(3, CardTestContext.Json(CardTestContext.PayPlayersCard("pay", 20)));
            ctx.Engine.DeclareBankruptcy("p3");

            IReadOnlyList<GameEvent> events = ctx.LandOnChance();

            Assert.Equal(new string[] { "p2" }, events.OfType<CardPaidToPlayers>().Single().RecipientIds.ToArray());
            Assert.Equal(ctx.Rules.StartingCash - 20, ctx.P1.Cash);
            Assert.Equal(0, ctx.P3.Cash);
        }

        [Fact]
        public void PayOtherPlayers_MayLeaveANegativeBalance_AndRecipientsStillGetTheFullAmount()
        {
            CardTestContext ctx = CardTestContext.Create(3, CardTestContext.Json(CardTestContext.PayPlayersCard("pay", 20)));
            ctx.P1.Cash = 5;

            ctx.LandOnChance();

            Assert.Equal(-35, ctx.P1.Cash);
            Assert.Equal(ctx.Rules.StartingCash + 20, ctx.P2.Cash);
            Assert.Equal(ctx.Rules.StartingCash + 20, ctx.P3.Cash);
            Assert.Equal(TurnPhase.AwaitingEndTurn, ctx.Engine.Phase);
        }

        // ================= MoveToSpace =================

        [Fact]
        public void MoveToSpace_MovesForwardAndResolvesTheLanding()
        {
            CardTestContext ctx = CardTestContext.Create(2, CardTestContext.Json(CardTestContext.MoveCard("m", 25)));

            IReadOnlyList<GameEvent> events = ctx.LandOnChance();

            List<PlayerMoved> moves = events.OfType<PlayerMoved>().ToList();
            Assert.Equal(2, moves.Count);
            Assert.Equal(14, moves[0].FromIndex);
            Assert.Equal(17, moves[0].ToIndex);
            Assert.Equal(17, moves[1].FromIndex);
            Assert.Equal(25, moves[1].ToIndex);
            Assert.Equal(8, moves[1].Steps);
            Assert.Equal(25, ctx.P1.Position);
            Assert.Empty(events.OfType<PassedStart>());

            // The railroad is free, so it is offered like after a normal roll.
            Assert.Equal(25, ctx.Engine.PendingPurchaseSpaceIndex);
            Assert.Single(events.OfType<PurchaseOffered>());
        }

        [Fact]
        public void MoveToSpace_PassingStartPaysTheBonus()
        {
            CardTestContext ctx = CardTestContext.Create(2, CardTestContext.Json(CardTestContext.MoveCard("m", 0)));

            IReadOnlyList<GameEvent> events = ctx.LandOnChance();

            PlayerMoved move = events.OfType<PlayerMoved>().Last();
            Assert.Equal(17, move.FromIndex);
            Assert.Equal(0, move.ToIndex);
            Assert.Equal(23, move.Steps);
            PassedStart passed = events.OfType<PassedStart>().Single();
            Assert.True(passed.LandedExactly);
            Assert.Equal(ctx.Rules.StartBonus, passed.Amount);
            Assert.Equal(ctx.Rules.StartingCash + ctx.Rules.StartBonus, ctx.P1.Cash);
            Assert.Equal(0, ctx.P1.Position);
        }

        [Fact]
        public void MoveToSpace_ToAnOwnedSpace_ChargesRent()
        {
            CardTestContext ctx = CardTestContext.Create(2, CardTestContext.Json(CardTestContext.MoveCard("m", 25)));
            ctx.Give(ctx.P2, 25);

            IReadOnlyList<GameEvent> events = ctx.LandOnChance();

            RentPaid paid = events.OfType<RentPaid>().Single();
            Assert.Equal(ctx.Rules.RailroadRents[0], paid.Amount);
            Assert.Equal("p2", paid.OwnerId);
            Assert.Equal(ctx.Rules.StartingCash - paid.Amount, ctx.P1.Cash);
            Assert.Empty(events.OfType<PurchaseOffered>());
        }

        [Fact]
        public void MoveToSpace_ToTheGoToJailSpace_SendsThePlayerToJail_AndACardStillWorksThatTurn()
        {
            CardTestContext ctx = CardTestContext.Create(2, CardTestContext.Json(CardTestContext.MoveCard("m", 30)));
            ctx.P1.GetOutOfJailCards = 1;

            IReadOnlyList<GameEvent> events = ctx.LandOnChance();

            SentToJail sent = events.OfType<SentToJail>().Single();
            Assert.Equal(JailReason.LandedOnGoToJail, sent.Reason);
            Assert.Equal(30, sent.FromIndex);
            Assert.True(ctx.P1.IsInJail);
            Assert.Equal(10, ctx.P1.Position);
            Assert.Equal(ctx.Rules.JailTurnsFromGoToJailSpace, ctx.P1.JailTurnsRemaining);

            ctx.Engine.UseGetOutOfJailCard();

            Assert.False(ctx.P1.IsInJail);
        }

        [Fact]
        public void MoveToSpace_ToJailOnADouble_EndsTheTurn()
        {
            CardTestContext ctx = CardTestContext.Create(2, CardTestContext.Json(CardTestContext.MoveCard("m", 30)));
            ctx.P1.Position = 11;
            ctx.Dice.Enqueue(3, 3);

            IReadOnlyList<GameEvent> events = ctx.Engine.Roll();

            Assert.True(ctx.P1.IsInJail);
            Assert.Empty(events.OfType<ExtraRollGranted>());
            Assert.Equal(TurnPhase.AwaitingEndTurn, ctx.Engine.Phase);
        }

        [Fact]
        public void MoveToSpace_ToTheLastProperty_OffersIt()
        {
            CardTestContext ctx = CardTestContext.Create(2, CardTestContext.Json(CardTestContext.MoveCard("m", 39)));

            IReadOnlyList<GameEvent> events = ctx.LandOnChance();

            Assert.Equal(39, ctx.P1.Position);
            Assert.Equal(39, events.OfType<PurchaseOffered>().Single().SpaceIndex);
        }

        // ================= GetOutOfJailFree =================

        [Fact]
        public void JailCard_IsKeptByThePlayerAndLeavesTheDeck()
        {
            CardTestContext ctx = CardTestContext.Create(2, CardTestContext.Json(
                CardTestContext.JailCard("J"), CardTestContext.RewardCard("A", 10)));

            IReadOnlyList<GameEvent> events = ctx.LandOnChance();

            Assert.Equal("J", events.OfType<CardDrawn>().Single().CardId);
            Assert.Equal(1, events.OfType<JailCardReceived>().Single().CardsHeld);
            Assert.Equal(1, ctx.P1.GetOutOfJailCards);
            Assert.Equal(new string[] { "J" }, ctx.Deck.HeldCards.Select(c => c.Id).ToArray());
            Assert.Equal(new string[] { "A" }, ctx.PileIds());
        }

        [Fact]
        public void JailCard_UsedInTheTurnOfEnteringJail_FreesThePlayerAndGoesToTheBottom()
        {
            CardTestContext ctx = CardTestContext.Create(2, CardTestContext.Json(
                CardTestContext.JailCard("J"), CardTestContext.RewardCard("A", 10)));
            ctx.LandOnChance();
            ctx.Engine.EndTurn();
            ctx.Dice.Enqueue(1, 2);
            ctx.Engine.Roll();
            ctx.Engine.EndTurn();

            ctx.P1.Position = 27;
            ctx.Dice.Enqueue(1, 2);
            ctx.Engine.Roll();
            Assert.True(ctx.P1.IsInJail);

            IReadOnlyList<GameEvent> events = ctx.Engine.UseGetOutOfJailCard();

            Assert.Equal(JailReleaseReason.Card, events.OfType<ReleasedFromJail>().Single().Reason);
            Assert.False(ctx.P1.IsInJail);
            Assert.Equal(0, ctx.P1.GetOutOfJailCards);
            Assert.Empty(ctx.Deck.HeldCards);
            Assert.Equal(new string[] { "A", "J" }, ctx.PileIds());
        }

        [Fact]
        public void JailCard_CannotBeUsedInALaterTurn_AndStaysWithThePlayer()
        {
            CardTestContext ctx = CardTestContext.Create(2, CardTestContext.Json(
                CardTestContext.JailCard("J"), CardTestContext.RewardCard("A", 10)));
            ctx.LandOnChance();
            ctx.Engine.EndTurn();
            ctx.Dice.Enqueue(1, 2);
            ctx.Engine.Roll();
            ctx.Engine.EndTurn();
            ctx.P1.Position = 27;
            ctx.Dice.Enqueue(1, 2);
            ctx.Engine.Roll();
            Assert.True(ctx.P1.IsInJail);
            ctx.Engine.EndTurn();
            ctx.Dice.Enqueue(1, 2);
            ctx.Engine.Roll();
            ctx.Engine.EndTurn();

            Assert.Throws<InvalidOperationException>(() => ctx.Engine.UseGetOutOfJailCard());
            Assert.Equal(1, ctx.P1.GetOutOfJailCards);
            Assert.Single(ctx.Deck.HeldCards);
        }

        [Fact]
        public void JailCard_OfAPlayerWhoLoses_ReturnsToTheDeck()
        {
            CardTestContext ctx = CardTestContext.Create(3, CardTestContext.Json(
                CardTestContext.JailCard("J"), CardTestContext.RewardCard("A", 10)));
            ctx.LandOnChance();

            ctx.Engine.DeclareBankruptcy("p1");

            Assert.Equal(0, ctx.P1.GetOutOfJailCards);
            Assert.Empty(ctx.Deck.HeldCards);
            Assert.Equal(new string[] { "A", "J" }, ctx.PileIds());
        }

        [Fact]
        public void JailCard_NotFromTheDeck_CanStillBeUsed()
        {
            // Cards given another way (e.g. through a trade) are just a count on the player.
            CardTestContext ctx = CardTestContext.Create(2, CardTestContext.Json(CardTestContext.RewardCard("A", 10)));
            ctx.P1.GetOutOfJailCards = 1;
            ctx.P1.Position = 27;
            ctx.Dice.Enqueue(1, 2);
            ctx.Engine.Roll();

            ctx.Engine.UseGetOutOfJailCard();

            Assert.False(ctx.P1.IsInJail);
            Assert.Equal(new string[] { "A" }, ctx.PileIds());
        }

        // ================= the deck in play =================

        [Fact]
        public void DrawnCards_GoToTheBottomAfterUse()
        {
            CardTestContext ctx = CardTestContext.Create(2, CardTestContext.Json(
                CardTestContext.RewardCard("A", 1),
                CardTestContext.RewardCard("B", 2),
                CardTestContext.RewardCard("C", 3)));

            ctx.LandOnChance();
            Assert.Equal(ctx.Rules.StartingCash + 1, ctx.P1.Cash);
            Assert.Equal(new string[] { "B", "C", "A" }, ctx.PileIds());
            ctx.Engine.EndTurn();

            ctx.LandOnChance();
            Assert.Equal(ctx.Rules.StartingCash + 2, ctx.P2.Cash);
            Assert.Equal(new string[] { "C", "A", "B" }, ctx.PileIds());
        }

        [Fact]
        public void WhenEveryCardIsHeld_LandingOnChanceDoesNothing()
        {
            CardTestContext ctx = CardTestContext.Create(2, CardTestContext.Json(CardTestContext.JailCard("J")));
            ctx.LandOnChance();
            ctx.Engine.EndTurn();

            IReadOnlyList<GameEvent> events = ctx.LandOnChance();

            Assert.Empty(events.OfType<CardDrawn>());
            Assert.Equal(ctx.Rules.StartingCash, ctx.P2.Cash);
        }

        [Fact]
        public void EngineWithoutADeck_IgnoresChanceSpaces()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.P1.Position = 14;

            IReadOnlyList<GameEvent> events = ctx.Roll(1, 2);

            Assert.Equal(17, ctx.P1.Position);
            Assert.Empty(events.OfType<CardDrawn>());
            Assert.Null(ctx.Engine.Deck);
            Assert.Equal(ctx.Rules.StartingCash, ctx.P1.Cash);
        }

        [Fact]
        public void EngineWithADeck_ExposesIt()
        {
            CardTestContext ctx = CardTestContext.Create(2, CardTestContext.Json(CardTestContext.RewardCard("A", 1)));

            Assert.Same(ctx.Deck, ctx.Engine.Deck);
        }

        // ================= setup validation =================

        [Fact]
        public void EmptyDeck_IsRejected()
        {
            Assert.Throws<CardSetupException>(() => CardTestContext.Create(2, CardTestContext.Json()));
        }

        [Fact]
        public void DuplicateCardIds_AreRejected()
        {
            CardSetupException ex = Assert.Throws<CardSetupException>(() => CardTestContext.Create(2, CardTestContext.Json(
                CardTestContext.RewardCard("same", 1), CardTestContext.RewardCard("same", 2))));

            Assert.Contains("same", ex.Message);
        }

        [Theory]
        [InlineData(17)]
        [InlineData(2)]
        [InlineData(99)]
        [InlineData(-1)]
        public void MoveTargetOnAChanceSpaceOrOutsideTheBoard_IsRejected(int target)
        {
            Assert.Throws<CardSetupException>(() => CardTestContext.Create(2, CardTestContext.Json(CardTestContext.MoveCard("m", target))));
        }
    }
}
