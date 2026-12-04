using System.Collections.Generic;
using System.Linq;
using Monopoly.Core;
using Monopoly.Core.Cards;
using Monopoly.Core.Config;
using Monopoly.Core.Events;
using Monopoly.Core.Turns;

namespace Monopoly.Tests.Helpers
{
    /// <summary>Real board and rules, scripted dice and an UNSHUFFLED deck built from the given cards.</summary>
    public class CardTestContext
    {
        private CardTestContext(GameRules rules, GameState state, FakeDice dice, CardDeck deck, TurnEngine engine)
        {
            Rules = rules;
            State = state;
            Dice = dice;
            Deck = deck;
            Engine = engine;
        }

        public GameRules Rules { get; }
        public GameState State { get; }
        public FakeDice Dice { get; }
        public CardDeck Deck { get; }
        public TurnEngine Engine { get; }

        public Player P1
        {
            get { return State.Players[0]; }
        }

        public Player P2
        {
            get { return State.Players[1]; }
        }

        public Player P3
        {
            get { return State.Players[2]; }
        }

        /// <summary>cardsJson looks like { "cards": [ ... ] } (see the Json and *Card helpers below).</summary>
        public static CardTestContext Create(int playerCount, string cardsJson)
        {
            return Create(playerCount, CardLoader.LoadFromJson(cardsJson));
        }

        public static CardTestContext Create(int playerCount, IEnumerable<Card> cards)
        {
            Board board = BoardLoader.LoadFromFile(TestBoards.BoardJsonPath);
            GameRules rules = GameRulesLoader.LoadFromFile(TestBoards.RulesJsonPath);
            GameState state = new GameState(board);
            for (int i = 1; i <= playerCount; i++)
            {
                state.AddPlayer(new Player("p" + i, "Gracz " + i, rules.StartingCash));
            }
            FakeDice dice = new FakeDice();
            CardDeck deck = new CardDeck(cards, dice);
            TurnEngine engine = new TurnEngine(state, dice, rules, deck);
            return new CardTestContext(rules, state, dice, deck, engine);
        }

        // ----- cards.json snippets -----

        public static string Json(params string[] cards)
        {
            return "{ \"cards\": [ " + string.Join(", ", cards) + " ] }";
        }

        public static string RewardCard(string id, int amount)
        {
            return "{ \"id\": \"" + id + "\", \"type\": \"Reward\", \"text\": \"Nagroda\", \"amount\": " + amount + " }";
        }

        public static string PenaltyCard(string id, int amount)
        {
            return "{ \"id\": \"" + id + "\", \"type\": \"Penalty\", \"text\": \"Kara\", \"amount\": " + amount + " }";
        }

        public static string PayPlayersCard(string id, int amount)
        {
            return "{ \"id\": \"" + id + "\", \"type\": \"PayOtherPlayers\", \"text\": \"Zapłać\", \"amount\": " + amount + " }";
        }

        public static string MoveCard(string id, int targetSpace)
        {
            return "{ \"id\": \"" + id + "\", \"type\": \"MoveToSpace\", \"text\": \"Idź\", \"targetSpace\": " + targetSpace + " }";
        }

        public static string JailCard(string id)
        {
            return "{ \"id\": \"" + id + "\", \"type\": \"GetOutOfJailFree\", \"text\": \"Wyjście z więzienia\" }";
        }

        // ----- actions -----

        /// <summary>The current player stands on space 17 (a Chance space) after a non-double roll.</summary>
        public IReadOnlyList<GameEvent> LandOnChance()
        {
            Player player = Engine.CurrentPlayer;
            player.Position = 14;
            Dice.Enqueue(1, 2);
            return Engine.Roll();
        }

        public void Give(Player player, params int[] spaceIndices)
        {
            foreach (int spaceIndex in spaceIndices)
            {
                player.AddOwnedSpace(spaceIndex);
            }
        }

        /// <summary>Ids of the cards in the draw pile, top first.</summary>
        public string[] PileIds()
        {
            return Deck.DrawPile.Select(c => c.Id).ToArray();
        }
    }
}
