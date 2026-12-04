using System.Collections.Generic;

namespace Monopoly.Core.Config
{
    /// <summary>Numeric game rules, stored in config/rules.json. Never hardcode these values.</summary>
    public class GameRules
    {
        /// <summary>Fewest players that may start a game (TODO: ustalić).</summary>
        public int MinPlayers { get; set; }

        /// <summary>Most players in one room (TODO: ustalić).</summary>
        public int MaxPlayers { get; set; }

        public int StartingCash { get; set; }

        /// <summary>Paid when a player passes or lands on Start.</summary>
        public int StartBonus { get; set; }

        /// <summary>Paid to leave jail voluntarily.</summary>
        public int JailFine { get; set; }

        /// <summary>Jail turns after landing on the GoToJail space.</summary>
        public int JailTurnsFromGoToJailSpace { get; set; }

        /// <summary>Jail turns after rolling too many doubles in a row.</summary>
        public int JailTurnsFromTripleDouble { get; set; }

        /// <summary>The Nth double in a row sends the player to jail.</summary>
        public int TripleDoubleLimit { get; set; }

        public int DiceSides { get; set; }

        /// <summary>Houses per property before the hotel. The hotel is building level MaxHousesPerProperty + 1.</summary>
        public int MaxHousesPerProperty { get; set; }

        /// <summary>Railroad rent for 1, 2, 3... railroads owned.</summary>
        public List<int> RailroadRents { get; set; } = new List<int>();

        public TaxRoundingMode TaxRounding { get; set; }

        /// <summary>Percent of the purchase price (or building step cost) paid back when selling to the bank.</summary>
        public int SellRefundPercent { get; set; }

        /// <summary>A mortgage pays the owner this percent of the purchase price.</summary>
        public int MortgagePercent { get; set; } = 50;

        /// <summary>Redeeming a mortgage costs the mortgage value plus this percent of it.</summary>
        public int MortgageInterestPercent { get; set; } = 10;

        /// <summary>The hotel costs this many times the price of a house (the hotel is the last building step).</summary>
        public int HotelCostMultiplier { get; set; } = 1;

        /// <summary>The turn ends by itself after the roll when nothing is left to decide (the server turns this on).</summary>
        public bool AutoEndTurn { get; set; }

        /// <summary>Declining to buy a space starts an auction for all players (the server turns this on).</summary>
        public bool AuctionsEnabled { get; set; }

        /// <summary>Lowest first bid in an auction.</summary>
        public int AuctionMinBid { get; set; } = 1;

        /// <summary>A new bid must beat the highest one by at least this much.</summary>
        public int AuctionMinIncrement { get; set; } = 1;

        /// <summary>Seconds without a new bid after which the auction ends (used by the server clock).</summary>
        public int AuctionSeconds { get; set; }

        /// <summary>Seconds a player has for everything after rolling the dice; 0 means no limit (used by the server clock).</summary>
        public int TurnTimeLimitSeconds { get; set; }

        /// <summary>
        /// Seconds a player may stay disconnected before the server decides for them: their turn is skipped and they give up
        /// auctions. 0 means the server waits for the normal clocks (used by the server clock).
        /// </summary>
        public int DisconnectedGraceSeconds { get; set; }

        /// <summary>
        /// Seconds of being disconnected after which the player is thrown out of the game (a bankruptcy). 0 means never.
        /// </summary>
        public int DisconnectedEliminationSeconds { get; set; }

        public UtilityRentRules UtilityRent { get; set; } = new UtilityRentRules();

        public string? Status { get; set; }
    }
}
