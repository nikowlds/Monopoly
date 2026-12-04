using System;
using Monopoly.Core;
using Monopoly.Core.Config;
using Monopoly.Core.Validation;
using Monopoly.Tests.Helpers;
using Xunit;

namespace Monopoly.Tests
{
    public class BoardValidatorTests
    {
        private static BoardValidationException ValidateAndCatch(BoardConfig config)
        {
            Board board = TestBoards.BuildWithoutValidation(config);
            return Assert.Throws<BoardValidationException>(() => BoardValidator.Validate(board));
        }

        private static void AssertHasError(BoardValidationException exception, BoardValidationErrorCode code)
        {
            Assert.Contains(exception.Errors, e => e.Code == code);
        }

        [Fact]
        public void ValidBoard_PassesValidation()
        {
            Board board = TestBoards.BuildWithoutValidation(TestBoards.LoadConfig());

            BoardValidator.Validate(board);

            Assert.Empty(BoardValidator.GetErrors(board));
        }

        [Fact]
        public void TooFewSpaces_IsRejected()
        {
            BoardConfig config = TestBoards.LoadConfig();
            config.Spaces.RemoveAt(config.Spaces.Count - 1);

            BoardValidationException exception = ValidateAndCatch(config);

            AssertHasError(exception, BoardValidationErrorCode.WrongSpaceCount);
        }

        [Fact]
        public void TooManySpaces_IsRejected()
        {
            BoardConfig config = TestBoards.LoadConfig();
            SpaceData extra = new SpaceData { Index = config.Spaces.Count, Type = "Placeholder", Name = "Extra" };
            config.Spaces.Add(extra);

            BoardValidationException exception = ValidateAndCatch(config);

            AssertHasError(exception, BoardValidationErrorCode.WrongSpaceCount);
        }

        [Fact]
        public void WrongSpaceCount_MessageIsReadable()
        {
            BoardConfig config = TestBoards.LoadConfig();
            config.Spaces.RemoveAt(0);

            BoardValidationException exception = ValidateAndCatch(config);

            Assert.Contains("39", exception.Message);
            Assert.Contains("40", exception.Message);
            Assert.Contains("WrongSpaceCount", exception.Message);
        }

        [Fact]
        public void CornerOfWrongType_IsRejected()
        {
            BoardConfig config = TestBoards.LoadConfig();
            config.Spaces[10].Type = "Placeholder";

            BoardValidationException exception = ValidateAndCatch(config);

            AssertHasError(exception, BoardValidationErrorCode.WrongCornerType);
            Assert.Contains("Corner 10", exception.Message);
        }

        [Fact]
        public void MissingRailroad_IsRejected()
        {
            BoardConfig config = TestBoards.LoadConfig();
            config.Spaces[15].Type = "Placeholder";

            BoardValidationException exception = ValidateAndCatch(config);

            AssertHasError(exception, BoardValidationErrorCode.WrongRailroadPosition);
            Assert.Contains("Space 15", exception.Message);
        }

        [Fact]
        public void RailroadOnWrongIndex_IsRejected()
        {
            BoardConfig config = TestBoards.LoadConfig();
            config.Spaces[7].Type = "Railroad";
            config.Spaces[7].Price = 1000;

            BoardValidationException exception = ValidateAndCatch(config);

            AssertHasError(exception, BoardValidationErrorCode.WrongRailroadPosition);
        }

        [Fact]
        public void PriceLowerThanPreviousSpace_IsRejected()
        {
            BoardConfig config = TestBoards.LoadConfig();
            config.Spaces[3].Price = 1;

            BoardValidationException exception = ValidateAndCatch(config);

            AssertHasError(exception, BoardValidationErrorCode.PricesNotIncreasing);
        }

        [Fact]
        public void PriceOrder_IsNotEnforcedForARoomsOwnSettings()
        {
            BoardConfig config = TestBoards.LoadConfig();
            config.Spaces[3].Price = 1;
            Board board = TestBoards.BuildWithoutValidation(config);

            BoardValidator.Validate(board, false);

            Assert.NotEmpty(BoardValidator.GetErrors(board, true));
            Assert.Empty(BoardValidator.GetErrors(board, false));
        }

        [Fact]
        public void LoadFromJson_WithoutPriceOrder_AcceptsAnyPricesButStillChecksTheRest()
        {
            string json = System.IO.File.ReadAllText(TestBoards.BoardJsonPath);
            string cheap = System.Text.RegularExpressions.Regex.Replace(json, "\"price\"\\s*:\\s*\\d+", "\"price\": 100");

            Assert.NotNull(BoardLoader.LoadFromJson(cheap, false));
            Assert.Throws<BoardValidationException>(() => BoardLoader.LoadFromJson(cheap));
        }

        [Fact]
        public void PriceEqualToPreviousSpace_IsRejected()
        {
            BoardConfig config = TestBoards.LoadConfig();
            config.Spaces[4].Price = config.Spaces[3].Price;

            BoardValidationException exception = ValidateAndCatch(config);

            AssertHasError(exception, BoardValidationErrorCode.PricesNotIncreasing);
        }

        [Fact]
        public void SideWithTooFewProperties_IsRejected()
        {
            BoardConfig config = TestBoards.LoadConfig();
            config.Spaces[1].Type = "Placeholder";

            BoardValidationException exception = ValidateAndCatch(config);

            AssertHasError(exception, BoardValidationErrorCode.WrongPropertiesPerSide);
            Assert.Contains("Side 1", exception.Message);
        }

        [Fact]
        public void SideWithTooManyProperties_IsRejected()
        {
            BoardConfig config = TestBoards.LoadConfig();
            config.Spaces[7].Type = "Property";
            config.Spaces[7].Price = 1000;
            config.Spaces[7].Country = "Kraj 1";

            BoardValidationException exception = ValidateAndCatch(config);

            AssertHasError(exception, BoardValidationErrorCode.WrongPropertiesPerSide);
        }

        [Fact]
        public void SpaceIndexNotMatchingPosition_IsRejected()
        {
            BoardConfig config = TestBoards.LoadConfig();
            config.Spaces[3].Index = 99;

            BoardValidationException exception = ValidateAndCatch(config);

            AssertHasError(exception, BoardValidationErrorCode.IndexMismatch);
        }

        [Fact]
        public void LayoutCornerOutsideBoard_IsRejected()
        {
            BoardConfig config = TestBoards.LoadConfig();
            config.Layout.CornerIndices["Jail"] = 100;

            BoardValidationException exception = ValidateAndCatch(config);

            AssertHasError(exception, BoardValidationErrorCode.InvalidLayout);
        }

        [Fact]
        public void SeveralProblems_AreAllReported()
        {
            BoardConfig config = TestBoards.LoadConfig();
            config.Spaces[20].Type = "Placeholder";
            config.Spaces[3].Price = 1;

            BoardValidationException exception = ValidateAndCatch(config);

            AssertHasError(exception, BoardValidationErrorCode.WrongCornerType);
            AssertHasError(exception, BoardValidationErrorCode.PricesNotIncreasing);
        }
    }
}
