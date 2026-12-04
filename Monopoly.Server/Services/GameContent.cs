using System.Collections.Generic;
using System.IO;
using Monopoly.Core;
using Monopoly.Core.Cards;
using Monopoly.Core.Config;

namespace Monopoly.Server.Services
{
    /// <summary>board.json, rules.json and cards.json, loaded once at startup and shared by all rooms (read-only).</summary>
    public sealed class GameContent
    {
        public GameContent(Board board, GameRules rules, IReadOnlyList<Card> cards)
        {
            Board = board;
            Rules = rules;
            Cards = cards;
        }

        /// <summary>The config files as text (what the lobby editor shows).</summary>
        public string BoardJson { get; set; } = string.Empty;
        public string CardsJson { get; set; } = string.Empty;
        public string RulesJson { get; set; } = string.Empty;

        public Board Board { get; }
        public GameRules Rules { get; }
        public IReadOnlyList<Card> Cards { get; }

        /// <summary>The cards of one deck (see DeckNames), in the order of cards.json.</summary>
        public IReadOnlyList<Card> CardsOfDeck(string deckName)
        {
            List<Card> result = new List<Card>();
            foreach (Card card in Cards)
            {
                if (card.DeckName == deckName)
                {
                    result.Add(card);
                }
            }
            return result;
        }

        public static GameContent Load(string directory)
        {
            Board board = BoardLoader.LoadFromFile(Path.Combine(directory, "board.json"));
            GameRules rules = GameRulesLoader.LoadFromFile(Path.Combine(directory, "rules.json"));
            IReadOnlyList<Card> cards = CardLoader.LoadFromFile(Path.Combine(directory, "cards.json"));
            GameContent content = new GameContent(board, rules, cards);
            content.BoardJson = File.ReadAllText(Path.Combine(directory, "board.json"));
            content.CardsJson = File.ReadAllText(Path.Combine(directory, "cards.json"));
            content.RulesJson = File.ReadAllText(Path.Combine(directory, "rules.json"));
            return content;
        }

        /// <summary>Builds content from JSON text. Throws when the text is not valid or the game would not start with it.</summary>
        public static GameContent FromJson(string boardJson, string cardsJson, string rulesJson)
        {
            Board board = BoardLoader.LoadFromJson(boardJson, false);
            GameRules rules = GameRulesLoader.LoadFromJson(rulesJson);
            IReadOnlyList<Card> cards = CardLoader.LoadFromJson(cardsJson);
            GameContent content = new GameContent(board, rules, cards);
            content.BoardJson = boardJson;
            content.CardsJson = cardsJson;
            content.RulesJson = rulesJson;
            return content;
        }
    }
}
