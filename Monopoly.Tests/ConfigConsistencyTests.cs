using System.Collections.Generic;
using System.Linq;
using Monopoly.Core;
using Monopoly.Core.Config;
using Monopoly.Core.Turns;
using Monopoly.Core.Validation;
using Monopoly.Tests.Helpers;
using Xunit;

namespace Monopoly.Tests
{
    public class ConfigConsistencyTests
    {
        private const string BaseRulesJson =
            "{ \"minPlayers\": 2, \"maxPlayers\": 6, \"startingCash\": 1, \"startBonus\": 1, \"jailFine\": 1, \"jailTurnsFromGoToJailSpace\": 2, " +
            "\"jailTurnsFromTripleDouble\": 3, \"tripleDoubleLimit\": 3, \"diceSides\": 6, " +
            "\"maxHousesPerProperty\": 4, \"railroadRents\": [1, 2, 3, 4], " +
            "\"utilityRent\": { \"oneOwned\": 1, \"bothOwned\": 2, \"perProperty\": 0, \"perHouse\": 0, \"perHotel\": 0 }";

        // ---------- board rent tables ----------

        [Fact]
        public void RentTableWithWrongLength_IsRejectedByBoardValidator()
        {
            BoardConfig config = TestBoards.LoadConfig();
            config.Spaces[1].RentByOwnedProperties!.RemoveAt(0);
            Board board = TestBoards.BuildWithoutValidation(config);

            BoardValidationException ex = Assert.Throws<BoardValidationException>(() => BoardValidator.Validate(board));

            Assert.Contains(ex.Errors, e => e.Code == BoardValidationErrorCode.InvalidRentTable);
        }

        [Fact]
        public void MissingBuildCost_IsRejectedByBoardValidator()
        {
            BoardConfig config = TestBoards.LoadConfig();
            config.Spaces[3].BuildCost = null;
            Board board = TestBoards.BuildWithoutValidation(config);

            BoardValidationException ex = Assert.Throws<BoardValidationException>(() => BoardValidator.Validate(board));

            Assert.Contains(ex.Errors, e => e.Code == BoardValidationErrorCode.InvalidRentTable);
        }

        [Fact]
        public void Board_IsStillValidWithPropertyTablesFromConfig()
        {
            Board board = BoardLoader.LoadFromFile(TestBoards.BoardJsonPath);

            Assert.Empty(BoardValidator.GetErrors(board));
        }

        // ---------- board + rules ----------

        [Fact]
        public void ConfigFiles_FitTogether()
        {
            Board board = BoardLoader.LoadFromFile(TestBoards.BoardJsonPath);
            GameRules rules = GameRulesLoader.LoadFromFile(TestBoards.RulesJsonPath);

            Assert.Empty(GameSetupValidator.GetProblems(board, rules));
        }

        [Fact]
        public void WrongNumberOfBuildingLevels_IsRejected()
        {
            Board board = BoardLoader.LoadFromFile(TestBoards.BoardJsonPath);
            GameRules rules = GameRulesLoader.LoadFromFile(TestBoards.RulesJsonPath);
            rules.MaxHousesPerProperty = rules.MaxHousesPerProperty + 1;

            GameSetupException ex = Assert.Throws<GameSetupException>(() => GameSetupValidator.Validate(board, rules));

            Assert.Contains("rentByBuildings", ex.Message);
        }

        [Fact]
        public void WrongNumberOfRailroadRents_IsRejected()
        {
            Board board = BoardLoader.LoadFromFile(TestBoards.BoardJsonPath);
            GameRules rules = GameRulesLoader.LoadFromFile(TestBoards.RulesJsonPath);
            rules.RailroadRents.RemoveAt(rules.RailroadRents.Count - 1);

            GameSetupException ex = Assert.Throws<GameSetupException>(() => GameSetupValidator.Validate(board, rules));

            Assert.Contains("railroadRents", ex.Message);
        }

        [Fact]
        public void TurnEngine_RefusesInconsistentSetup()
        {
            Board board = BoardLoader.LoadFromFile(TestBoards.BoardJsonPath);
            GameRules rules = GameRulesLoader.LoadFromFile(TestBoards.RulesJsonPath);
            rules.RailroadRents.Clear();
            GameState state = new GameState(board);
            state.AddPlayer(new Player("p1", "Ala", 100));

            Assert.Throws<GameSetupException>(() => new TurnEngine(state, new FakeDice(), rules));
        }

        // ---------- rules.json: new values ----------

        [Fact]
        public void RulesFile_HasTheNewValues()
        {
            GameRules rules = GameRulesLoader.LoadFromFile(TestBoards.RulesJsonPath);

            Assert.True(rules.MaxHousesPerProperty > 0);
            Assert.NotEmpty(rules.RailroadRents);
            Assert.True(rules.UtilityRent.OneOwned > 0);
            Assert.True(rules.UtilityRent.BothOwned > rules.UtilityRent.OneOwned);
        }

        [Fact]
        public void TaxRounding_DefaultsToDown_AndParsesNames()
        {
            Assert.Equal(TaxRoundingMode.Down, GameRulesLoader.LoadFromJson(BaseRulesJson + " }").TaxRounding);
            Assert.Equal(TaxRoundingMode.Up, GameRulesLoader.LoadFromJson(BaseRulesJson + ", \"taxRounding\": \"Up\" }").TaxRounding);
            Assert.Equal(TaxRoundingMode.Nearest, GameRulesLoader.LoadFromJson(BaseRulesJson + ", \"taxRounding\": \"nearest\" }").TaxRounding);
        }

        [Fact]
        public void UnknownTaxRounding_IsRejected()
        {
            Assert.Throws<RulesLoadException>(() =>
                GameRulesLoader.LoadFromJson(BaseRulesJson + ", \"taxRounding\": \"Sideways\" }"));
        }

        [Fact]
        public void MissingMaxHouses_IsRejected()
        {
            string json = BaseRulesJson.Replace("\"maxHousesPerProperty\": 4, ", "") + " }";

            RulesLoadException ex = Assert.Throws<RulesLoadException>(() => GameRulesLoader.LoadFromJson(json));

            Assert.Contains("maxHousesPerProperty", ex.Message);
        }

        [Fact]
        public void EmptyRailroadRents_AreRejected()
        {
            string json = BaseRulesJson.Replace("[1, 2, 3, 4]", "[]") + " }";

            Assert.Throws<RulesLoadException>(() => GameRulesLoader.LoadFromJson(json));
        }

        [Fact]
        public void NegativeUtilityRent_IsRejected()
        {
            string json = BaseRulesJson.Replace("\"perHouse\": 0", "\"perHouse\": -1") + " }";

            RulesLoadException ex = Assert.Throws<RulesLoadException>(() => GameRulesLoader.LoadFromJson(json));

            Assert.Contains("perHouse", ex.Message);
        }
    }
}
