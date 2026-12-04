using System;
using System.Collections.Generic;
using Monopoly.Core.Config;
using Monopoly.Core.Spaces;

namespace Monopoly.Core
{
    /// <summary>Ordered list of spaces plus the layout it was built for. Does not validate itself; see BoardValidator.</summary>
    public class Board
    {
        private readonly List<Space> _spaces;

        public Board(IEnumerable<Space> spaces, BoardLayout layout)
        {
            if (spaces == null)
            {
                throw new ArgumentNullException(nameof(spaces));
            }
            if (layout == null)
            {
                throw new ArgumentNullException(nameof(layout));
            }
            _spaces = new List<Space>(spaces);
            Layout = layout;
        }

        public BoardLayout Layout { get; }

        public IReadOnlyList<Space> Spaces
        {
            get { return _spaces; }
        }

        public int Count
        {
            get { return _spaces.Count; }
        }

        public Space this[int index]
        {
            get { return _spaces[index]; }
        }

        public IReadOnlyList<PropertySpace> GetPropertiesOfCountry(string country)
        {
            List<PropertySpace> result = new List<PropertySpace>();
            foreach (Space space in _spaces)
            {
                PropertySpace? property = space as PropertySpace;
                if (property != null && property.Country == country)
                {
                    result.Add(property);
                }
            }
            return result;
        }
    }
}
