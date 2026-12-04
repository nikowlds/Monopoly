using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Monopoly.Tests.Simulation;
using Xunit;
using Xunit.Abstractions;

namespace Monopoly.Tests
{
    /// <summary>
    /// Plays many whole games with four random-but-legal bots and checks the invariants after every action.
    /// The report goes to simulation-report.txt next to the test assembly (bin\Debug\net10.0).
    /// The number of games can be changed with the environment variable MONOPOLY_SIM_GAMES (default 1000).
    /// </summary>
    public class SimulationTests
    {
        private const int DefaultGames = 1000;
        private const int TimeoutMinutes = 10;

        private readonly ITestOutputHelper _output;

        public SimulationTests(ITestOutputHelper output)
        {
            _output = output;
        }

        [Fact]
        public void RandomGames_KeepEveryInvariant_AndAlwaysEnd()
        {
            int games = ReadGameCount();
            Task<SimulationSummary> run = Task.Run(() => SimulationRunner.RunMany(games, 1));
            if (!run.Wait(TimeSpan.FromMinutes(TimeoutMinutes)))
            {
                Assert.Fail("The simulation did not finish within " + TimeoutMinutes + " minutes (a game hangs).");
            }

            SimulationSummary summary = run.Result;
            string report = summary.BuildReport();
            _output.WriteLine(report);
            string path = Path.Combine(AppContext.BaseDirectory, "simulation-report.txt");
            File.WriteAllText(path, report);

            List<string> findings = summary.Findings;
            Assert.True(findings.Count == 0, "Simulation findings (full report: " + path + "):" + Environment.NewLine +
                string.Join(Environment.NewLine, findings.GetRange(0, Math.Min(10, findings.Count))));
            Assert.Equal(games, summary.FinishedCount);
        }

        [Fact]
        public void TheSameSeed_PlaysTheSameGame()
        {
            SimulationResult first = SimulationRunner.RunOne(7);
            SimulationResult second = SimulationRunner.RunOne(7);

            Assert.Equal(first.Turns, second.Turns);
            Assert.Equal(first.Actions, second.Actions);
            Assert.Equal(first.WinnerId, second.WinnerId);
            Assert.Equal(first.Counters.Count, second.Counters.Count);
            foreach (KeyValuePair<string, int> pair in first.Counters)
            {
                Assert.Equal(pair.Value, second.Counters[pair.Key]);
            }
        }

        [Fact]
        public void AGameWithFourBots_ReallyUsesTheRules()
        {
            // Guards against a simulation that passes because the bots do nothing.
            SimulationSummary summary = SimulationRunner.RunMany(20, 1);

            Assert.Empty(summary.Findings);
            int moved = 0;
            int purchased = 0;
            foreach (SimulationResult result in summary.Results)
            {
                int count;
                if (result.Counters.TryGetValue("PlayerMoved", out count))
                {
                    moved += count;
                }
                if (result.Counters.TryGetValue("PropertyPurchased", out count))
                {
                    purchased += count;
                }
            }
            Assert.True(moved > 500, "The bots hardly moved: " + moved);
            Assert.True(purchased > 50, "The bots hardly bought anything: " + purchased);
        }

        private static int ReadGameCount()
        {
            string? text = Environment.GetEnvironmentVariable("MONOPOLY_SIM_GAMES");
            int games;
            if (!string.IsNullOrEmpty(text) && int.TryParse(text, out games) && games > 0)
            {
                return games;
            }
            return DefaultGames;
        }
    }
}
