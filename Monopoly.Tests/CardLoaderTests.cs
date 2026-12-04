using System;
using System.Collections.Generic;
using System.Linq;
using Monopoly.Core;
using Monopoly.Core.Cards;
using Monopoly.Core.Config;
using Monopoly.Core.Events;
using Monopoly.Tests.Helpers;
using Xunit;

namespace Monopoly.Tests
{
    /// <summary>
    /// A card effect defined OUTSIDE Monopoly.Core. It reads its own parameter ("perPlayer") that no Core class knows about.
    /// Adding it needed only this class and an entry in JSON: no existing logic file was edited.
    /// </summary>
    [CardEffectType("CollectFromPlayers")]
    public class CollectFromPlayersEffect : CardEffect
    {
        private readonly int _perPlayer;

        public CollectFromPlayersEffect(CardData data)
        {
            _perPlayer = data.RequireInt("perPlayer");
        }

        public override void Apply(ICardContext context)
        {
            int total = 0;
            foreach (Player other in context.State.GetActivePlayers())
            {
                if (other == context.Player)
                {
                    continue;
                }
                other.Cash -= _perPlayer;
                total += _perPlayer;
            }
            context.Player.Cash += total;
            context.AddEvent(new CardCashReceived(context.Player.Id, total));
        }
    }

    public class NoAttributeEffect : CardEffect
    {
        public NoAttributeEffect(CardData data)
        {
        }

        public override void Apply(ICardContext context)
        {
        }
    }

    [CardEffectType("NoConstructor")]
    public class NoConstructorEffect : CardEffect
    {
        public override void Apply(ICardContext context)
        {
        }
    }

    public class CardLoaderTests
    {
        // ---------- the real cards.json ----------

        [Fact]
        public void CardsFile_HasTwelveChanceCardsAndSixFundCardsAllUnique()
        {
            IReadOnlyList<Card> cards = CardLoader.LoadFromFile(TestBoards.CardsJsonPath);

            Assert.Equal(12, cards.Count(c => c.DeckName == DeckNames.Chance));
            Assert.Equal(6, cards.Count(c => c.DeckName == DeckNames.Fund));
            Assert.Equal(18, cards.Count);
            Assert.Equal(cards.Count, cards.Select(c => c.Id).Distinct().Count());
            Assert.All(cards, c => Assert.False(string.IsNullOrWhiteSpace(c.Text)));
        }

        [Fact]
        public void CardsFile_FundDeckHasItsOwnJailCard()
        {
            IReadOnlyList<Card> cards = CardLoader.LoadFromFile(TestBoards.CardsJsonPath);

            Assert.Contains(cards, c => c.DeckName == DeckNames.Fund && c.TypeName == CardEffectNames.GetOutOfJailFree);
        }

        [Fact]
        public void Card_WithoutDeckField_BelongsToTheChanceDeck()
        {
            IReadOnlyList<Card> cards = CardLoader.LoadFromJson(CardTestContext.Json(CardTestContext.RewardCard("x", 5)));

            Assert.Equal(DeckNames.Chance, cards[0].DeckName);
        }

        [Fact]
        public void CardsFile_UsesEveryBuiltInEffect()
        {
            IReadOnlyList<Card> cards = CardLoader.LoadFromFile(TestBoards.CardsJsonPath);
            HashSet<string> types = new HashSet<string>(cards.Select(c => c.TypeName));

            Assert.Contains(CardEffectNames.GetOutOfJailFree, types);
            Assert.Contains(CardEffectNames.PayOtherPlayers, types);
            Assert.Contains(CardEffectNames.Reward, types);
            Assert.Contains(CardEffectNames.Penalty, types);
            Assert.Contains(CardEffectNames.MoveToSpace, types);
        }

        [Fact]
        public void CardsFile_FitsTheBoard()
        {
            Board board = BoardLoader.LoadFromFile(TestBoards.BoardJsonPath);
            IReadOnlyList<Card> cards = CardLoader.LoadFromFile(TestBoards.CardsJsonPath);

            Assert.Empty(CardSetupValidator.GetProblems(cards, board));
        }

        [Fact]
        public void CardsFile_EveryCardCanBeDrawnAndAppliedOnTheRealBoard()
        {
            IReadOnlyList<Card> cards = CardLoader.LoadFromFile(TestBoards.CardsJsonPath);

            foreach (Card card in cards)
            {
                CardTestContext ctx = CardTestContext.Create(2, new Card[] { card });

                IReadOnlyList<GameEvent> events = ctx.LandOnChance();

                Assert.Equal(card.Id, events.OfType<CardDrawn>().Single().CardId);
            }
        }

        // ---------- loading errors ----------

        [Fact]
        public void MissingFile_IsRejected()
        {
            Assert.Throws<CardLoadException>(() => CardLoader.LoadFromFile("no-such-cards.json"));
        }

        [Fact]
        public void InvalidJson_IsRejected()
        {
            Assert.Throws<CardLoadException>(() => CardLoader.LoadFromJson("{ not json"));
        }

        [Fact]
        public void UnknownEffectType_IsRejected()
        {
            string json = CardTestContext.Json("{ \"id\": \"x\", \"type\": \"Teleport\", \"text\": \"t\" }");

            CardLoadException ex = Assert.Throws<CardLoadException>(() => CardLoader.LoadFromJson(json));

            Assert.Contains("Teleport", ex.Message);
        }

        [Fact]
        public void CardWithoutId_IsRejected()
        {
            string json = CardTestContext.Json("{ \"type\": \"Reward\", \"text\": \"t\", \"amount\": 1 }");

            Assert.Throws<CardLoadException>(() => CardLoader.LoadFromJson(json));
        }

        [Fact]
        public void MissingParameter_IsRejectedWithTheParameterName()
        {
            string json = CardTestContext.Json("{ \"id\": \"x\", \"type\": \"Reward\", \"text\": \"t\" }");

            CardLoadException ex = Assert.Throws<CardLoadException>(() => CardLoader.LoadFromJson(json));

            Assert.Contains("amount", ex.Message);
        }

        [Fact]
        public void ParameterThatIsNotAWholeNumber_IsRejected()
        {
            string json = CardTestContext.Json("{ \"id\": \"x\", \"type\": \"Reward\", \"text\": \"t\", \"amount\": \"ten\" }");

            Assert.Throws<CardLoadException>(() => CardLoader.LoadFromJson(json));
        }

        [Fact]
        public void NegativeAmount_IsRejected()
        {
            Assert.Throws<CardLoadException>(() => CardLoader.LoadFromJson(CardTestContext.Json(CardTestContext.RewardCard("x", -5))));
            Assert.Throws<CardLoadException>(() => CardLoader.LoadFromJson(CardTestContext.Json(CardTestContext.PenaltyCard("x", -5))));
            Assert.Throws<CardLoadException>(() => CardLoader.LoadFromJson(CardTestContext.Json(CardTestContext.PayPlayersCard("x", -5))));
        }

        [Fact]
        public void MoveCardWithoutTarget_IsRejected()
        {
            string json = CardTestContext.Json("{ \"id\": \"x\", \"type\": \"MoveToSpace\", \"text\": \"t\" }");

            CardLoadException ex = Assert.Throws<CardLoadException>(() => CardLoader.LoadFromJson(json));

            Assert.Contains("targetSpace", ex.Message);
        }

        [Fact]
        public void ParameterNames_AreCaseInsensitive()
        {
            string json = CardTestContext.Json("{ \"id\": \"x\", \"type\": \"Reward\", \"text\": \"t\", \"Amount\": 7 }");

            IReadOnlyList<Card> cards = CardLoader.LoadFromJson(json);

            RewardEffect effect = Assert.IsType<RewardEffect>(cards[0].Effect);
            Assert.Equal(7, effect.Amount);
        }

        [Fact]
        public void CardData_GetIntReturnsNullForMissingParameters()
        {
            CardData data = new CardData { Id = "x", Type = "Reward" };

            Assert.Null(data.GetInt("amount"));
            Assert.Throws<CardLoadException>(() => data.RequireInt("amount"));
        }

        // ---------- registry ----------

        [Fact]
        public void DefaultRegistry_KnowsTheFiveBuiltInEffects()
        {
            CardEffectRegistry registry = CardEffectRegistry.Default;

            Assert.True(registry.IsRegistered(CardEffectNames.GetOutOfJailFree));
            Assert.True(registry.IsRegistered(CardEffectNames.PayOtherPlayers));
            Assert.True(registry.IsRegistered(CardEffectNames.Reward));
            Assert.True(registry.IsRegistered(CardEffectNames.Penalty));
            Assert.True(registry.IsRegistered(CardEffectNames.MoveToSpace));
            Assert.False(registry.IsRegistered("CollectFromPlayers"));
        }

        [Fact]
        public void Registry_RejectsDuplicateTypeAttributeAndConstructorProblems()
        {
            CardEffectRegistry registry = CardEffectRegistry.FromAssembly(typeof(CardEffect).Assembly);

            Assert.Throws<ArgumentException>(() => registry.Register(typeof(RewardEffect)));
            Assert.Throws<ArgumentException>(() => registry.Register(typeof(NoAttributeEffect)));
            Assert.Throws<ArgumentException>(() => registry.Register(typeof(NoConstructorEffect)));
            Assert.Throws<ArgumentException>(() => registry.Register(typeof(CardEffect)));
        }

        // ---------- extensibility: a new effect = a new class + a JSON entry ----------

        [Fact]
        public void NewEffectClass_WorksFromJsonWithoutEditingAnyExistingFile()
        {
            CardEffectRegistry registry = CardEffectRegistry.FromAssembly(typeof(CardEffect).Assembly);
            registry.Register(typeof(CollectFromPlayersEffect));
            string json = CardTestContext.Json(
                "{ \"id\": \"collect\", \"type\": \"CollectFromPlayers\", \"text\": \"Zbierz od każdego.\", \"perPlayer\": 15 }");
            IReadOnlyList<Card> cards = CardLoader.LoadFromJson(json, registry);
            CardTestContext ctx = CardTestContext.Create(3, cards);

            IReadOnlyList<GameEvent> events = ctx.LandOnChance();

            Assert.Equal(ctx.Rules.StartingCash + 30, ctx.P1.Cash);
            Assert.Equal(ctx.Rules.StartingCash - 15, ctx.P2.Cash);
            Assert.Equal(ctx.Rules.StartingCash - 15, ctx.P3.Cash);
            Assert.Equal(30, events.OfType<CardCashReceived>().Single().Amount);
            Assert.Equal("collect", events.OfType<CardDrawn>().Single().CardId);
        }

        [Fact]
        public void NewEffectWithoutRegistration_IsRejectedByTheDefaultRegistry()
        {
            string json = CardTestContext.Json(
                "{ \"id\": \"collect\", \"type\": \"CollectFromPlayers\", \"text\": \"t\", \"perPlayer\": 15 }");

            Assert.Throws<CardLoadException>(() => CardLoader.LoadFromJson(json));
        }

        [Fact]
        public void NewCardOfAnExistingEffect_NeedsOnlyAJsonEntry()
        {
            string json = CardTestContext.Json(CardTestContext.RewardCard("brand-new", 777));
            CardTestContext ctx = CardTestContext.Create(2, json);

            ctx.LandOnChance();

            Assert.Equal(ctx.Rules.StartingCash + 777, ctx.P1.Cash);
        }
    }
}
