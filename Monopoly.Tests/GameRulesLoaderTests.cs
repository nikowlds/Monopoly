using Monopoly.Core.Config;
using Monopoly.Tests.Helpers;
using Xunit;

namespace Monopoly.Tests
{
    public class GameRulesLoaderTests
    {
        [Fact]
        public void LoadFromFile_ReadsAllValuesFromRulesJson()
        {
            GameRules rules = GameRulesLoader.LoadFromFile(TestBoards.RulesJsonPath);

            Assert.True(rules.StartingCash > 0);
            Assert.True(rules.StartBonus > 0);
            Assert.True(rules.JailFine > 0);
            Assert.True(rules.DiceSides > 0);
            Assert.True(rules.TripleDoubleLimit > 0);
        }

        [Fact]
        public void LoadFromFile_JailLengthsMatchSpecification()
        {
            GameRules rules = GameRulesLoader.LoadFromFile(TestBoards.RulesJsonPath);

            Assert.Equal(2, rules.JailTurnsFromGoToJailSpace);
            Assert.Equal(3, rules.JailTurnsFromTripleDouble);
            Assert.Equal(3, rules.TripleDoubleLimit);
        }

        [Fact]
        public void LoadFromFile_ThrowsWhenFileMissing()
        {
            Assert.Throws<RulesLoadException>(() => GameRulesLoader.LoadFromFile("missing-rules.json"));
        }

        [Fact]
        public void LoadFromJson_ThrowsOnInvalidJson()
        {
            Assert.Throws<RulesLoadException>(() => GameRulesLoader.LoadFromJson("{ not json"));
        }

        [Fact]
        public void LoadFromJson_ThrowsOnNonPositiveDiceSides()
        {
            string json = "{ \"startingCash\": 1, \"startBonus\": 1, \"jailFine\": 1, \"jailTurnsFromGoToJailSpace\": 2, " +
                          "\"jailTurnsFromTripleDouble\": 3, \"tripleDoubleLimit\": 3, \"diceSides\": 0 }";

            RulesLoadException exception = Assert.Throws<RulesLoadException>(() => GameRulesLoader.LoadFromJson(json));

            Assert.Contains("diceSides", exception.Message);
        }

        [Fact]
        public void LoadFromJson_ThrowsOnNegativeFine()
        {
            string json = "{ \"startingCash\": 1, \"startBonus\": 1, \"jailFine\": -5, \"jailTurnsFromGoToJailSpace\": 2, " +
                          "\"jailTurnsFromTripleDouble\": 3, \"tripleDoubleLimit\": 3, \"diceSides\": 6 }";

            RulesLoadException exception = Assert.Throws<RulesLoadException>(() => GameRulesLoader.LoadFromJson(json));

            Assert.Contains("jailFine", exception.Message);
        }
    }
}
