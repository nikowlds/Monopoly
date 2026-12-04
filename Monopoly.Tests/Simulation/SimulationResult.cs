using System.Collections.Generic;

namespace Monopoly.Tests.Simulation
{
    /// <summary>The outcome of one simulated game.</summary>
    public sealed class SimulationResult
    {
        public int Seed { get; set; }

        /// <summary>True when the engine reported the game as over (one player left).</summary>
        public bool Finished { get; set; }

        /// <summary>True when the bots had to press the bankruptcy button to end a very long game.</summary>
        public bool EndedByAttrition { get; set; }

        public int Turns { get; set; }
        public int Actions { get; set; }
        public string WinnerId { get; set; } = string.Empty;

        /// <summary>Broken invariants, rejected legal actions, exceptions, hangs. Empty means the game is clean.</summary>
        public List<string> Findings { get; } = new List<string>();

        /// <summary>Things that are not failures but need a decision (see docs/SPEC_COMPLIANCE.md).</summary>
        public List<string> Notes { get; } = new List<string>();

        /// <summary>How often each kind of event happened (coverage of the simulation).</summary>
        public Dictionary<string, int> Counters { get; } = new Dictionary<string, int>();
    }
}
