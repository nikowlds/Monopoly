using System;
using System.Collections.Generic;
using System.Linq;

namespace Monopoly.Core
{
    /// <summary>Snapshot container: board, players and whose turn it is. Turn logic comes later.</summary>
    public class GameState
    {
        private readonly List<Player> _players = new List<Player>();
        private readonly Dictionary<int, int> _buildingLevels = new Dictionary<int, int>();
        private readonly HashSet<int> _mortgaged = new HashSet<int>();

        public GameState(Board board)
        {
            if (board == null)
            {
                throw new ArgumentNullException(nameof(board));
            }
            Board = board;
        }

        public Board Board { get; }

        public IReadOnlyList<Player> Players
        {
            get { return _players; }
        }

        public int CurrentPlayerIndex { get; set; }

        /// <summary>Players still in the game (not bankrupt), in seating order.</summary>
        public IReadOnlyList<Player> GetActivePlayers()
        {
            List<Player> active = new List<Player>();
            foreach (Player player in _players)
            {
                if (!player.IsBankrupt)
                {
                    active.Add(player);
                }
            }
            return active;
        }

        public void AddPlayer(Player player)
        {
            if (player == null)
            {
                throw new ArgumentNullException(nameof(player));
            }
            if (FindPlayer(player.Id) != null)
            {
                throw new InvalidOperationException("Player id '" + player.Id + "' is already in the game.");
            }
            _players.Add(player);
        }

        /// <summary>The player who owns the space, or null when it is free.</summary>
        public Player? FindOwner(int spaceIndex)
        {
            foreach (Player player in _players)
            {
                if (player.OwnedSpaces.Contains(spaceIndex))
                {
                    return player;
                }
            }
            return null;
        }

        /// <summary>Building level of a property: 0 = none, 1..N = houses, N+1 = hotel (see GameRules.MaxHousesPerProperty).</summary>
        public int GetBuildingLevel(int spaceIndex)
        {
            int level;
            if (_buildingLevels.TryGetValue(spaceIndex, out level))
            {
                return level;
            }
            return 0;
        }

        public void SetBuildingLevel(int spaceIndex, int level)
        {
            if (level < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(level), "Building level cannot be negative.");
            }
            _buildingLevels[spaceIndex] = level;
        }

        /// <summary>True when the space is mortgaged: it earns no rent and cannot be built on or traded.</summary>
        public bool IsMortgaged(int spaceIndex)
        {
            return _mortgaged.Contains(spaceIndex);
        }

        public void SetMortgaged(int spaceIndex, bool mortgaged)
        {
            if (mortgaged)
            {
                _mortgaged.Add(spaceIndex);
            }
            else
            {
                _mortgaged.Remove(spaceIndex);
            }
        }

        /// <summary>The indices of all mortgaged spaces, in ascending order.</summary>
        public IReadOnlyList<int> GetMortgagedSpaces()
        {
            List<int> list = new List<int>(_mortgaged);
            list.Sort();
            return list;
        }

        public Player? FindPlayer(string id)
        {
            foreach (Player player in _players)
            {
                if (player.Id == id)
                {
                    return player;
                }
            }
            return null;
        }
    }
}
