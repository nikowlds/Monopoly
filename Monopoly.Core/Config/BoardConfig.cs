using System.Collections.Generic;

namespace Monopoly.Core.Config
{
    /// <summary>Whole content of board.json.</summary>
    public class BoardConfig
    {
        public BoardLayout Layout { get; set; } = new BoardLayout();
        public List<SpaceData> Spaces { get; set; } = new List<SpaceData>();
    }
}
