using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Monopoly.Core;
using Monopoly.Core.Config;
using Monopoly.Core.Economy;
using Monopoly.Core.Events;
using Monopoly.Core.Spaces;
using Monopoly.Core.Trading;
using Monopoly.Tests.Helpers;
using Xunit;

namespace Monopoly.Tests
{
    /// <summary>Mortgage: value from the config, redeeming with interest, no rent, no building, no trading, sale of a mortgaged space.</summary>
    public class MortgageTests
    {
        // "Kraj 1" = spaces 1, 3, 4. Space 3 is a free property that a roll of (1,2) from Start reaches.

        private static int MortgageValue(TurnTestContext ctx, int space)
        {
            OwnableSpace owned = (OwnableSpace)ctx.State.Board[space];
            return SaleCalculator.Refund(owned.Price, ctx.Rules.MortgagePercent);
        }

        private static int RedeemCost(TurnTestContext ctx, int space)
        {
            int value = MortgageValue(ctx, space);
            return value + SaleCalculator.Refund(value, ctx.Rules.MortgageInterestPercent);
        }

        [Fact]
        public void Mortgage_PaysTheMortgageValue_AndMarksTheSpace()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P1, 3);
            int before = ctx.P1.Cash;

            IReadOnlyList<GameEvent> events = ctx.Engine.Mortgage(3);

            PropertyMortgaged mortgaged = events.OfType<PropertyMortgaged>().Single();
            Assert.Equal(MortgageValue(ctx, 3), mortgaged.Amount);
            Assert.Equal(before + MortgageValue(ctx, 3), ctx.P1.Cash);
            Assert.True(ctx.State.IsMortgaged(3));
            Assert.Contains(3, ctx.State.GetMortgagedSpaces());
        }

        [Fact]
        public void Mortgage_OfASpaceThatIsNotYours_OrAlreadyMortgaged_Throws()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P2, 3);
            ctx.Give(ctx.P1, 5);

            Assert.Throws<InvalidOperationException>(() => ctx.Engine.Mortgage(3));
            ctx.Engine.Mortgage(5);
            Assert.Throws<InvalidOperationException>(() => ctx.Engine.Mortgage(5));
        }

        [Fact]
        public void Mortgage_IsRefusedWhileTheCountryHasBuildings()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P1, 1, 3, 4);
            ctx.Engine.Build(1);

            InvalidOperationException ex = Assert.Throws<InvalidOperationException>(() => ctx.Engine.Mortgage(4));

            Assert.Contains("buildings", ex.Message);
            Assert.False(ctx.State.IsMortgaged(4));
        }

        [Fact]
        public void Redeem_CostsTheValuePlusInterest()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P1, 3);
            ctx.Engine.Mortgage(3);
            int before = ctx.P1.Cash;

            IReadOnlyList<GameEvent> events = ctx.Engine.Redeem(3);

            Assert.Equal(RedeemCost(ctx, 3), events.OfType<PropertyRedeemed>().Single().Cost);
            Assert.Equal(before - RedeemCost(ctx, 3), ctx.P1.Cash);
            Assert.False(ctx.State.IsMortgaged(3));
            Assert.True(RedeemCost(ctx, 3) > MortgageValue(ctx, 3));
        }

        [Fact]
        public void Redeem_WithoutEnoughCash_OrWithoutAMortgage_Throws()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P1, 3);
            Assert.Throws<InvalidOperationException>(() => ctx.Engine.Redeem(3));

            ctx.Engine.Mortgage(3);
            ctx.P1.Cash = RedeemCost(ctx, 3) - 1;

            Assert.Throws<InvalidOperationException>(() => ctx.Engine.Redeem(3));
            Assert.True(ctx.State.IsMortgaged(3));
        }

        [Fact]
        public void AMortgagedSpace_CollectsNoRent()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P1, 3);
            ctx.Engine.Mortgage(3);
            int ownerCash = ctx.P1.Cash;
            ctx.PlayFillerTurn();
            int payerCash = ctx.P2.Cash;

            IReadOnlyList<GameEvent> events = ctx.Roll(1, 2);

            Assert.Equal(RentWaivedReason.Mortgaged, events.OfType<RentWaived>().Single().Reason);
            Assert.Empty(events.OfType<RentPaid>());
            Assert.Equal(payerCash, ctx.P2.Cash);
            Assert.Equal(ownerCash, ctx.P1.Cash);
        }

        [Fact]
        public void Building_IsBlockedWhenAnyPropertyOfTheCountryIsMortgaged()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P1, 1, 3, 4);
            ctx.Engine.Mortgage(4);

            InvalidOperationException ex = Assert.Throws<InvalidOperationException>(() => ctx.Engine.Build(1));

            Assert.Contains("mortgaged", ex.Message);
            ctx.Engine.Redeem(4);
            ctx.Engine.Build(1);
            Assert.Equal(1, ctx.State.GetBuildingLevel(1));
        }

        [Fact]
        public void AMortgagedSpace_CannotBeTraded()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P1, 5);
            ctx.Engine.Mortgage(5);
            TradeService trades = new TradeService(ctx.State);
            TradeOffer offer;

            Assert.Throws<InvalidOperationException>(() =>
                trades.Propose("p1", "p2", new TradeSide(0, new int[] { 5 }, 0), TradeSide.Nothing, out offer));
        }

        [Fact]
        public void SellingAMortgagedSpace_PaysOnlyTheDifference_AndClearsTheMortgage()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Give(ctx.P1, 5);
            OwnableSpace space = (OwnableSpace)ctx.State.Board[5];
            ctx.Engine.Mortgage(5);
            int before = ctx.P1.Cash;
            int expected = Math.Max(0, SaleCalculator.Refund(space.Price, ctx.Rules.SellRefundPercent) - MortgageValue(ctx, 5));

            ctx.Engine.SellProperty(5);

            Assert.Equal(before + expected, ctx.P1.Cash);
            Assert.False(ctx.State.IsMortgaged(5));
            Assert.DoesNotContain(5, ctx.P1.OwnedSpaces);
        }

        [Fact]
        public void ABankruptPlayer_LosesTheMortgageFlags()
        {
            TurnTestContext ctx = TurnTestContext.Create(3);
            ctx.Give(ctx.P1, 5);
            ctx.Engine.Mortgage(5);

            ctx.Engine.DeclareBankruptcy("p1");

            Assert.False(ctx.State.IsMortgaged(5));
        }

        [Fact]
        public void RulesJson_HasMortgageSettings_AndTheLoaderChecksThem()
        {
            GameRules rules = GameRulesLoader.LoadFromFile(TestBoards.RulesJsonPath);
            Assert.InRange(rules.MortgagePercent, 1, 100);
            Assert.True(rules.MortgageInterestPercent >= 0);

            string json = Regex.Replace(System.IO.File.ReadAllText(TestBoards.RulesJsonPath), "\"mortgagePercent\"\\s*:\\s*\\d+", "\"mortgagePercent\": 150");
            Assert.Throws<RulesLoadException>(() => GameRulesLoader.LoadFromJson(json));
        }
    }
}
