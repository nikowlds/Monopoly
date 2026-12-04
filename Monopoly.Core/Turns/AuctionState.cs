using System.Collections.Generic;

namespace Monopoly.Core.Turns
{
    /// <summary>An auction in progress: one space, the highest bid so far and who is still in.</summary>
    public class AuctionState
    {
        public AuctionState(int spaceIndex, int minBid, int minIncrement, IEnumerable<string> participantIds)
        {
            SpaceIndex = spaceIndex;
            MinBid = minBid;
            MinIncrement = minIncrement;
            ParticipantIds = new List<string>(participantIds);
        }

        public int SpaceIndex { get; }
        public int MinBid { get; }
        public int MinIncrement { get; }

        /// <summary>Everybody who may bid (all players who were still in the game when the auction started).</summary>
        public List<string> ParticipantIds { get; }

        /// <summary>Players who gave up. A player who passed cannot bid again.</summary>
        public HashSet<string> PassedIds { get; } = new HashSet<string>();

        /// <summary>0 while nobody has bid.</summary>
        public int HighBid { get; set; }

        public string? HighBidderId { get; set; }

        /// <summary>The lowest amount the next bid may have.</summary>
        public int NextMinimumBid
        {
            get { return HighBidderId == null ? MinBid : HighBid + MinIncrement; }
        }
    }
}
