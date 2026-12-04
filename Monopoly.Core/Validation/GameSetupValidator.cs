using System.Collections.Generic;
using Monopoly.Core.Config;
using Monopoly.Core.Spaces;

namespace Monopoly.Core.Validation
{
    /// <summary>Checks that the board and the rules agree with each other (table lengths that depend on both).</summary>
    public static class GameSetupValidator
    {
        public static void Validate(Board board, GameRules rules)
        {
            IReadOnlyList<string> problems = GetProblems(board, rules);
            if (problems.Count > 0)
            {
                throw new GameSetupException(problems);
            }
        }

        public static IReadOnlyList<string> GetProblems(Board board, GameRules rules)
        {
            List<string> problems = new List<string>();
            int railroads = 0;
            int expectedBuildingLevels = rules.MaxHousesPerProperty + 1;

            foreach (Space space in board.Spaces)
            {
                if (space is RailroadSpace)
                {
                    railroads++;
                }

                PropertySpace? property = space as PropertySpace;
                if (property != null && property.RentByBuildings.Count != expectedBuildingLevels)
                {
                    problems.Add("Property " + property.Index + " ('" + property.Name + "') has " +
                        property.RentByBuildings.Count + " entries in rentByBuildings, expected " +
                        expectedBuildingLevels + " (maxHousesPerProperty + hotel).");
                }
            }

            if (rules.RailroadRents.Count != railroads)
            {
                problems.Add("rules.railroadRents has " + rules.RailroadRents.Count +
                    " entries but the board has " + railroads + " railroads.");
            }
            return problems;
        }
    }
}
