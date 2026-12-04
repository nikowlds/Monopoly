using System.Linq;
using Monopoly.Core;
using Monopoly.Core.Turns;
using Monopoly.Tests.Helpers;
using Xunit;

namespace Monopoly.Tests
{
    /// <summary>TurnEngine.GetAvailableActions: what the buttons of the player on turn may offer.</summary>
    public class TurnActionTests
    {
        [Fact]
        public void AtTheStartOfTheTurn_OnlyRollIsAvailable()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);

            Assert.Equal(new TurnAction[] { TurnAction.Roll }, ctx.Engine.GetAvailableActions().ToArray());
        }

        [Fact]
        public void AfterLandingOnAFreeProperty_BuyAndDeclineAreOffered_NotRollOrEndTurn()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Roll(1, 2);

            Assert.Equal(new TurnAction[] { TurnAction.Buy, TurnAction.DeclineBuy }, ctx.Engine.GetAvailableActions().ToArray());
        }

        [Fact]
        public void AfterDecidingTheOffer_EndTurnIsAvailable()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Roll(1, 2);
            ctx.Engine.BuyCurrentSpace();

            Assert.Equal(new TurnAction[] { TurnAction.EndTurn }, ctx.Engine.GetAvailableActions().ToArray());
        }

        [Fact]
        public void InJailAtTheStartOfTheTurn_RollAndPayFineAreAvailable()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.PutInJail(ctx.P1, 2);

            Assert.Equal(new TurnAction[] { TurnAction.Roll, TurnAction.PayJailFine }, ctx.Engine.GetAvailableActions().ToArray());
        }

        [Fact]
        public void PayingTheJailFine_IsNotOfferedWithoutEnoughCash()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.PutInJail(ctx.P1, 2);
            ctx.P1.Cash = ctx.Rules.JailFine - 1;

            Assert.DoesNotContain(TurnAction.PayJailFine, ctx.Engine.GetAvailableActions());
        }

        [Fact]
        public void AJailCardCannotBeUsedInALaterTurn()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.PutInJail(ctx.P1, 2);
            ctx.P1.GetOutOfJailCards = 1;

            Assert.DoesNotContain(TurnAction.UseJailCard, ctx.Engine.GetAvailableActions());
        }

        [Fact]
        public void AfterGameOver_NothingIsAvailable()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Engine.DeclareBankruptcy(ctx.P2.Id);

            Assert.True(ctx.Engine.IsGameOver);
            Assert.Empty(ctx.Engine.GetAvailableActions());
        }
    }
}
