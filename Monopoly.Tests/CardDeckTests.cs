using System;
using System.Collections.Generic;
using System.Linq;
using Monopoly.Core;
using Monopoly.Core.Cards;
using Monopoly.Core.Config;
using Monopoly.Tests.Helpers;
using Xunit;

namespace Monopoly.Tests
{
    public class CardDeckTests
    {
        private static IReadOnlyList<Card> Cards(params string[] cardJson)
        {
            return CardLoader.LoadFromJson(CardTestContext.Json(cardJson));
        }

        private static IReadOnlyList<Card> FourRewards()
        {
            return Cards(
                CardTestContext.RewardCard("A", 1),
                CardTestContext.RewardCard("B", 2),
                CardTestContext.RewardCard("C", 3),
                CardTestContext.RewardCard("D", 4));
        }

        private static string[] Ids(IEnumerable<Card> cards)
        {
            return cards.Select(c => c.Id).ToArray();
        }

        // ---------- drawing and the bottom of the deck ----------

        [Fact]
        public void NewDeck_KeepsTheGivenOrder_AndDrawTakesTheTop()
        {
            CardDeck deck = new CardDeck(FourRewards(), new FakeDice());

            Assert.Equal(new string[] { "A", "B", "C", "D" }, Ids(deck.DrawPile));
            Card? first = deck.Draw();

            Assert.NotNull(first);
            Assert.Equal("A", first!.Id);
        }

        [Fact]
        public void DrawnCard_GoesToTheBottom_AndTheDeckCycles()
        {
            CardDeck deck = new CardDeck(Cards(
                CardTestContext.RewardCard("A", 1),
                CardTestContext.RewardCard("B", 2),
                CardTestContext.RewardCard("C", 3)), new FakeDice());

            deck.Draw();
            Assert.Equal(new string[] { "B", "C", "A" }, Ids(deck.DrawPile));
            deck.Draw();
            Assert.Equal(new string[] { "C", "A", "B" }, Ids(deck.DrawPile));
            deck.Draw();
            Assert.Equal(new string[] { "A", "B", "C" }, Ids(deck.DrawPile));
        }

        [Fact]
        public void HeldCard_LeavesThePileUntilItIsReturned()
        {
            CardDeck deck = new CardDeck(Cards(
                CardTestContext.JailCard("J"),
                CardTestContext.RewardCard("A", 1),
                CardTestContext.RewardCard("B", 2)), new FakeDice());

            Card? jail = deck.Draw();

            Assert.Equal("J", jail!.Id);
            Assert.Equal(new string[] { "A", "B" }, Ids(deck.DrawPile));
            Assert.Equal(new string[] { "J" }, Ids(deck.HeldCards));

            deck.Draw();
            Assert.Equal(new string[] { "B", "A" }, Ids(deck.DrawPile));
        }

        [Fact]
        public void ReturnedHeldCard_GoesToTheBottom()
        {
            CardDeck deck = new CardDeck(Cards(
                CardTestContext.JailCard("J"),
                CardTestContext.RewardCard("A", 1),
                CardTestContext.RewardCard("B", 2)), new FakeDice());
            deck.Draw();

            deck.ReturnHeldCard();

            Assert.Equal(new string[] { "A", "B", "J" }, Ids(deck.DrawPile));
            Assert.Empty(deck.HeldCards);
        }

        [Fact]
        public void ReturningWhenNothingIsHeld_DoesNothing()
        {
            CardDeck deck = new CardDeck(FourRewards(), new FakeDice());

            deck.ReturnHeldCard();

            Assert.Equal(new string[] { "A", "B", "C", "D" }, Ids(deck.DrawPile));
        }

        [Fact]
        public void ReturningSeveralHeldCards_StartsWithTheOldestOne()
        {
            CardDeck deck = new CardDeck(Cards(
                CardTestContext.JailCard("J1"),
                CardTestContext.JailCard("J2"),
                CardTestContext.RewardCard("A", 1)), new FakeDice());
            deck.Draw();
            deck.Draw();

            deck.ReturnHeldCard();
            Assert.Equal(new string[] { "A", "J1" }, Ids(deck.DrawPile));
            deck.ReturnHeldCard();
            Assert.Equal(new string[] { "A", "J1", "J2" }, Ids(deck.DrawPile));
        }

        [Fact]
        public void DrawFromAnEmptyPile_ReturnsNull()
        {
            CardDeck deck = new CardDeck(Cards(CardTestContext.JailCard("J")), new FakeDice());
            deck.Draw();

            Assert.Null(deck.Draw());
        }

        // ---------- shuffling ----------

        [Fact]
        public void Shuffle_UsesTheDiceForFisherYates()
        {
            FakeDice dice = new FakeDice();
            CardDeck deck = new CardDeck(FourRewards(), dice);
            dice.EnqueueValues(1, 3, 2);

            deck.Shuffle();

            // i=3: swap(3,0) -> D B C A; i=2: swap(2,2); i=1: swap(1,1)
            Assert.Equal(new string[] { "D", "B", "C", "A" }, Ids(deck.DrawPile));
            Assert.Equal(new int[] { 4, 3, 2 }, dice.SidesRequested.ToArray());
        }

        [Fact]
        public void Shuffle_WithTopValuesLeavesTheOrderUnchanged()
        {
            FakeDice dice = new FakeDice();
            CardDeck deck = new CardDeck(FourRewards(), dice);
            dice.EnqueueValues(4, 3, 2);

            deck.Shuffle();

            Assert.Equal(new string[] { "A", "B", "C", "D" }, Ids(deck.DrawPile));
        }

        [Fact]
        public void Shuffle_WithLowestValuesRotatesTheDeck()
        {
            FakeDice dice = new FakeDice();
            CardDeck deck = new CardDeck(FourRewards(), dice);
            dice.EnqueueValues(1, 1, 1);

            deck.Shuffle();

            Assert.Equal(new string[] { "B", "C", "D", "A" }, Ids(deck.DrawPile));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(99)]
        public void Shuffle_RejectsDiceValuesOutOfRange(int badValue)
        {
            FakeDice dice = new FakeDice();
            CardDeck deck = new CardDeck(FourRewards(), dice);
            dice.EnqueueValues(badValue);

            Assert.Throws<InvalidOperationException>(() => deck.Shuffle());
        }

        [Fact]
        public void Shuffle_KeepsEveryCardExactlyOnce()
        {
            IReadOnlyList<Card> cards = CardLoader.LoadFromFile(TestBoards.CardsJsonPath);
            CardDeck deck = CardDeck.CreateShuffled(cards, new SystemDice(new Random(42)));

            Assert.Equal(cards.Count, deck.DrawPile.Count);
            Assert.Equal(Ids(cards).OrderBy(i => i).ToArray(), Ids(deck.DrawPile).OrderBy(i => i).ToArray());
            Assert.Equal(Ids(cards), Ids(deck.AllCards));
        }

        [Fact]
        public void CreateShuffled_AsksTheDiceOncePerSwap()
        {
            FakeDice dice = new FakeDice();
            dice.EnqueueValues(4, 3, 2);

            CardDeck deck = CardDeck.CreateShuffled(FourRewards(), dice);

            Assert.Equal(3, dice.SidesRequested.Count);
            Assert.Equal(new string[] { "A", "B", "C", "D" }, Ids(deck.DrawPile));
        }

        [Fact]
        public void Shuffle_LeavesHeldCardsAlone()
        {
            FakeDice dice = new FakeDice();
            CardDeck deck = new CardDeck(Cards(
                CardTestContext.JailCard("J"),
                CardTestContext.RewardCard("A", 1),
                CardTestContext.RewardCard("B", 2),
                CardTestContext.RewardCard("C", 3)), dice);
            deck.Draw();
            dice.EnqueueValues(1, 1);

            deck.Shuffle();

            Assert.Equal(new int[] { 3, 2 }, dice.SidesRequested.ToArray());
            Assert.Equal(new string[] { "J" }, Ids(deck.HeldCards));
            Assert.Equal(new string[] { "A", "B", "C" }, Ids(deck.DrawPile).OrderBy(i => i).ToArray());
        }

        [Fact]
        public void Shuffle_OfZeroOrOneCardsNeedsNoDice()
        {
            FakeDice dice = new FakeDice();

            new CardDeck(new List<Card>(), dice).Shuffle();
            new CardDeck(Cards(CardTestContext.RewardCard("A", 1)), dice).Shuffle();

            Assert.Empty(dice.SidesRequested);
        }

        [Fact]
        public void Constructor_RejectsNulls()
        {
            Assert.Throws<ArgumentNullException>(() => new CardDeck(null!, new FakeDice()));
            Assert.Throws<ArgumentNullException>(() => new CardDeck(new List<Card>(), null!));
        }
    }
}
