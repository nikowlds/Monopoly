using System;
using System.IO;
using Monopoly.Core;
using Monopoly.Core.Config;

namespace Monopoly.Tests.Helpers
{
    public static class TestBoards
    {
        public static string BoardJsonPath
        {
            get { return Path.Combine(AppContext.BaseDirectory, "config", "board.json"); }
        }

        public static string CardsJsonPath
        {
            get { return Path.Combine(AppContext.BaseDirectory, "config", "cards.json"); }
        }

        public static string RulesJsonPath
        {
            get { return Path.Combine(AppContext.BaseDirectory, "config", "rules.json"); }
        }

        /// <summary>Fresh copy of the real board.json data, safe to modify in a test.</summary>
        public static BoardConfig LoadConfig()
        {
            return BoardLoader.ReadConfigFromFile(BoardJsonPath);
        }

        public static Board BuildWithoutValidation(BoardConfig config)
        {
            return BoardLoader.Build(config);
        }
    }
}
