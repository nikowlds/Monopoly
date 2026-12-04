namespace Monopoly.Client.ViewModels
{
    /// <summary>How the turn clock looks: the player on turn sees green and then red, the others black and then red.</summary>
    public static class TurnClockStyle
    {
        /// <summary>From this many seconds left the clock turns red.</summary>
        public const int WarningSeconds = 10;

        public const string Green = "#2E7D32";
        public const string Red = "#C62828";
        public const string Black = "#000000";

        public static string ColorFor(bool viewerHasTheTurn, int secondsLeft)
        {
            if (secondsLeft <= WarningSeconds)
            {
                return Red;
            }
            return viewerHasTheTurn ? Green : Black;
        }

        public static string TextFor(int secondsLeft)
        {
            return secondsLeft + " s";
        }
    }
}
