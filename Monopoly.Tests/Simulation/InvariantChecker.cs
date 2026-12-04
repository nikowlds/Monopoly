using System.Collections.Generic;
using Monopoly.Core;
using Monopoly.Core.Cards;
using Monopoly.Core.Config;
using Monopoly.Core.Spaces;
using Monopoly.Core.Turns;

namespace Monopoly.Tests.Simulation
{
    /// <summary>
    /// Rules that must be true after EVERY action of a game, whatever the players did:
    /// one owner per space, buildings only on complete countries, consistent jail state, jail cards conserved,
    /// lost players own nothing, the game is over exactly when one player is left.
    /// </summary>
    public sealed class InvariantChecker
    {
        private readonly GameState _state;
        private readonly GameRules _rules;
        private readonly TurnEngine _engine;
        private readonly CardDeck? _deck;
        private readonly CardDeck? _fundDeck;
        private readonly int _jailIndex;
        private readonly Dictionary<string, List<int>> _countries = new Dictionary<string, List<int>>();
        private readonly int[] _ownerOf;

        public InvariantChecker(GameState state, GameRules rules, TurnEngine engine, CardDeck? deck) : this(state, rules, engine, deck, null)
        {
        }

        public InvariantChecker(GameState state, GameRules rules, TurnEngine engine, CardDeck? deck, CardDeck? fundDeck)
        {
            _state = state;
            _rules = rules;
            _engine = engine;
            _deck = deck;
            _fundDeck = fundDeck;
            _jailIndex = state.Board.Layout.CornerIndices[SpaceTypeNames.Jail];
            _ownerOf = new int[state.Board.Count];

            foreach (Space space in state.Board.Spaces)
            {
                PropertySpace? property = space as PropertySpace;
                if (property == null)
                {
                    continue;
                }
                List<int>? members;
                if (!_countries.TryGetValue(property.Country, out members))
                {
                    members = new List<int>();
                    _countries[property.Country] = members;
                }
                members.Add(property.Index);
            }
        }

        /// <summary>Appends a message for every broken invariant of the current state.</summary>
        public void CheckState(List<string> problems)
        {
            Board board = _state.Board;
            int spaceCount = board.Count;
            for (int i = 0; i < spaceCount; i++)
            {
                _ownerOf[i] = -1;
            }

            int jailCardsHeld = 0;
            int activePlayers = 0;
            IReadOnlyList<Player> players = _state.Players;
            for (int p = 0; p < players.Count; p++)
            {
                Player player = players[p];
                if (!player.IsBankrupt)
                {
                    activePlayers++;
                }

                foreach (int index in player.OwnedSpaces)
                {
                    if (index < 0 || index >= spaceCount)
                    {
                        problems.Add(player.Id + " owns space " + index + ", which is not on the board.");
                        continue;
                    }
                    if (!(board[index] is OwnableSpace))
                    {
                        problems.Add(player.Id + " owns space " + index + ", which cannot be owned.");
                    }
                    if (_ownerOf[index] != -1)
                    {
                        problems.Add("space " + index + " has two owners: " + players[_ownerOf[index]].Id + " and " + player.Id + ".");
                    }
                    _ownerOf[index] = p;
                }

                if (player.Position < 0 || player.Position >= spaceCount)
                {
                    problems.Add(player.Id + " stands on space " + player.Position + ", which is not on the board.");
                }
                if (player.GetOutOfJailCards < 0)
                {
                    problems.Add(player.Id + " has " + player.GetOutOfJailCards + " jail cards.");
                }
                jailCardsHeld += player.GetOutOfJailCards;

                if (player.IsInJail)
                {
                    if (player.Position != _jailIndex)
                    {
                        problems.Add(player.Id + " is in jail but stands on space " + player.Position + ".");
                    }
                    if (player.JailTurnsRemaining < 1)
                    {
                        problems.Add(player.Id + " is in jail with " + player.JailTurnsRemaining + " turns left.");
                    }
                }
                else if (player.JailTurnsRemaining != 0)
                {
                    problems.Add(player.Id + " is free but has " + player.JailTurnsRemaining + " jail turns left.");
                }

                if (player.IsBankrupt)
                {
                    if (player.Cash != 0 || player.OwnedSpaces.Count > 0 || player.GetOutOfJailCards > 0 || player.IsInJail)
                    {
                        problems.Add(player.Id + " has lost but still has cash " + player.Cash + ", " + player.OwnedSpaces.Count +
                            " spaces, " + player.GetOutOfJailCards + " jail cards or is in jail.");
                    }
                }
            }

            CheckBuildings(problems);

            int deckHeld = (_deck != null ? _deck.HeldCards.Count : 0) + (_fundDeck != null ? _fundDeck.HeldCards.Count : 0);
            if (_deck != null && deckHeld != jailCardsHeld)
            {
                problems.Add("players hold " + jailCardsHeld + " jail cards but the decks say " + deckHeld + " are held.");
            }

            if (_engine.IsGameOver)
            {
                if (activePlayers != 1)
                {
                    problems.Add("the game is over but " + activePlayers + " players are still in it.");
                }
                if (_engine.Winner == null || _engine.Winner.IsBankrupt)
                {
                    problems.Add("the game is over but there is no valid winner.");
                }
            }
            else
            {
                if (activePlayers < 2)
                {
                    problems.Add("only " + activePlayers + " player(s) left but the game is not over.");
                }
                if (_engine.CurrentPlayer.IsBankrupt)
                {
                    problems.Add("it is the turn of " + _engine.CurrentPlayer.Id + ", who has lost.");
                }
            }

            int? pending = _engine.PendingPurchaseSpaceIndex;
            if (pending.HasValue)
            {
                int index = pending.Value;
                if (index < 0 || index >= spaceCount || !(board[index] is OwnableSpace))
                {
                    problems.Add("a purchase is offered for space " + index + ", which cannot be bought.");
                }
                else
                {
                    if (_ownerOf[index] != -1)
                    {
                        problems.Add("a purchase is offered for space " + index + ", which already has an owner.");
                    }
                    if (_engine.CurrentPlayer.Position != index)
                    {
                        problems.Add("a purchase is offered for space " + index + " but the player stands on " + _engine.CurrentPlayer.Position + ".");
                    }
                }
            }
        }

        private void CheckBuildings(List<string> problems)
        {
            int maxLevel = _rules.MaxHousesPerProperty + 1;
            for (int index = 0; index < _state.Board.Count; index++)
            {
                int level = _state.GetBuildingLevel(index);
                if (level == 0)
                {
                    continue;
                }
                PropertySpace? property = _state.Board[index] as PropertySpace;
                if (property == null)
                {
                    problems.Add("space " + index + " has building level " + level + " but is not a property.");
                    continue;
                }
                if (level < 0 || level > maxLevel)
                {
                    problems.Add("space " + index + " has building level " + level + " (allowed 0.." + maxLevel + ").");
                }
                int owner = _ownerOf[index];
                if (owner == -1)
                {
                    problems.Add("space " + index + " has buildings (level " + level + ") but no owner.");
                    continue;
                }
                foreach (int sibling in _countries[property.Country])
                {
                    if (_ownerOf[sibling] != owner)
                    {
                        problems.Add("space " + index + " has buildings but its owner does not hold all of '" + property.Country +
                            "' (space " + sibling + " is not theirs).");
                        break;
                    }
                }
            }
        }
    }
}
