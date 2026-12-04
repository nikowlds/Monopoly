using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using Monopoly.Core;
using Monopoly.Core.Cards;
using Monopoly.Core.Config;
using Monopoly.Tests.Helpers;

namespace Monopoly.Tests.Simulation
{
    /// <summary>All simulated games together, with a readable report.</summary>
    public sealed class SimulationSummary
    {
        public SimulationSummary(IReadOnlyList<SimulationResult> results)
        {
            Results = results;
        }

        public IReadOnlyList<SimulationResult> Results { get; }

        public List<string> Findings
        {
            get
            {
                List<string> all = new List<string>();
                foreach (SimulationResult result in Results)
                {
                    foreach (string finding in result.Findings)
                    {
                        all.Add(finding);
                    }
                }
                return all;
            }
        }

        public int FinishedCount
        {
            get
            {
                int count = 0;
                foreach (SimulationResult result in Results)
                {
                    if (result.Finished)
                    {
                        count++;
                    }
                }
                return count;
            }
        }

        public string BuildReport()
        {
            int attrition = 0;
            long turns = 0;
            long actions = 0;
            int maxTurns = 0;
            Dictionary<string, int> winners = new Dictionary<string, int>();
            SortedDictionary<string, int> counters = new SortedDictionary<string, int>();
            List<string> notes = new List<string>();
            foreach (SimulationResult result in Results)
            {
                if (result.EndedByAttrition)
                {
                    attrition++;
                }
                turns += result.Turns;
                actions += result.Actions;
                if (result.Turns > maxTurns)
                {
                    maxTurns = result.Turns;
                }
                if (result.Finished)
                {
                    int won;
                    winners.TryGetValue(result.WinnerId, out won);
                    winners[result.WinnerId] = won + 1;
                }
                foreach (KeyValuePair<string, int> pair in result.Counters)
                {
                    int sum;
                    counters.TryGetValue(pair.Key, out sum);
                    counters[pair.Key] = sum + pair.Value;
                }
                foreach (string note in result.Notes)
                {
                    if (notes.Count < 5)
                    {
                        notes.Add(note);
                    }
                }
            }

            int games = Results.Count;
            StringBuilder report = new StringBuilder();
            report.AppendLine("RAPORT SYMULACJI");
            report.AppendLine("Partie: " + games + ", zakończone: " + FinishedCount + ", z naruszeniami: " + CountWithFindings());
            report.AppendLine("Zakończone przez bankructwa z przymusu (gra bardzo długa): " + attrition);
            if (games > 0)
            {
                report.AppendLine("Średnio tur na partię: " + (turns / games) + ", najdłuższa: " + maxTurns + ", średnio akcji: " + (actions / games));
            }
            report.Append("Zwycięzcy: ");
            foreach (KeyValuePair<string, int> pair in winners)
            {
                report.Append(pair.Key + "=" + pair.Value + " ");
            }
            report.AppendLine();
            report.AppendLine();
            report.AppendLine("POKRYCIE (ile razy wystąpiło zdarzenie we wszystkich partiach):");
            foreach (KeyValuePair<string, int> pair in counters)
            {
                report.AppendLine("  " + pair.Key + ": " + pair.Value);
            }

            if (notes.Count > 0)
            {
                report.AppendLine();
                report.AppendLine("DO DECYZJI (nie błąd):");
                foreach (string note in notes)
                {
                    report.AppendLine("  " + note);
                }
            }

            List<string> findings = Findings;
            report.AppendLine();
            report.AppendLine("NARUSZENIA: " + findings.Count);
            int shown = 0;
            foreach (string finding in findings)
            {
                report.AppendLine("  " + finding);
                shown++;
                if (shown >= 30)
                {
                    report.AppendLine("  ... i kolejne (uruchom pojedynczą partię z danym seedem).");
                    break;
                }
            }
            return report.ToString();
        }

        private int CountWithFindings()
        {
            int count = 0;
            foreach (SimulationResult result in Results)
            {
                if (result.Findings.Count > 0)
                {
                    count++;
                }
            }
            return count;
        }
    }

    public static class SimulationRunner
    {
        /// <summary>Plays games with seeds firstSeed .. firstSeed + games - 1, in parallel. Each game is independent and repeatable.</summary>
        public static SimulationSummary RunMany(int games, int firstSeed)
        {
            Board board = BoardLoader.LoadFromFile(TestBoards.BoardJsonPath);
            GameRules rules = GameRulesLoader.LoadFromFile(TestBoards.RulesJsonPath);
            IReadOnlyList<Card> cards = CardLoader.LoadFromFile(TestBoards.CardsJsonPath);

            SimulationResult[] results = new SimulationResult[games];
            Parallel.For(0, games, delegate (int i)
            {
                results[i] = RunOne(firstSeed + i, board, rules, cards);
            });
            return new SimulationSummary(results);
        }

        public static SimulationResult RunOne(int seed)
        {
            Board board = BoardLoader.LoadFromFile(TestBoards.BoardJsonPath);
            GameRules rules = GameRulesLoader.LoadFromFile(TestBoards.RulesJsonPath);
            IReadOnlyList<Card> cards = CardLoader.LoadFromFile(TestBoards.CardsJsonPath);
            return RunOne(seed, board, rules, cards);
        }

        private static SimulationResult RunOne(int seed, Board board, GameRules rules, IReadOnlyList<Card> cards)
        {
            try
            {
                SimulatedGame game = new SimulatedGame(seed, board, rules, cards);
                return game.Run();
            }
            catch (Exception ex)
            {
                SimulationResult failed = new SimulationResult();
                failed.Seed = seed;
                failed.Findings.Add("seed " + seed + ": the game could not be set up: " + ex.GetType().Name + ": " + ex.Message);
                return failed;
            }
        }
    }
}
