using System;
using System.Collections.Generic;
using System.Linq;
using Monopoly.Core;
using Monopoly.Core.Events;
using Monopoly.Tests.Helpers;
using Xunit;

namespace Monopoly.Tests
{
    /// <summary>Regression tests for defects found while checking the implementation against CLAUDE.md (Prompt 10).</summary>
    public class SpecComplianceRegressionTests
    {
        // Board (config/board.json): "Kraj 1" = 1, 3, 4; railroad 5.

        [Fact]
        public void SellingAProperty_IsRejectedWhileAnotherPropertyOfTheSameCountryHasBuildings()
        {
            // Spec 3: houses only with the whole country. Selling one property would break that for the others.
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P1, 1, 3, 4);
            ctx.State.SetBuildingLevel(3, 1);

            InvalidOperationException ex = Assert.Throws<InvalidOperationException>(() => ctx.Engine.SellProperty(1));
            Assert.Contains("sell the buildings first", ex.Message);
            Assert.Same(ctx.P1, ctx.State.FindOwner(1));

            ctx.Engine.SellBuilding(3);
            ctx.Engine.SellProperty(1);

            Assert.Null(ctx.State.FindOwner(1));
        }

        [Fact]
        public void SellingARailroad_IsStillAllowedWhenAPropertyHasBuildings()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P1, 1, 3, 4, 5);
            ctx.State.SetBuildingLevel(3, 1);

            ctx.Engine.SellProperty(5);

            Assert.Null(ctx.State.FindOwner(5));
        }

        [Fact]
        public void PlayerWhoSoldEverythingByHand_AndIsStillInDebt_Loses()
        {
            // Spec 8: nothing left to sell and negative cash means losing, even though no automatic sale ran.
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P1, 5);
            ctx.Roll(1, 2);
            ctx.P1.Cash = -100000;
            ctx.Engine.SellProperty(5);

            IReadOnlyList<GameEvent> events = ctx.Engine.EndTurn();

            PlayerBankrupt bankrupt = events.OfType<PlayerBankrupt>().Single();
            Assert.Equal("p1", bankrupt.PlayerId);
            Assert.Equal(BankruptcyReason.CouldNotCoverDebt, bankrupt.Reason);
            Assert.True(ctx.P1.IsBankrupt);
            Assert.True(ctx.Engine.IsGameOver);
            Assert.Same(ctx.P2, ctx.Engine.Winner);
        }

        [Fact]
        public void PlayerWhoSoldSomethingByHand_AndIsStillInDebt_GetsTheAutomaticSaleAtTheEndOfTheTurn()
        {
            // Decided by the user: the automatic sale runs whenever the balance is negative at the end of the turn (spec point 8).
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P1, 1, 3, 4, 5);
            ctx.Roll(1, 2);
            ctx.Engine.SellProperty(5);
            ctx.P1.Cash = -10;

            ctx.Engine.EndTurn();

            Assert.False(ctx.P1.IsBankrupt);
            Assert.True(ctx.P1.Cash >= 0);
        }
    }
}
