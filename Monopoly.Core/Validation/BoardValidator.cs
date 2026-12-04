using System.Collections.Generic;
using Monopoly.Core.Config;
using Monopoly.Core.Spaces;

namespace Monopoly.Core.Validation
{
    /// <summary>Checks a board against the layout stored with it (board.json "layout" section).</summary>
    public static class BoardValidator
    {
        public static void Validate(Board board)
        {
            Validate(board, true);
        }

        /// <param name="enforcePriceOrder">False lets a host set any prices (the room's own settings); everything else is still checked.</param>
        public static void Validate(Board board, bool enforcePriceOrder)
        {
            IReadOnlyList<BoardValidationError> errors = GetErrors(board, enforcePriceOrder);
            if (errors.Count > 0)
            {
                throw new BoardValidationException(errors);
            }
        }

        public static IReadOnlyList<BoardValidationError> GetErrors(Board board)
        {
            return GetErrors(board, true);
        }

        public static IReadOnlyList<BoardValidationError> GetErrors(Board board, bool enforcePriceOrder)
        {
            List<BoardValidationError> errors = new List<BoardValidationError>();
            BoardLayout layout = board.Layout;

            if (board.Count != layout.SpaceCount)
            {
                errors.Add(new BoardValidationError(BoardValidationErrorCode.WrongSpaceCount,
                    "Board has " + board.Count + " spaces, expected " + layout.SpaceCount + "."));
                return errors;
            }

            CheckLayout(board, errors);
            if (errors.Count > 0)
            {
                return errors;
            }

            CheckIndices(board, errors);
            CheckCorners(board, errors);
            CheckRailroads(board, errors);
            if (enforcePriceOrder)
            {
                CheckPrices(board, errors);
            }
            CheckPropertiesPerSide(board, errors);
            CheckRentTables(board, errors);
            return errors;
        }

        private static void CheckLayout(Board board, List<BoardValidationError> errors)
        {
            BoardLayout layout = board.Layout;
            HashSet<int> corners = new HashSet<int>();

            foreach (KeyValuePair<string, int> corner in layout.CornerIndices)
            {
                if (corner.Value < 0 || corner.Value >= layout.SpaceCount)
                {
                    errors.Add(new BoardValidationError(BoardValidationErrorCode.InvalidLayout,
                        "Layout corner '" + corner.Key + "' has index " + corner.Value + " outside the board."));
                }
                else if (!corners.Add(corner.Value))
                {
                    errors.Add(new BoardValidationError(BoardValidationErrorCode.InvalidLayout,
                        "Layout has two corners with index " + corner.Value + "."));
                }
            }

            foreach (int railroadIndex in layout.RailroadIndices)
            {
                if (railroadIndex < 0 || railroadIndex >= layout.SpaceCount)
                {
                    errors.Add(new BoardValidationError(BoardValidationErrorCode.InvalidLayout,
                        "Layout railroad index " + railroadIndex + " is outside the board."));
                }
                else if (corners.Contains(railroadIndex))
                {
                    errors.Add(new BoardValidationError(BoardValidationErrorCode.InvalidLayout,
                        "Layout railroad index " + railroadIndex + " is also a corner."));
                }
            }

            if (layout.PropertiesPerSide.Count != layout.CornerIndices.Count)
            {
                errors.Add(new BoardValidationError(BoardValidationErrorCode.InvalidLayout,
                    "Layout has " + layout.CornerIndices.Count + " corners but " +
                    layout.PropertiesPerSide.Count + " side property counts."));
            }
        }

        private static void CheckIndices(Board board, List<BoardValidationError> errors)
        {
            for (int position = 0; position < board.Count; position++)
            {
                Space space = board[position];
                if (space.Index != position)
                {
                    errors.Add(new BoardValidationError(BoardValidationErrorCode.IndexMismatch,
                        "Space at position " + position + " ('" + space.Name + "') declares index " + space.Index + "."));
                }
            }
        }

        private static void CheckCorners(Board board, List<BoardValidationError> errors)
        {
            foreach (KeyValuePair<string, int> corner in board.Layout.CornerIndices)
            {
                Space space = board[corner.Value];
                if (space.TypeName != corner.Key)
                {
                    errors.Add(new BoardValidationError(BoardValidationErrorCode.WrongCornerType,
                        "Corner " + corner.Value + " must be of type '" + corner.Key +
                        "' but is '" + space.TypeName + "' ('" + space.Name + "')."));
                }
            }
        }

        private static void CheckRailroads(Board board, List<BoardValidationError> errors)
        {
            HashSet<int> expected = new HashSet<int>(board.Layout.RailroadIndices);

            for (int index = 0; index < board.Count; index++)
            {
                bool isRailroad = board[index].TypeName == SpaceTypeNames.Railroad;
                bool shouldBeRailroad = expected.Contains(index);

                if (shouldBeRailroad && !isRailroad)
                {
                    errors.Add(new BoardValidationError(BoardValidationErrorCode.WrongRailroadPosition,
                        "Space " + index + " must be a railroad but is '" + board[index].TypeName + "'."));
                }
                else if (isRailroad && !shouldBeRailroad)
                {
                    errors.Add(new BoardValidationError(BoardValidationErrorCode.WrongRailroadPosition,
                        "Space " + index + " ('" + board[index].Name + "') is a railroad but railroads belong only at the configured indices."));
                }
            }
        }

        /// <summary>Prices of all purchasable spaces must grow strictly with the board index.</summary>
        private static void CheckPrices(Board board, List<BoardValidationError> errors)
        {
            OwnableSpace? previous = null;
            foreach (Space space in board.Spaces)
            {
                OwnableSpace? current = space as OwnableSpace;
                if (current == null)
                {
                    continue;
                }
                if (previous != null && current.Price <= previous.Price)
                {
                    errors.Add(new BoardValidationError(BoardValidationErrorCode.PricesNotIncreasing,
                        "Price " + current.Price + " of space " + current.Index + " ('" + current.Name +
                        "') is not higher than price " + previous.Price + " of space " + previous.Index +
                        " ('" + previous.Name + "')."));
                }
                previous = current;
            }
        }

        /// <summary>Every property needs a rent for each possible number of owned country properties and a positive build cost.</summary>
        private static void CheckRentTables(Board board, List<BoardValidationError> errors)
        {
            foreach (Space space in board.Spaces)
            {
                PropertySpace? property = space as PropertySpace;
                if (property == null)
                {
                    continue;
                }

                int countrySize = board.GetPropertiesOfCountry(property.Country).Count;
                if (property.RentByOwnedProperties.Count != countrySize)
                {
                    errors.Add(new BoardValidationError(BoardValidationErrorCode.InvalidRentTable,
                        "Property " + property.Index + " ('" + property.Name + "') has " + property.RentByOwnedProperties.Count +
                        " entries in rentByOwnedProperties but its country '" + property.Country + "' has " + countrySize + " properties."));
                }
                if (property.BuildCost <= 0)
                {
                    errors.Add(new BoardValidationError(BoardValidationErrorCode.InvalidRentTable,
                        "Property " + property.Index + " ('" + property.Name + "') needs a positive buildCost."));
                }
            }
        }

        /// <summary>Sides are the stretches between consecutive corners, in order of corner index.</summary>
        private static void CheckPropertiesPerSide(Board board, List<BoardValidationError> errors)
        {
            List<int> corners = new List<int>(board.Layout.CornerIndices.Values);
            corners.Sort();

            for (int side = 0; side < corners.Count; side++)
            {
                int nextCorner = corners[(side + 1) % corners.Count];
                int properties = 0;
                int index = (corners[side] + 1) % board.Count;
                while (index != nextCorner)
                {
                    if (board[index] is PropertySpace)
                    {
                        properties++;
                    }
                    index = (index + 1) % board.Count;
                }

                int expected = board.Layout.PropertiesPerSide[side];
                if (properties != expected)
                {
                    errors.Add(new BoardValidationError(BoardValidationErrorCode.WrongPropertiesPerSide,
                        "Side " + (side + 1) + " (after corner " + corners[side] + ") has " + properties +
                        " properties, expected " + expected + "."));
                }
            }
        }
    }
}
