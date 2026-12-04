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
    public class TurnEngineJailTests
    {
        // ---------- three doubles ----------

        [Fact]
        public void ThreeDoublesInRow_SendPlayerToJailForThreeTurns()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);

            ctx.Roll(1, 1);
            ctx.Roll(2, 2);
            IReadOnlyList<GameEvent> third = ctx.Roll(3, 3);

            Assert.True(ctx.P1.IsInJail);
            Assert.Equal(10, ctx.P1.Position);
            Assert.Equal(3, ctx.P1.JailTurnsRemaining);
            Assert.Equal(ctx.Rules.JailTurnsFromTripleDouble, ctx.P1.JailTurnsRemaining);

            SentToJail sent = third.OfType<SentToJail>().Single();
            Assert.Equal(JailReason.TooManyDoubles, sent.Reason);
            Assert.Equal(6, sent.FromIndex);
            Assert.Equal(10, sent.JailIndex);
            Assert.Equal(3, sent.TurnsToServe);

            // No movement on the third double, and the turn is over.
            Assert.Empty(third.OfType<PlayerMoved>());
            Assert.Empty(third.OfType<ExtraRollGranted>());
            Assert.Equal(TurnPhase.AwaitingEndTurn, ctx.Engine.Phase);
        }

        [Fact]
        public void ThreeDoublesInRow_PlayerSitsThreeTurnsThenIsFree()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Roll(1, 1);
            ctx.Roll(2, 2);
            ctx.Roll(3, 3);
            ctx.Engine.EndTurn();

            int[] expectedRemaining = new int[] { 2, 1, 0 };
            for (int turn = 0; turn < expectedRemaining.Length; turn++)
            {
                ctx.PlayFillerTurn(); // other player

                Assert.Same(ctx.P1, ctx.Engine.CurrentPlayer);
                IReadOnlyList<GameEvent> events = ctx.Roll(1, 2);

                Assert.Equal(10, ctx.P1.Position);
                Assert.Empty(events.OfType<PlayerMoved>());
                Assert.Equal(expectedRemaining[turn], events.OfType<JailTurnServed>().Single().TurnsRemaining);

                bool lastTurn = turn == expectedRemaining.Length - 1;
                Assert.Equal(lastTurn, !ctx.P1.IsInJail);
                if (lastTurn)
                {
                    Assert.Equal(JailReleaseReason.ServedSentence, events.OfType<ReleasedFromJail>().Single().Reason);
                }
                ctx.Engine.EndTurn();
            }

            // The turn after the sentence the player moves normally.
            ctx.PlayFillerTurn();
            ctx.Roll(1, 2);
            Assert.Equal(13, ctx.P1.Position);
            Assert.Equal(ctx.Rules.StartingCash, ctx.P1.Cash);
        }

        // ---------- Go To Jail space ----------

        [Fact]
        public void LandingOnGoToJailSpace_SendsPlayerToJailForTwoTurns()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.P1.Position = 27;

            IReadOnlyList<GameEvent> events = ctx.Roll(1, 2);

            Assert.True(ctx.P1.IsInJail);
            Assert.Equal(10, ctx.P1.Position);
            Assert.Equal(2, ctx.P1.JailTurnsRemaining);
            Assert.Equal(ctx.Rules.JailTurnsFromGoToJailSpace, ctx.P1.JailTurnsRemaining);

            PlayerMoved moved = events.OfType<PlayerMoved>().Single();
            Assert.Equal(30, moved.ToIndex);
            SentToJail sent = events.OfType<SentToJail>().Single();
            Assert.Equal(JailReason.LandedOnGoToJail, sent.Reason);
            Assert.Equal(30, sent.FromIndex);
            Assert.Equal(10, sent.JailIndex);

            // Being teleported backwards is not "passing Start".
            Assert.Empty(events.OfType<PassedStart>());
            Assert.Equal(ctx.Rules.StartingCash, ctx.P1.Cash);
            Assert.Equal(TurnPhase.AwaitingEndTurn, ctx.Engine.Phase);
        }

        [Fact]
        public void LandingOnGoToJailSpaceWithDouble_StillEndsTheTurn()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.P1.Position = 26;

            IReadOnlyList<GameEvent> events = ctx.Roll(2, 2);

            Assert.True(ctx.P1.IsInJail);
            Assert.Empty(events.OfType<ExtraRollGranted>());
            Assert.Equal(TurnPhase.AwaitingEndTurn, ctx.Engine.Phase);
        }

        [Fact]
        public void LandingOnJailSpace_DoesNothing()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.P1.Position = 6;

            IReadOnlyList<GameEvent> events = ctx.Roll(1, 3);

            Assert.Equal(10, ctx.P1.Position);
            Assert.False(ctx.P1.IsInJail);
            Assert.Empty(events.OfType<SentToJail>());
            Assert.Equal(ctx.Rules.StartingCash, ctx.P1.Cash);
        }

        [Fact]
        public void SentenceFromGoToJailSpace_IsServedInTwoTurns()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.P1.Position = 27;
            ctx.Roll(1, 2);
            ctx.Engine.EndTurn();

            ctx.PlayFillerTurn();
            ctx.Roll(1, 2);
            Assert.True(ctx.P1.IsInJail);
            Assert.Equal(1, ctx.P1.JailTurnsRemaining);
            ctx.Engine.EndTurn();

            ctx.PlayFillerTurn();
            ctx.Roll(1, 2);
            Assert.False(ctx.P1.IsInJail);
        }

        // ---------- exit: card ----------

        [Fact]
        public void Card_FreesPlayerInTheTurnTheyWereJailed()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.P1.Position = 27;
            ctx.P1.GetOutOfJailCards = 1;
            ctx.Roll(1, 2);
            Assert.True(ctx.P1.IsInJail);

            IReadOnlyList<GameEvent> events = ctx.Engine.UseGetOutOfJailCard();

            Assert.False(ctx.P1.IsInJail);
            Assert.Equal(0, ctx.P1.JailTurnsRemaining);
            Assert.Equal(0, ctx.P1.GetOutOfJailCards);
            Assert.Equal(10, ctx.P1.Position);
            Assert.Equal(0, events.OfType<JailCardUsed>().Single().CardsLeft);
            Assert.Equal(JailReleaseReason.Card, events.OfType<ReleasedFromJail>().Single().Reason);

            // The turn is over: no more rolling, but ending the turn works and the next turn is normal.
            Assert.Equal(TurnPhase.AwaitingEndTurn, ctx.Engine.Phase);
            Assert.Throws<InvalidOperationException>(() => ctx.Engine.Roll());
            ctx.Engine.EndTurn();
            ctx.PlayFillerTurn();
            ctx.Roll(1, 2);
            Assert.Equal(13, ctx.P1.Position);
        }

        [Fact]
        public void Card_AlsoWorksAfterThreeDoubles()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.P1.GetOutOfJailCards = 2;
            ctx.Roll(1, 1);
            ctx.Roll(2, 2);
            ctx.Roll(3, 3);

            ctx.Engine.UseGetOutOfJailCard();

            Assert.False(ctx.P1.IsInJail);
            Assert.Equal(1, ctx.P1.GetOutOfJailCards);
        }

        [Fact]
        public void Card_CannotBeUsedInALaterTurn()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.P1.Position = 27;
            ctx.P1.GetOutOfJailCards = 1;
            ctx.Roll(1, 2);
            ctx.Engine.EndTurn();
            ctx.PlayFillerTurn();

            Assert.Same(ctx.P1, ctx.Engine.CurrentPlayer);
            Assert.Throws<InvalidOperationException>(() => ctx.Engine.UseGetOutOfJailCard());
            Assert.True(ctx.P1.IsInJail);
            Assert.Equal(1, ctx.P1.GetOutOfJailCards);
        }

        [Fact]
        public void Card_CannotBeUsedWithoutHavingOne()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.P1.Position = 27;
            ctx.Roll(1, 2);

            Assert.Throws<InvalidOperationException>(() => ctx.Engine.UseGetOutOfJailCard());
            Assert.True(ctx.P1.IsInJail);
        }

        [Fact]
        public void Card_CannotBeUsedByPlayerWhoIsNotInJail()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.P1.GetOutOfJailCards = 1;
            ctx.Roll(1, 2);

            Assert.Throws<InvalidOperationException>(() => ctx.Engine.UseGetOutOfJailCard());
            Assert.Equal(1, ctx.P1.GetOutOfJailCards);
        }

        // ---------- exit: doubles ----------

        [Fact]
        public void DoubleInJail_FreesPlayerAndMovesWithoutExtraRoll()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.PutInJail(ctx.P1, 2);

            IReadOnlyList<GameEvent> events = ctx.Roll(3, 3);

            Assert.False(ctx.P1.IsInJail);
            Assert.Equal(16, ctx.P1.Position);
            Assert.Equal(JailReleaseReason.Doubles, events.OfType<ReleasedFromJail>().Single().Reason);
            Assert.Equal(6, events.OfType<PlayerMoved>().Single().Steps);
            Assert.Empty(events.OfType<ExtraRollGranted>());
            Assert.Equal(TurnPhase.AwaitingEndTurn, ctx.Engine.Phase);
        }

        // ---------- exit: waiting ----------

        [Fact]
        public void NonDoubleInJail_KeepsPlayerInPlaceAndCountsTheTurn()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.PutInJail(ctx.P1, 2);

            IReadOnlyList<GameEvent> events = ctx.Roll(1, 2);

            Assert.True(ctx.P1.IsInJail);
            Assert.Equal(10, ctx.P1.Position);
            Assert.Equal(1, ctx.P1.JailTurnsRemaining);
            Assert.Equal(1, events.OfType<JailTurnServed>().Single().TurnsRemaining);
            Assert.Empty(events.OfType<PlayerMoved>());
            Assert.Empty(events.OfType<ReleasedFromJail>());
            Assert.Equal(ctx.Rules.StartingCash, ctx.P1.Cash);
            Assert.Equal(TurnPhase.AwaitingEndTurn, ctx.Engine.Phase);
        }

        [Fact]
        public void WaitingOutTheSentence_ReleasesPlayerAfterLastTurn()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.PutInJail(ctx.P1, 2);

            ctx.Roll(1, 2);
            ctx.Engine.EndTurn();
            ctx.PlayFillerTurn();
            IReadOnlyList<GameEvent> events = ctx.Roll(1, 2);

            Assert.False(ctx.P1.IsInJail);
            Assert.Equal(10, ctx.P1.Position);
            Assert.Equal(JailReleaseReason.ServedSentence, events.OfType<ReleasedFromJail>().Single().Reason);
            Assert.Equal(ctx.Rules.StartingCash, ctx.P1.Cash);
        }

        // ---------- exit: fine ----------

        [Fact]
        public void PayingFine_FreesPlayerAndAllowsNormalRollInSameTurn()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.PutInJail(ctx.P1, 2);

            IReadOnlyList<GameEvent> paid = ctx.Engine.PayJailFine();

            Assert.False(ctx.P1.IsInJail);
            Assert.Equal(ctx.Rules.StartingCash - ctx.Rules.JailFine, ctx.P1.Cash);
            Assert.Equal(ctx.Rules.JailFine, paid.OfType<JailFinePaid>().Single().Amount);
            Assert.Equal(JailReleaseReason.PaidFine, paid.OfType<ReleasedFromJail>().Single().Reason);
            Assert.Equal(TurnPhase.AwaitingRoll, ctx.Engine.Phase);

            ctx.Roll(1, 2);

            Assert.Equal(13, ctx.P1.Position);
            Assert.Equal(TurnPhase.AwaitingEndTurn, ctx.Engine.Phase);
        }

        [Fact]
        public void PayingFine_IsRejectedWithoutEnoughCash()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.PutInJail(ctx.P1, 2);
            ctx.P1.Cash = ctx.Rules.JailFine - 1;

            Assert.Throws<InvalidOperationException>(() => ctx.Engine.PayJailFine());

            Assert.True(ctx.P1.IsInJail);
            Assert.Equal(ctx.Rules.JailFine - 1, ctx.P1.Cash);
        }

        [Fact]
        public void PayingFine_IsRejectedWhenNotInJail()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);

            Assert.Throws<InvalidOperationException>(() => ctx.Engine.PayJailFine());
            Assert.Equal(ctx.Rules.StartingCash, ctx.P1.Cash);
        }

        [Fact]
        public void PayingFine_IsRejectedAfterRollingInJail()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.PutInJail(ctx.P1, 2);
            ctx.Roll(1, 2);

            Assert.Throws<InvalidOperationException>(() => ctx.Engine.PayJailFine());
            Assert.Equal(ctx.Rules.StartingCash, ctx.P1.Cash);
        }
    }
}
