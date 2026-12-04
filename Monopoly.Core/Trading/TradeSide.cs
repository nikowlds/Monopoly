using System;
using System.Collections.Generic;

namespace Monopoly.Core.Trading
{
    /// <summary>
    /// What one player gives in a trade: cash, board spaces (properties, railroads, utilities)
    /// and "get out of jail" cards. Any combination, including nothing. Immutable.
    /// </summary>
    public sealed class TradeSide
    {
        private readonly List<int> _spaces;

        public TradeSide(int cash, IEnumerable<int>? spaceIndices, int jailCards)
        {
            Cash = cash;
            JailCards = jailCards;
            _spaces = new List<int>();
            if (spaceIndices != null)
            {
                _spaces.AddRange(spaceIndices);
            }
        }

        public int Cash { get; }

        public int JailCards { get; }

        public IReadOnlyList<int> SpaceIndices
        {
            get { return _spaces; }
        }

        public bool IsEmpty
        {
            get { return Cash == 0 && JailCards == 0 && _spaces.Count == 0; }
        }

        public static TradeSide Nothing
        {
            get { return new TradeSide(0, null, 0); }
        }

        public static TradeSide OfCash(int cash)
        {
            return new TradeSide(cash, null, 0);
        }

        public static TradeSide OfSpaces(params int[] spaceIndices)
        {
            return new TradeSide(0, spaceIndices, 0);
        }

        public static TradeSide OfJailCards(int jailCards)
        {
            return new TradeSide(0, null, jailCards);
        }
    }
}
