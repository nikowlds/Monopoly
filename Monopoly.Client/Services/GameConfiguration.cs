using System.IO;
using Monopoly.Core;
using Monopoly.Core.Config;

namespace Monopoly.Client.Services
{
    /// <summary>
    /// board.json and rules.json, read only to DRAW the board (space names, prices, colors) and to read the
    /// number of houses before a hotel. The client never applies game rules; the server decides everything.
    /// </summary>
    public sealed class GameConfiguration
    {
        public GameConfiguration(Board board, GameRules rules)
        {
            Board = board;
            Rules = rules;
        }

        public Board Board { get; }
        public GameRules Rules { get; }

        /// <summary>Builds the configuration from the JSON text the server sends for a room with custom settings.</summary>
        public static GameConfiguration FromJson(string boardJson, string rulesJson)
        {
            Board board = BoardLoader.LoadFromJson(boardJson, false);
            GameRules rules = GameRulesLoader.LoadFromJson(rulesJson);
            return new GameConfiguration(board, rules);
        }

        public static GameConfiguration Load(string directory)
        {
            Board board = BoardLoader.LoadFromFile(Path.Combine(directory, "board.json"));
            GameRules rules = GameRulesLoader.LoadFromFile(Path.Combine(directory, "rules.json"));
            return new GameConfiguration(board, rules);
        }
    }
}
