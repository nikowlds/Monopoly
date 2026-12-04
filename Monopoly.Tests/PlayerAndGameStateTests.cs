using System;
using System.Linq;
using Monopoly.Core;
using Monopoly.Tests.Helpers;
using Monopoly.Core.Config;
using Xunit;

namespace Monopoly.Tests
{
    public class PlayerAndGameStateTests
    {
        [Fact]
        public void NewPlayer_StartsWithGivenCashAndNoOtherState()
        {
            Player player = new Player("p1", "Ala", 1234);

            Assert.Equal(1234, player.Cash);
            Assert.Equal(0, player.Position);
            Assert.Empty(player.OwnedSpaces);
            Assert.Equal(0, player.GetOutOfJailCards);
            Assert.False(player.IsInJail);
            Assert.Equal(0, player.JailTurnsRemaining);
        }

        [Fact]
        public void Player_RequiresId()
        {
            Assert.Throws<ArgumentException>(() => new Player(" ", "Ala", 100));
        }

        [Fact]
        public void Player_TracksOwnedSpaces()
        {
            Player player = new Player("p1", "Ala", 100);

            player.AddOwnedSpace(5);
            player.AddOwnedSpace(7);

            Assert.Equal(new int[] { 5, 7 }, player.OwnedSpaces.ToArray());
            Assert.True(player.RemoveOwnedSpace(5));
            Assert.False(player.RemoveOwnedSpace(5));
            Assert.Equal(new int[] { 7 }, player.OwnedSpaces.ToArray());
        }

        [Fact]
        public void Player_CannotOwnSameSpaceTwice()
        {
            Player player = new Player("p1", "Ala", 100);
            player.AddOwnedSpace(5);

            Assert.Throws<InvalidOperationException>(() => player.AddOwnedSpace(5));
        }

        [Fact]
        public void GameState_AddsAndFindsPlayers()
        {
            Board board = BoardLoader.LoadFromFile(TestBoards.BoardJsonPath);
            GameState state = new GameState(board);
            Player player = new Player("p1", "Ala", 100);

            state.AddPlayer(player);

            Assert.Same(player, state.FindPlayer("p1"));
            Assert.Null(state.FindPlayer("missing"));
            Assert.Single(state.Players);
        }

        [Fact]
        public void GameState_RejectsDuplicatePlayerId()
        {
            Board board = BoardLoader.LoadFromFile(TestBoards.BoardJsonPath);
            GameState state = new GameState(board);
            state.AddPlayer(new Player("p1", "Ala", 100));

            Assert.Throws<InvalidOperationException>(() => state.AddPlayer(new Player("p1", "Ola", 100)));
        }
    }
}
