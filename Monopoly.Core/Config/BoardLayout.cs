using System.Collections.Generic;

namespace Monopoly.Core.Config
{
    /// <summary>Structural expectations for the board. All values come from board.json.</summary>
    public class BoardLayout
    {
        public int SpaceCount { get; set; }

        /// <summary>Corner space type name (e.g. "Start") to its board index.</summary>
        public Dictionary<string, int> CornerIndices { get; set; } = new Dictionary<string, int>();

        public List<int> RailroadIndices { get; set; } = new List<int>();

        /// <summary>Number of properties on each side, in order of the corners.</summary>
        public List<int> PropertiesPerSide { get; set; } = new List<int>();
    }
}
