using System;
using System.Collections.Generic;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using Monopoly.Client.Controls;
using Monopoly.Client.Services;
using Monopoly.Contracts;
using Monopoly.Core;
using Monopoly.Core.Spaces;

namespace Monopoly.Client.ViewModels
{
    /// <summary>The 40 spaces of the board, in board order, built from config/board.json.</summary>
    public sealed class BoardViewModel : ObservableObject
    {
        private readonly List<SpaceViewModel> _spaces = new List<SpaceViewModel>();
        private readonly int _maxHouses;
        private readonly DiceViewModel _dice = new DiceViewModel();
        private readonly CardSlotViewModel _leftCard;
        private readonly CardSlotViewModel _rightCard;
        private readonly Dictionary<string, int> _pawnOverrides = new Dictionary<string, int>();
        private GameStateDto? _lastState;
        private List<PlayerViewModel> _lastPlayers = new List<PlayerViewModel>();

        public BoardViewModel(Board board, int maxHouses, Action<int> openSpace, ClientMedia media)
        {
            _leftCard = new CardSlotViewModel("Szansa", media.ChanceImage);
            _rightCard = new CardSlotViewModel("Fundusz", media.FundImage);
            if (board == null)
            {
                throw new ArgumentNullException(nameof(board));
            }
            if (board.Count != BoardMetrics.SpaceCount)
            {
                throw new InvalidOperationException("Plansza musi mieć " + BoardMetrics.SpaceCount + " pól, a ma " + board.Count + ".");
            }
            _maxHouses = maxHouses;

            Dictionary<string, int> countryOrder = new Dictionary<string, int>();
            int utilitiesSeen = 0;
            for (int index = 0; index < board.Count; index++)
            {
                Space space = board[index];
                IBrush? countryBrush = null;

                PropertySpace? property = space as PropertySpace;
                if (property != null)
                {
                    int order;
                    if (!countryOrder.TryGetValue(property.Country, out order))
                    {
                        order = countryOrder.Count;
                        countryOrder[property.Country] = order;
                    }
                    countryBrush = Palettes.CountryBrush(order);
                }

                int utilityOrdinal = 0;
                if (space is UtilitySpace)
                {
                    utilityOrdinal = utilitiesSeen;
                    utilitiesSeen++;
                }
                SpaceViewModel spaceView = new SpaceViewModel(space, utilityOrdinal, countryBrush);
                spaceView.OpenRequested = openSpace;
                if (spaceView.IsChance)
                {
                    spaceView.DeckImage = media.ChanceImage;
                }
                else if (spaceView.IsFund)
                {
                    spaceView.DeckImage = media.FundImage;
                }
                _spaces.Add(spaceView);
            }
        }

        public IReadOnlyList<SpaceViewModel> Spaces
        {
            get { return _spaces; }
        }

        /// <summary>The two card containers above the title in the middle of the board.</summary>
        public CardSlotViewModel LeftCard
        {
            get { return _leftCard; }
        }

        public CardSlotViewModel RightCard
        {
            get { return _rightCard; }
        }

        /// <summary>The dice shown in the middle of the board.</summary>
        public DiceViewModel Dice
        {
            get { return _dice; }
        }

        /// <summary>Shows owners, buildings and pawns of the given state. Can be called again for every new state.</summary>
        public void Apply(GameStateDto state, IReadOnlyList<PlayerViewModel> players)
        {
            _lastState = state;
            _lastPlayers = new List<PlayerViewModel>(players);

            Dictionary<string, PlayerViewModel> byId = new Dictionary<string, PlayerViewModel>();
            foreach (PlayerViewModel player in players)
            {
                byId[player.Id] = player;
            }

            Dictionary<int, int> levels = new Dictionary<int, int>();
            foreach (BuildingDto building in state.Buildings)
            {
                levels[building.SpaceIndex] = building.Level;
            }

            HashSet<int> mortgaged = new HashSet<int>(state.MortgagedSpaces);
            foreach (SpaceViewModel space in _spaces)
            {
                space.IsMortgaged = mortgaged.Contains(space.Index);
                space.SetOwner(null);
                int level;
                if (!levels.TryGetValue(space.Index, out level))
                {
                    level = 0;
                }
                space.SetBuildings(level, _maxHouses);
            }

            foreach (PlayerStateDto player in state.Players)
            {
                PlayerViewModel? view;
                if (!byId.TryGetValue(player.Id, out view))
                {
                    continue;
                }
                foreach (int spaceIndex in player.OwnedSpaces)
                {
                    if (spaceIndex >= 0 && spaceIndex < _spaces.Count)
                    {
                        _spaces[spaceIndex].SetOwner(view);
                    }
                }
            }

            PlacePawns();
        }

        /// <summary>
        /// Shows a pawn on the given space although the real state says otherwise (the walking animation).
        /// It stays that way until ClearPawnOverrides.
        /// </summary>
        public void SetPawnOverride(string playerId, int spaceIndex)
        {
            _pawnOverrides[playerId] = spaceIndex;
            PlacePawns();
        }

        public bool HasPawnOverride(string playerId)
        {
            return _pawnOverrides.ContainsKey(playerId);
        }

        /// <summary>Puts all pawns back where the server's state says they are.</summary>
        public void ClearPawnOverrides()
        {
            _pawnOverrides.Clear();
            PlacePawns();
        }

        private void PlacePawns()
        {
            foreach (SpaceViewModel space in _spaces)
            {
                space.ClearPawns();
            }
            GameStateDto? state = _lastState;
            if (state == null)
            {
                return;
            }

            Dictionary<string, PlayerViewModel> byId = new Dictionary<string, PlayerViewModel>();
            foreach (PlayerViewModel player in _lastPlayers)
            {
                byId[player.Id] = player;
            }

            foreach (PlayerStateDto player in state.Players)
            {
                PlayerViewModel? view;
                if (!byId.TryGetValue(player.Id, out view) || player.IsBankrupt)
                {
                    continue;
                }

                int position = player.Position;
                bool walking = false;
                int overridden;
                if (_pawnOverrides.TryGetValue(player.Id, out overridden))
                {
                    position = overridden;
                    walking = true;
                }
                if (position < 0 || position >= _spaces.Count)
                {
                    continue;
                }

                SpaceViewModel standingOn = _spaces[position];
                if (player.IsInJail && standingOn.IsJail && !walking)
                {
                    standingOn.JailedPawns.Add(view);
                }
                else
                {
                    standingOn.Pawns.Add(view);
                }
            }

            // One pawn alone is big; pawns sharing a space shrink so they all fit.
            foreach (SpaceViewModel space in _spaces)
            {
                int count = space.Pawns.Count;
                foreach (PlayerViewModel pawn in space.Pawns)
                {
                    pawn.PawnSize = PawnSizes.ForCount(count);
                }
                int jailed = space.JailedPawns.Count;
                foreach (PlayerViewModel pawn in space.JailedPawns)
                {
                    pawn.PawnSize = jailed <= 2 ? PawnSizes.ForCount(2) : PawnSizes.ForCount(jailed + 2);
                }
            }
        }
    }
}
