using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Monopoly.Core;
using Monopoly.Core.Cards;
using Monopoly.Core.Config;
using Monopoly.Core.Events;
using Monopoly.Core.Turns;
using Monopoly.Tests.Helpers;
using Xunit;

namespace Monopoly.Tests
{
    /// <summary>Core additions made for the server: player limits, declining a purchase, saving and restoring the turn state and the deck.</summary>
    public class CoreServerSupportTests
    {
        // Board: space 3 = a free property (Kraj 1). A roll of (1,2) from Start lands on it.

        // ---------- player limits in rules.json ----------

        [Fact]
        public void RulesJson_HasSensiblePlayerLimits()
        {
            GameRules rules = GameRulesLoader.LoadFromFile(TestBoards.RulesJsonPath);

            Assert.True(rules.MinPlayers >= 2);
            Assert.True(rules.MaxPlayers >= rules.MinPlayers);
        }

        [Fact]
        public void RulesLoader_RejectsMinPlayersBelowTwo()
        {
            string json = Regex.Replace(System.IO.File.ReadAllText(TestBoards.RulesJsonPath), "\"minPlayers\"\\s*:\\s*\\d+", "\"minPlayers\": 1");

            Assert.Throws<RulesLoadException>(() => GameRulesLoader.LoadFromJson(json));
        }

        [Fact]
        public void RulesLoader_RejectsMaxPlayersBelowMin()
        {
            string json = Regex.Replace(System.IO.File.ReadAllText(TestBoards.RulesJsonPath), "\"maxPlayers\"\\s*:\\s*\\d+", "\"maxPlayers\": 1");

            Assert.Throws<RulesLoadException>(() => GameRulesLoader.LoadFromJson(json));
        }

        // ---------- declining a purchase ----------

        [Fact]
        public void DeclinePurchase_RemovesTheOffer_AndTheTurnGoesOn()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Roll(1, 2);
            Assert.Equal(3, ctx.Engine.PendingPurchaseSpaceIndex);

            IReadOnlyList<GameEvent> events = ctx.Engine.DeclinePurchase();

            PurchaseDeclined declined = events.OfType<PurchaseDeclined>().Single();
            Assert.Equal(3, declined.SpaceIndex);
            Assert.Equal("p1", declined.PlayerId);
            Assert.Null(ctx.Engine.PendingPurchaseSpaceIndex);
            Assert.Empty(ctx.P1.OwnedSpaces);
            Assert.Throws<InvalidOperationException>(() => ctx.Engine.BuyCurrentSpace());
            ctx.Engine.EndTurn();
            Assert.Equal("p2", ctx.Engine.CurrentPlayer.Id);
        }

        [Fact]
        public void DeclinePurchase_WithoutAnOffer_Throws()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);

            Assert.Throws<InvalidOperationException>(() => ctx.Engine.DeclinePurchase());
        }

        // ---------- saving and restoring the turn state ----------

        [Fact]
        public void EngineSnapshot_RestoresPhaseAndPurchaseOffer()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Roll(1, 2);
            TurnEngineSnapshot snapshot = ctx.Engine.CreateSnapshot();
            Assert.Equal(TurnPhase.AwaitingEndTurn, snapshot.Phase);
            Assert.Equal(3, snapshot.PendingPurchaseSpaceIndex);

            TurnEngine restored = new TurnEngine(ctx.State, ctx.Dice, ctx.Rules);
            restored.RestoreSnapshot(snapshot);

            Assert.Equal(TurnPhase.AwaitingEndTurn, restored.Phase);
            Assert.Equal(3, restored.PendingPurchaseSpaceIndex);
            restored.BuyCurrentSpace();
            Assert.Equal(new int[] { 3 }, ctx.P1.OwnedSpaces.ToArray());
        }

        [Fact]
        public void EngineSnapshot_KeepsTheJailTurnRule()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.P1.GetOutOfJailCards = 1;
            ctx.P1.Position = 27;
            ctx.Roll(1, 2);   // 27 + 3 = 30: Go To Jail
            Assert.True(ctx.P1.IsInJail);
            TurnEngineSnapshot snapshot = ctx.Engine.CreateSnapshot();
            Assert.True(snapshot.JailedThisTurn);

            TurnEngine restored = new TurnEngine(ctx.State, ctx.Dice, ctx.Rules);
            restored.RestoreSnapshot(snapshot);
            restored.UseGetOutOfJailCard();

            Assert.False(ctx.P1.IsInJail);
        }

        [Fact]
        public void EngineSnapshot_RestoresAFinishedGame()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            ctx.Engine.DeclareBankruptcy("p2");
            TurnEngineSnapshot snapshot = ctx.Engine.CreateSnapshot();
            Assert.True(snapshot.IsGameOver);
            Assert.Equal("p1", snapshot.WinnerId);

            TurnEngine restored = new TurnEngine(ctx.State, ctx.Dice, ctx.Rules);
            restored.RestoreSnapshot(snapshot);

            Assert.True(restored.IsGameOver);
            Assert.Equal("p1", restored.Winner!.Id);
            Assert.Throws<InvalidOperationException>(() => restored.Roll());
        }

        [Fact]
        public void RestoreSnapshot_RejectsNonsense()
        {
            TurnTestContext ctx = TurnTestContext.Create(2);
            TurnEngine engine = new TurnEngine(ctx.State, ctx.Dice, ctx.Rules);

            TurnEngineSnapshot badPhase = new TurnEngineSnapshot();
            badPhase.Phase = (TurnPhase)99;
            Assert.Throws<InvalidOperationException>(() => engine.RestoreSnapshot(badPhase));

            TurnEngineSnapshot badOffer = new TurnEngineSnapshot();
            badOffer.PendingPurchaseSpaceIndex = 999;
            Assert.Throws<InvalidOperationException>(() => engine.RestoreSnapshot(badOffer));

            TurnEngineSnapshot noWinner = new TurnEngineSnapshot();
            noWinner.IsGameOver = true;
            Assert.Throws<InvalidOperationException>(() => engine.RestoreSnapshot(noWinner));

            TurnEngineSnapshot unknownWinner = new TurnEngineSnapshot();
            unknownWinner.IsGameOver = true;
            unknownWinner.WinnerId = "nobody";
            Assert.Throws<InvalidOperationException>(() => engine.RestoreSnapshot(unknownWinner));
        }

        // ---------- saving and restoring the deck ----------

        private static CardDeck ThreeCardDeck()
        {
            string json = CardTestContext.Json(
                CardTestContext.RewardCard("A", 1),
                CardTestContext.RewardCard("B", 2),
                CardTestContext.JailCard("C"));
            return new CardDeck(CardLoader.LoadFromJson(json), new FakeDice());
        }

        [Fact]
        public void Deck_RestoreOrder_SetsPileAndHeldCards()
        {
            CardDeck deck = ThreeCardDeck();

            deck.RestoreOrder(new string[] { "B", "A" }, new string[] { "C" });

            Assert.Equal(new string[] { "B", "A" }, deck.DrawPile.Select(c => c.Id).ToArray());
            Assert.Equal(new string[] { "C" }, deck.HeldCards.Select(c => c.Id).ToArray());
            Assert.Equal("B", deck.Draw()!.Id);
        }

        [Fact]
        public void Deck_RestoreOrder_RejectsAnIncompleteOrUnknownOrDuplicatedList()
        {
            CardDeck deck = ThreeCardDeck();

            Assert.Throws<InvalidOperationException>(() => deck.RestoreOrder(new string[] { "A", "B" }, new string[0]));
            Assert.Throws<InvalidOperationException>(() => deck.RestoreOrder(new string[] { "A", "B", "X" }, new string[0]));
            Assert.Throws<InvalidOperationException>(() => deck.RestoreOrder(new string[] { "A", "A", "B" }, new string[] { "C" }));
            Assert.Equal(new string[] { "A", "B", "C" }, deck.DrawPile.Select(c => c.Id).ToArray());
        }
    }
}
