using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Monopoly.Core.Config
{
    /// <summary>Reads rules.json into GameRules and rejects nonsense values.</summary>
    public static class GameRulesLoader
    {
        private const int PercentMax = 100;

        // A game needs at least two players; the actual limits come from rules.json.
        private const int MinPlayersFloor = 2;

        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
            Converters = { new JsonStringEnumConverter() }
        };

        public static GameRules LoadFromFile(string path)
        {
            if (!File.Exists(path))
            {
                throw new RulesLoadException("Rules file not found: " + path);
            }
            return LoadFromJson(File.ReadAllText(path));
        }

        public static GameRules LoadFromJson(string json)
        {
            GameRules? rules;
            try
            {
                rules = JsonSerializer.Deserialize<GameRules>(json, JsonOptions);
            }
            catch (JsonException ex)
            {
                throw new RulesLoadException("Rules JSON is invalid: " + ex.Message, ex);
            }

            if (rules == null)
            {
                throw new RulesLoadException("Rules JSON is empty.");
            }
            Validate(rules);
            return rules;
        }

        private static void Validate(GameRules rules)
        {
            RequirePositive("diceSides", rules.DiceSides);
            RequirePositive("tripleDoubleLimit", rules.TripleDoubleLimit);
            RequirePositive("jailTurnsFromGoToJailSpace", rules.JailTurnsFromGoToJailSpace);
            RequirePositive("jailTurnsFromTripleDouble", rules.JailTurnsFromTripleDouble);
            RequireNotNegative("startBonus", rules.StartBonus);
            RequireNotNegative("jailFine", rules.JailFine);
            RequireNotNegative("startingCash", rules.StartingCash);
            RequirePositive("maxHousesPerProperty", rules.MaxHousesPerProperty);
            RequirePercent("sellRefundPercent", rules.SellRefundPercent);
            RequirePositive("hotelCostMultiplier", rules.HotelCostMultiplier);
            RequirePercent("mortgagePercent", rules.MortgagePercent);
            RequireNotNegative("mortgageInterestPercent", rules.MortgageInterestPercent);
            RequirePositive("auctionMinBid", rules.AuctionMinBid);
            RequirePositive("auctionMinIncrement", rules.AuctionMinIncrement);
            RequireNotNegative("auctionSeconds", rules.AuctionSeconds);
            RequireNotNegative("turnTimeLimitSeconds", rules.TurnTimeLimitSeconds);
            RequireNotNegative("disconnectedGraceSeconds", rules.DisconnectedGraceSeconds);
            RequireNotNegative("disconnectedEliminationSeconds", rules.DisconnectedEliminationSeconds);

            if (rules.MinPlayers < MinPlayersFloor)
            {
                throw new RulesLoadException("Rule 'minPlayers' must be at least " + MinPlayersFloor + " (is " + rules.MinPlayers + ").");
            }
            if (rules.MaxPlayers < rules.MinPlayers)
            {
                throw new RulesLoadException("Rule 'maxPlayers' (" + rules.MaxPlayers + ") must not be lower than 'minPlayers' (" + rules.MinPlayers + ").");
            }

            if (rules.RailroadRents == null || rules.RailroadRents.Count == 0)
            {
                throw new RulesLoadException("Rule 'railroadRents' must list at least one rent.");
            }
            foreach (int rent in rules.RailroadRents)
            {
                RequireNotNegative("railroadRents entry", rent);
            }

            if (rules.UtilityRent == null)
            {
                throw new RulesLoadException("Rule 'utilityRent' is missing.");
            }
            RequireNotNegative("utilityRent.oneOwned", rules.UtilityRent.OneOwned);
            RequireNotNegative("utilityRent.bothOwned", rules.UtilityRent.BothOwned);
            RequireNotNegative("utilityRent.perProperty", rules.UtilityRent.PerProperty);
            RequireNotNegative("utilityRent.perHouse", rules.UtilityRent.PerHouse);
            RequireNotNegative("utilityRent.perHotel", rules.UtilityRent.PerHotel);
        }

        private static void RequirePercent(string name, int value)
        {
            if (value < 0 || value > PercentMax)
            {
                throw new RulesLoadException("Rule '" + name + "' must be a percentage between 0 and " + PercentMax + " (is " + value + ").");
            }
        }

        private static void RequirePositive(string name, int value)
        {
            if (value <= 0)
            {
                throw new RulesLoadException("Rule '" + name + "' must be greater than zero (is " + value + ").");
            }
        }

        private static void RequireNotNegative(string name, int value)
        {
            if (value < 0)
            {
                throw new RulesLoadException("Rule '" + name + "' must not be negative (is " + value + ").");
            }
        }
    }
}
