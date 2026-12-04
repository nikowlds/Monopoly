using System;
using System.Linq;
using Monopoly.Core;
using Monopoly.Core.Config;
using Monopoly.Core.Spaces;
using Monopoly.Tests.Helpers;
using Xunit;

namespace Monopoly.Tests
{
    public class BoardLoaderTests
    {
        private static readonly string[] ExpectedTypes = new string[]
        {
            "Start", "Property", "Chance", "Property", "Property", "Railroad", "Property", "Chance", "Property", "Tax",
            "Jail", "Property", "Utility", "Property", "Property", "Railroad", "Property", "Chance", "Property", "Property",
            "FreeParking", "Property", "Chance", "Property", "Property", "Railroad", "Property", "Property", "Utility", "Property",
            "GoToJail", "Property", "Chance", "Property", "Chance", "Railroad", "Property", "Chance", "Property", "Property"
        };

        [Fact]
        public void LoadFromFile_Returns40Spaces()
        {
            Board board = BoardLoader.LoadFromFile(TestBoards.BoardJsonPath);

            Assert.Equal(40, board.Count);
        }

        [Fact]
        public void LoadFromFile_SpacesHaveExpectedTypes()
        {
            Board board = BoardLoader.LoadFromFile(TestBoards.BoardJsonPath);

            Assert.Equal(ExpectedTypes.Length, board.Count);
            for (int i = 0; i < board.Count; i++)
            {
                Assert.Equal(ExpectedTypes[i], board[i].TypeName);
            }
        }

        [Fact]
        public void LoadFromFile_SpacesUseExpectedClasses()
        {
            Board board = BoardLoader.LoadFromFile(TestBoards.BoardJsonPath);

            Assert.IsType<StartSpace>(board[0]);
            Assert.IsType<JailSpace>(board[10]);
            Assert.IsType<FreeParkingSpace>(board[20]);
            Assert.IsType<GoToJailSpace>(board[30]);
            Assert.IsType<RailroadSpace>(board[5]);
            Assert.IsType<UtilitySpace>(board[12]);
            Assert.IsType<TaxSpace>(board[9]);
            Assert.IsType<ChanceSpace>(board[2]);
            Assert.Equal("fund", ((ChanceSpace)board[7]).DeckName);
            Assert.IsType<PropertySpace>(board[1]);
        }

        [Fact]
        public void LoadFromFile_HasTwentyTwoPropertiesInTwoOrThreePerCountry()
        {
            Board board = BoardLoader.LoadFromFile(TestBoards.BoardJsonPath);

            var properties = board.Spaces.OfType<PropertySpace>().ToList();
            Assert.Equal(22, properties.Count);

            var groups = properties.GroupBy(p => p.Country).ToList();
            foreach (var group in groups)
            {
                Assert.InRange(group.Count(), 2, 3);
            }
        }

        [Fact]
        public void LoadFromFile_TaxSpaceKeepsPercentFromConfig()
        {
            Board board = BoardLoader.LoadFromFile(TestBoards.BoardJsonPath);

            TaxSpace tax = Assert.IsType<TaxSpace>(board[9]);
            Assert.Equal(10, tax.Percent);
        }

        [Fact]
        public void LoadFromFile_ThrowsWhenFileMissing()
        {
            Assert.Throws<BoardLoadException>(() => BoardLoader.LoadFromFile("does-not-exist.json"));
        }

        [Fact]
        public void LoadFromJson_ThrowsOnInvalidJson()
        {
            Assert.Throws<BoardLoadException>(() => BoardLoader.LoadFromJson("{ not json"));
        }

        [Fact]
        public void Build_ThrowsOnUnknownSpaceType()
        {
            BoardConfig config = TestBoards.LoadConfig();
            config.Spaces[7].Type = "NoSuchType";

            BoardLoadException exception = Assert.Throws<BoardLoadException>(() => BoardLoader.Build(config));

            Assert.Contains("NoSuchType", exception.Message);
        }

        [Fact]
        public void Build_ThrowsWhenPropertyHasNoPrice()
        {
            BoardConfig config = TestBoards.LoadConfig();
            config.Spaces[1].Price = null;

            BoardLoadException exception = Assert.Throws<BoardLoadException>(() => BoardLoader.Build(config));

            Assert.Contains("price", exception.Message);
        }

        [Fact]
        public void Build_ThrowsWhenPropertyHasNoCountry()
        {
            BoardConfig config = TestBoards.LoadConfig();
            config.Spaces[1].Country = null;

            Assert.Throws<BoardLoadException>(() => BoardLoader.Build(config));
        }
    }
}
