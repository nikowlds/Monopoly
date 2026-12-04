using System;
using System.Collections.Generic;

namespace Monopoly.Core
{
    /// <summary>Data of one player. No game rules here.</summary>
    public class Player
    {
        private readonly List<int> _ownedSpaces = new List<int>();

        public Player(string id, string name, int startingCash)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                throw new ArgumentException("Player id is required.", nameof(id));
            }
            Id = id;
            Name = name;
            Cash = startingCash;
        }

        public string Id { get; }
        public string Name { get; }
        public int Cash { get; set; }
        public int Position { get; set; }

        /// <summary>Number of "get out of jail" cards the player holds.</summary>
        public int GetOutOfJailCards { get; set; }

        public bool IsInJail { get; set; }

        /// <summary>True once the player has lost. Bankrupt players are skipped in the turn order.</summary>
        public bool IsBankrupt { get; set; }

        /// <summary>Turns left to wait in jail. Meaningful only when IsInJail is true.</summary>
        public int JailTurnsRemaining { get; set; }

        /// <summary>Board indices of owned spaces.</summary>
        public IReadOnlyList<int> OwnedSpaces
        {
            get { return _ownedSpaces; }
        }

        public void AddOwnedSpace(int spaceIndex)
        {
            if (_ownedSpaces.Contains(spaceIndex))
            {
                throw new InvalidOperationException("Player " + Id + " already owns space " + spaceIndex + ".");
            }
            _ownedSpaces.Add(spaceIndex);
        }

        public bool RemoveOwnedSpace(int spaceIndex)
        {
            return _ownedSpaces.Remove(spaceIndex);
        }
    }
}
