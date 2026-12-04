using System.Collections.Generic;
using System.Linq;
using Monopoly.Core.Config;
using Monopoly.Core.Economy;
using Monopoly.Core.Events;
using Monopoly.Core.Spaces;
using Monopoly.Tests.Helpers;
using Xunit;

namespace Monopoly.Tests
{
    public class TaxTests
    {
        [Theory]
        [InlineData(TaxRoundingMode.Down)]
        [InlineData(TaxRoundingMode.Up)]
        [InlineData(TaxRoundingMode.Nearest)]
        public void WholeResult_IsTheSameInEveryRoundingMode(TaxRoundingMode mode)
        {
            Assert.Equal(150, TaxCalculator.Calculate(1500, 10, mode));
        }

        [Fact]
        public void FractionalResult_IsRoundedAsConfigured()
        {
            // 10% of 1505 is 150.5
            Assert.Equal(150, TaxCalculator.Calculate(1505, 10, TaxRoundingMode.Down));
            Assert.Equal(151, TaxCalculator.Calculate(1505, 10, TaxRoundingMode.Up));
            Assert.Equal(151, TaxCalculator.Calculate(1505, 10, TaxRoundingMode.Nearest));

            // 10% of 1504 is 150.4
            Assert.Equal(150, TaxCalculator.Calculate(1504, 10, TaxRoundingMode.Down));
            Assert.Equal(151, TaxCalculator.Calculate(1504, 10, TaxRoundingMode.Up));
            Assert.Equal(150, TaxCalculator.Calculate(1504, 10, TaxRoundingMode.Nearest));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-300)]
        public void NoCashOrDebt_MeansNoTax(int cash)
        {
            Assert.Equal(0, TaxCalculator.Calculate(cash, 10, TaxRoundingMode.Up));
        }

        [Fact]
        public void HugeCash_DoesNotOverflow()
        {
            Assert.Equal(200000000, TaxCalculator.Calculate(2000000000, 10, TaxRoundingMode.Down));
        }

        [Fact]
        public void TaxSpaceOnBoard_IsTenPercent()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);

            TaxSpace tax = Assert.IsType<TaxSpace>(ctx.State.Board[9]);

            Assert.Equal(10, tax.Percent);
        }

        [Fact]
        public void LandingOnTax_TakesTenPercentOfCurrentCash()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.P1.Cash = 1500;

            IReadOnlyList<GameEvent> events = ctx.Roll(4, 5);

            Assert.Equal(9, ctx.P1.Position);
            TaxPaid paid = events.OfType<TaxPaid>().Single();
            Assert.Equal(150, paid.Amount);
            Assert.Equal(9, paid.SpaceIndex);
            Assert.Equal(1350, ctx.P1.Cash);
        }

        [Fact]
        public void LandingOnTax_UsesRoundingFromRules()
        {
            TurnTestContext down = TurnTestContext.Create(2);
            down.P1.Cash = 1234;
            down.Rules.TaxRounding = TaxRoundingMode.Down;
            down.Roll(4, 5);
            Assert.Equal(1234 - 123, down.P1.Cash);

            TurnTestContext up = TurnTestContext.Create(2);
            up.P1.Cash = 1234;
            up.Rules.TaxRounding = TaxRoundingMode.Up;
            up.Roll(4, 5);
            Assert.Equal(1234 - 124, up.P1.Cash);
        }

        [Fact]
        public void LandingOnTaxWithNegativeCash_CostsNothing()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.P1.Cash = -40;

            IReadOnlyList<GameEvent> events = ctx.Roll(4, 5);

            Assert.Equal(0, events.OfType<TaxPaid>().Single().Amount);
            Assert.Equal(-40, ctx.P1.Cash);
        }
    }
}
