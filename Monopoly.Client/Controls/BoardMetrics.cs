using Avalonia;

namespace Monopoly.Client.Controls
{
    /// <summary>Which edge of the board a space is on. Corners are separate.</summary>
    public enum BoardSide
    {
        Corner,
        Top,
        Right,
        Bottom,
        Left
    }

    /// <summary>
    /// Geometry of the square board, in design units (the whole board is scaled by a Viewbox).
    /// Spaces run clockwise: 0 = top-left corner, 1..9 along the top, 10 = top-right corner,
    /// 11..19 down the right side, 20 = bottom-right corner, 21..29 along the bottom to the left,
    /// 30 = bottom-left corner, 31..39 up the left side.
    /// </summary>
    public static class BoardMetrics
    {
        public const int SpaceCount = 40;
        public const int SpacesPerSide = 10;
        public const int InnerSpacesPerSide = 9;

        /// <summary>Corner spaces are squares of this size.</summary>
        public const double CornerSize = 170;

        /// <summary>The narrow side of an ordinary space (the other side is CornerSize).</summary>
        public const double CellWidth = 112;

        public const double BoardSize = 2 * CornerSize + InnerSpacesPerSide * CellWidth;

        public static BoardSide GetSide(int index)
        {
            int i = Normalize(index);
            if (i % SpacesPerSide == 0)
            {
                return BoardSide.Corner;
            }
            if (i < SpacesPerSide)
            {
                return BoardSide.Top;
            }
            if (i < 2 * SpacesPerSide)
            {
                return BoardSide.Right;
            }
            if (i < 3 * SpacesPerSide)
            {
                return BoardSide.Bottom;
            }
            return BoardSide.Left;
        }

        /// <summary>The rectangle of a space inside the board (0,0 = top-left of the board).</summary>
        public static Rect GetCell(int index)
        {
            int i = Normalize(index);
            double far = BoardSize - CornerSize;

            if (i == 0)
            {
                return new Rect(0, 0, CornerSize, CornerSize);
            }
            if (i < SpacesPerSide)
            {
                return new Rect(CornerSize + (i - 1) * CellWidth, 0, CellWidth, CornerSize);
            }
            if (i == SpacesPerSide)
            {
                return new Rect(far, 0, CornerSize, CornerSize);
            }
            if (i < 2 * SpacesPerSide)
            {
                return new Rect(far, CornerSize + (i - SpacesPerSide - 1) * CellWidth, CornerSize, CellWidth);
            }
            if (i == 2 * SpacesPerSide)
            {
                return new Rect(far, far, CornerSize, CornerSize);
            }
            if (i < 3 * SpacesPerSide)
            {
                return new Rect(far - (i - 2 * SpacesPerSide) * CellWidth, far, CellWidth, CornerSize);
            }
            if (i == 3 * SpacesPerSide)
            {
                return new Rect(0, far, CornerSize, CornerSize);
            }
            return new Rect(0, far - (i - 3 * SpacesPerSide) * CellWidth, CornerSize, CellWidth);
        }

        private static int Normalize(int index)
        {
            return ((index % SpaceCount) + SpaceCount) % SpaceCount;
        }
    }
}
