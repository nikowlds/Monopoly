namespace Monopoly.Client.ViewModels
{
    /// <summary>Pawn diameters on the board: one pawn on a space is big, more pawns on the same space are smaller.</summary>
    public static class PawnSizes
    {
        public static double ForCount(int pawnsOnSpace)
        {
            if (pawnsOnSpace <= 1)
            {
                return 64;
            }
            if (pawnsOnSpace == 2)
            {
                return 46;
            }
            if (pawnsOnSpace <= 4)
            {
                return 36;
            }
            return 28;
        }
    }
}
