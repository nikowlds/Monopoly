using System;
using System.Collections.Generic;
using System.Linq;
using Monopoly.Core;
using Monopoly.Core.Config;
using Monopoly.Core.Events;
using Monopoly.Core.Turns;
using Monopoly.Tests.Helpers;
using Xunit;

namespace Monopoly.Tests
{
    public class TurnEngineMovementTests
    {
        [Fact]
        public void NormalMove_MovesBySumOfDice()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);

            IReadOnlyList<GameEvent> events = ctx.Roll(1, 2);

            Assert.Equal(3, ctx.P1.Position);
            DiceRolled rolled = events.OfType<DiceRolled>().Single();
            Assert.Equal(3, rolled.Total);
            Assert.False(rolled.IsDouble);
            PlayerMoved moved = events.OfType<PlayerMoved>().Single();
            Assert.Equal("p1", moved.PlayerId);
            Assert.Equal(0, moved.FromIndex);
            Assert.Equal(3, moved.ToIndex);
            Assert.Equal(3, moved.Steps);
        }

        [Fact]
        public void NormalMove_GivesNoStartBonusAndEndsRolling()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);

            IReadOnlyList<GameEvent> events = ctx.Roll(1, 2);

            Assert.Empty(events.OfType<PassedStart>());
            Assert.Equal(ctx.Rules.StartingCash, ctx.P1.Cash);
            Assert.Equal(TurnPhase.AwaitingEndTurn, ctx.Engine.Phase);
        }

        [Fact]
        public void Dice_AreRolledWithSidesFromRules()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);

            ctx.Roll(1, 2);

            Assert.Equal(2, ctx.Dice.SidesRequested.Count);
            Assert.All(ctx.Dice.SidesRequested, sides => Assert.Equal(ctx.Rules.DiceSides, sides));
        }

        [Fact]
        public void PassingStart_GivesBonusFromRules()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.P1.Position = 38;

            IReadOnlyList<GameEvent> events = ctx.Roll(1, 2);

            Assert.Equal(1, ctx.P1.Position);
            PassedStart passed = events.OfType<PassedStart>().Single();
            Assert.Equal(ctx.Rules.StartBonus, passed.Amount);
            Assert.False(passed.LandedExactly);
            Assert.Equal(ctx.Rules.StartingCash + ctx.Rules.StartBonus, ctx.P1.Cash);
        }

        [Fact]
        public void LandingExactlyOnStart_GivesBonusToo()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.P1.Position = 36;

            IReadOnlyList<GameEvent> events = ctx.Roll(1, 3);

            Assert.Equal(0, ctx.P1.Position);
            PassedStart passed = events.OfType<PassedStart>().Single();
            Assert.True(passed.LandedExactly);
            Assert.Equal(ctx.Rules.StartingCash + ctx.Rules.StartBonus, ctx.P1.Cash);
        }

        [Fact]
        public void MovingWithoutReachingStart_GivesNoBonus()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.P1.Position = 28;

            IReadOnlyList<GameEvent> events = ctx.Roll(2, 3);

            Assert.Equal(33, ctx.P1.Position);
            Assert.Empty(events.OfType<PassedStart>());
            Assert.False(ctx.P1.IsInJail);
        }

        [Fact]
        public void Double_MovesAndGrantsAnotherRollInSameTurn()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);

            IReadOnlyList<GameEvent> first = ctx.Roll(2, 2);

            Assert.Equal(4, ctx.P1.Position);
            Assert.Equal(TurnPhase.AwaitingRoll, ctx.Engine.Phase);
            Assert.Same(ctx.P1, ctx.Engine.CurrentPlayer);
            ExtraRollGranted extra = first.OfType<ExtraRollGranted>().Single();
            Assert.Equal(1, extra.ConsecutiveDoubles);

            IReadOnlyList<GameEvent> second = ctx.Roll(1, 2);

            Assert.Equal(7, ctx.P1.Position);
            Assert.Empty(second.OfType<ExtraRollGranted>());
            Assert.Equal(TurnPhase.AwaitingEndTurn, ctx.Engine.Phase);
        }

        [Fact]
        public void TwoDoublesInRow_StillAllowAnotherRoll()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);

            ctx.Roll(1, 1);
            IReadOnlyList<GameEvent> second = ctx.Roll(2, 2);

            Assert.Equal(6, ctx.P1.Position);
            Assert.False(ctx.P1.IsInJail);
            Assert.Equal(2, second.OfType<ExtraRollGranted>().Single().ConsecutiveDoubles);
            Assert.Equal(TurnPhase.AwaitingRoll, ctx.Engine.Phase);
        }

        [Fact]
        public void DoublesCounter_ResetsBetweenTurns()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);

            ctx.Roll(1, 1);
            ctx.Roll(1, 2);
            ctx.Engine.EndTurn();
            ctx.PlayFillerTurn();

            IReadOnlyList<GameEvent> events = ctx.Roll(1, 1);

            Assert.Equal(1, events.OfType<ExtraRollGranted>().Single().ConsecutiveDoubles);
            Assert.False(ctx.P1.IsInJail);
        }

        [Fact]
        public void Roll_IsRejectedWhenTurnAlreadyRolled()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Roll(1, 2);

            Assert.Throws<InvalidOperationException>(() => ctx.Engine.Roll());
        }

        [Fact]
        public void EndTurn_IsRejectedBeforeRolling()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);

            Assert.Throws<InvalidOperationException>(() => ctx.Engine.EndTurn());
        }

        [Fact]
        public void EndTurn_PassesTurnToNextPlayerAndWraps()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Roll(1, 2);

            IReadOnlyList<GameEvent> events = ctx.Engine.EndTurn();

            Assert.Same(ctx.P2, ctx.Engine.CurrentPlayer);
            Assert.Equal("p1", events.OfType<TurnEnded>().Single().PlayerId);
            Assert.Equal("p2", events.OfType<TurnStarted>().Single().PlayerId);
            Assert.Equal(TurnPhase.AwaitingRoll, ctx.Engine.Phase);

            ctx.PlayFillerTurn();

            Assert.Same(ctx.P1, ctx.Engine.CurrentPlayer);
        }

        [Fact]
        public void Engine_RejectsGameWithoutPlayers()
        {
            Board board = BoardLoader.LoadFromFile(TestBoards.BoardJsonPath);
            GameState state = new GameState(board);
            GameRules rules = GameRulesLoader.LoadFromFile(TestBoards.RulesJsonPath);

            Assert.Throws<InvalidOperationException>(() => new TurnEngine(state, new FakeDice(), rules));
        }
    }
}
