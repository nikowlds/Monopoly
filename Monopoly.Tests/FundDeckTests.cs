using System.Collections.Generic;
using System.IO;
using System.Linq;
using Monopoly.Core;
using Monopoly.Core.Cards;
using Monopoly.Core.Config;
using Monopoly.Core.Events;
using Monopoly.Core.Turns;
using Monopoly.Server.Game;
using Monopoly.Server.Persistence;
using Monopoly.Server.Services;
using Monopoly.Tests.Helpers;
using Xunit;

namespace Monopoly.Tests
{
    /// <summary>The second card deck (Fund): spaces 7, 32 and 37 draw from it, spaces 2, 17, 22 and 34 from the Chance deck.</summary>
    public class FundDeckTests
    {
        private sealed class Setup
        {
            public GameState State = null!;
            public FakeDice Dice = null!;
            public CardDeck Chance = null!;
            public CardDeck Fund = null!;
            public TurnEngine Engine = null!;
        }

        private static Setup Create(bool withFundDeck)
        {
            Board board = BoardLoader.LoadFromFile(TestBoards.BoardJsonPath);
            GameRules rules = GameRulesLoader.LoadFromFile(TestBoards.RulesJsonPath);
            Setup setup = new Setup();
            setup.State = new GameState(board);
            setup.State.AddPlayer(new Player("p1", "Gracz 1", rules.StartingCash));
            setup.State.AddPlayer(new Player("p2", "Gracz 2", rules.StartingCash));
            setup.Dice = new FakeDice();
            setup.Chance = new CardDeck(CardLoader.LoadFromJson(CardTestContext.Json(
                CardTestContext.RewardCard("C1", 11), CardTestContext.RewardCard("C2", 12))), setup.Dice);
            setup.Fund = new CardDeck(CardLoader.LoadFromJson(CardTestContext.Json(
                CardTestContext.RewardCard("F1", 21), CardTestContext.JailCard("FJ"))), setup.Dice);
            CardDeck? fund = withFundDeck ? setup.Fund : null;
            setup.Engine = new TurnEngine(setup.State, setup.Dice, rules, setup.Chance, fund);
            return setup;
        }

        private static IReadOnlyList<GameEvent> MoveOnto(Setup setup, int from, int die1, int die2)
        {
            setup.Engine.CurrentPlayer.Position = from;
            setup.Dice.Enqueue(die1, die2);
            return setup.Engine.Roll();
        }

        [Fact]
        public void FundSpace_DrawsFromTheFundDeck()
        {
            Setup setup = Create(true);

            IReadOnlyList<GameEvent> events = MoveOnto(setup, 4, 1, 2);

            CardDrawn drawn = events.OfType<CardDrawn>().Single();
            Assert.Equal("F1", drawn.CardId);
            Assert.Equal("fund", drawn.Deck);
            Assert.Equal("C1", setup.Chance.DrawPile[0].Id);
        }

        [Fact]
        public void ChanceSpace_DrawsFromTheChanceDeck()
        {
            Setup setup = Create(true);

            IReadOnlyList<GameEvent> events = MoveOnto(setup, 14, 1, 2);

            CardDrawn drawn = events.OfType<CardDrawn>().Single();
            Assert.Equal("C1", drawn.CardId);
            Assert.Equal("chance", drawn.Deck);
            Assert.Equal("F1", setup.Fund.DrawPile[0].Id);
        }

        [Fact]
        public void FundSpace_WithoutAFundDeck_DrawsNothing()
        {
            Setup setup = Create(false);

            IReadOnlyList<GameEvent> events = MoveOnto(setup, 4, 1, 2);

            Assert.Empty(events.OfType<CardDrawn>());
        }

        [Fact]
        public void FundJailCard_IsKeptInTheFundDeckAndReturnsToItAfterBankruptcy()
        {
            Setup setup = Create(true);
            setup.Fund = new CardDeck(CardLoader.LoadFromJson(CardTestContext.Json(CardTestContext.JailCard("FJ"))), setup.Dice);
            GameRules rules = GameRulesLoader.LoadFromFile(TestBoards.RulesJsonPath);
            setup.Engine = new TurnEngine(setup.State, setup.Dice, rules, setup.Chance, setup.Fund);

            MoveOnto(setup, 4, 1, 2);

            Assert.Equal(1, setup.State.Players[0].GetOutOfJailCards);
            Assert.Single(setup.Fund.HeldCards);
            Assert.Empty(setup.Chance.HeldCards);

            setup.Engine.DeclareBankruptcy("p1");

            Assert.Empty(setup.Fund.HeldCards);
            Assert.Single(setup.Fund.DrawPile);
        }

        [Fact]
        public void BoardFile_FundSpacesAre7_32And37()
        {
            Board board = BoardLoader.LoadFromFile(TestBoards.BoardJsonPath);
            List<int> fundSpaces = new List<int>();
            for (int i = 0; i < board.Count; i++)
            {
                Monopoly.Core.Spaces.ChanceSpace? chance = board[i] as Monopoly.Core.Spaces.ChanceSpace;
                if (chance != null && chance.DeckName == DeckNames.Fund)
                {
                    fundSpaces.Add(i);
                }
            }
            Assert.Equal(new int[] { 7, 32, 37 }, fundSpaces.ToArray());
        }

        [Fact]
        public void CardsFile_BothDecksFitTheBoard()
        {
            Board board = BoardLoader.LoadFromFile(TestBoards.BoardJsonPath);
            IReadOnlyList<Card> cards = CardLoader.LoadFromFile(TestBoards.CardsJsonPath);

            Assert.Empty(CardSetupValidator.GetProblems(cards.Where(c => c.DeckName == DeckNames.Fund).ToList(), board));
            Assert.Empty(CardSetupValidator.GetProblems(cards.Where(c => c.DeckName == DeckNames.Chance).ToList(), board));
        }

        [Fact]
        public void UnknownDeckName_IsRejected()
        {
            Board board = BoardLoader.LoadFromFile(TestBoards.BoardJsonPath);
            string json = "{ \"cards\": [ { \"id\": \"x\", \"type\": \"Reward\", \"deck\": \"other\", \"text\": \"T\", \"amount\": 5 } ] }";
            IReadOnlyList<Card> cards = CardLoader.LoadFromJson(json);

            Assert.NotEmpty(CardSetupValidator.GetProblems(cards, board));
        }

        [Fact]
        public void GameSession_SavesAndRestoresBothDecks()
        {
            string directory = Path.Combine(System.AppContext.BaseDirectory, "config");
            GameContent content = GameContent.Load(directory);
            List<RoomMember> members = new List<RoomMember> { new RoomMember("p1", "Ala"), new RoomMember("p2", "Ola") };
            FakeDice dice = new FakeDice();

            GameSession session = GameSession.StartNew(content, members, new SystemDice(new System.Random(5)));
            GameSnapshot snapshot = session.CreateSnapshot();

            Assert.Equal(12, snapshot.DeckPile.Count + snapshot.DeckHeld.Count);
            Assert.Equal(6, snapshot.FundPile.Count + snapshot.FundHeld.Count);

            GameSession restored = GameSession.Restore(content, snapshot, dice);
            Assert.Equal(snapshot.FundPile, restored.CreateSnapshot().FundPile);
        }
    }
}
