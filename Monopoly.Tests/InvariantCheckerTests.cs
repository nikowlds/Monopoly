using System.Collections.Generic;
using Monopoly.Core;
using Monopoly.Core.Events;
using Monopoly.Tests.Helpers;
using Monopoly.Tests.Simulation;
using Xunit;

namespace Monopoly.Tests
{
    /// <summary>The simulation is only worth something if its checks really catch broken states. These tests break states on purpose.</summary>
    public class InvariantCheckerTests
    {
        // Board (config/board.json): "Kraj 1" = 1, 3, 4; railroad 5; jail corner 10.

        private static InvariantChecker CheckerFor(TurnTestContext ctx)
        {
            return new InvariantChecker(ctx.State, ctx.Rules, ctx.Engine, null);
        }

        private static List<string> Check(TurnTestContext ctx)
        {
            List<string> problems = new List<string>();
            CheckerFor(ctx).CheckState(problems);
            return problems;
        }

        [Fact]
        public void AFreshGame_HasNoProblems()
        {
            Assert.Empty(Check(TurnTestContext.Create(4)));
        }

        [Fact]
        public void TwoOwnersOfOneSpace_AreReported()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P1, 5);
            ctx.Give(ctx.P2, 5);

            Assert.Contains(Check(ctx), p => p.Contains("two owners"));
        }

        [Fact]
        public void HousesOnAnIncompleteCountry_AreReported()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P1, 1, 3);
            ctx.Give(ctx.P2, 4);
            ctx.State.SetBuildingLevel(1, 1);

            Assert.Contains(Check(ctx), p => p.Contains("does not hold all"));
        }

        [Fact]
        public void HousesOnAFreeSpace_AreReported()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.State.SetBuildingLevel(3, 2);

            Assert.Contains(Check(ctx), p => p.Contains("no owner"));
        }

        [Fact]
        public void AJailedPlayerOutsideTheJail_IsReported()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.P1.IsInJail = true;
            ctx.P1.JailTurnsRemaining = 2;
            ctx.P1.Position = 3;

            Assert.Contains(Check(ctx), p => p.Contains("is in jail but stands on"));
        }

        [Fact]
        public void ALostPlayerWithCash_IsReported()
        {
            TurnTestContext ctx = TurnTestContext.Create(3);
            ctx.P1.IsBankrupt = true;

            Assert.Contains(Check(ctx), p => p.Contains("has lost but still has"));
        }

        [Fact]
        public void MoneyThatAppearsWithoutAnEvent_IsReported()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            WorldSnapshot before = WorldSnapshot.Capture(ctx.State);
            ctx.P1.Cash += 100;

            List<string> problems = new List<string>();
            WorldSnapshot expected = before.Clone();
            expected.Apply(new List<GameEvent>(), problems);
            expected.Compare(WorldSnapshot.Capture(ctx.State), problems);

            Assert.Contains(problems, p => p.Contains("cash is"));
        }

        [Fact]
        public void ARealPurchase_MatchesItsEvents()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Roll(1, 2);
            WorldSnapshot before = WorldSnapshot.Capture(ctx.State);
            IReadOnlyList<GameEvent> events = ctx.Engine.BuyCurrentSpace();

            List<string> problems = new List<string>();
            WorldSnapshot expected = before.Clone();
            expected.Apply(events, problems);
            expected.Compare(WorldSnapshot.Capture(ctx.State), problems);

            Assert.Empty(problems);
        }
    }
}
