using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Monopoly.Contracts;

namespace Monopoly.Client.ViewModels
{
    /// <summary>A property in the trade window that can be ticked.</summary>
    public sealed class SelectableSpace : ObservableObject
    {
        private bool _isSelected;

        public SelectableSpace(int index, string text)
        {
            Index = index;
            Text = text;
        }

        public int Index { get; }
        public string Text { get; }

        public bool IsSelected
        {
            get { return _isSelected; }
            set { SetProperty(ref _isSelected, value); }
        }
    }

    /// <summary>A player I can trade with.</summary>
    public sealed class PlayerChoice
    {
        public PlayerChoice(string id, string name)
        {
            Id = id;
            Name = name;
        }

        public string Id { get; }
        public string Name { get; }
    }

    /// <summary>
    /// One open offer in the list of open trades (all trades of the game, player with player).
    /// An offer addressed to me can be accepted (two steps: "Akceptuj", then "Potwierdź"), an offer of mine can be withdrawn.
    /// </summary>
    public sealed class TradeOfferViewModel : ObservableObject
    {
        private static readonly IBrush IncomingBrush = Palettes.Brush("#FFF1B8");
        private static readonly IBrush OutgoingBrush = Palettes.Brush("#DCEBFA");
        private static readonly IBrush OtherBrush = Palettes.Brush("#EEEEEE");

        private readonly Action<int?> _confirmingChanged;
        private bool _isConfirming;

        public TradeOfferViewModel(int offerId, bool isIncoming, bool isOutgoing, string title, string proposerText, string targetText,
                                   bool isConfirming, IGameHost host, Action<int?> confirmingChanged)
        {
            OfferId = offerId;
            IsIncoming = isIncoming;
            IsOutgoing = isOutgoing;
            Title = title;
            ProposerText = proposerText;
            TargetText = targetText;
            _isConfirming = isConfirming && isIncoming;
            _confirmingChanged = confirmingChanged;

            AskAcceptCommand = new RelayCommand(AskAccept);
            BackCommand = new RelayCommand(Back);
            ConfirmAcceptCommand = new AsyncRelayCommand(() => host.TrySendAsync(ContractNames.AcceptTrade, offerId));
            RejectCommand = new AsyncRelayCommand(() => host.TrySendAsync(ContractNames.RejectTrade, offerId));
            CancelCommand = new AsyncRelayCommand(() => host.TrySendAsync(ContractNames.CancelTrade, offerId));
        }

        public int OfferId { get; }
        public bool IsIncoming { get; }
        public bool IsOutgoing { get; }

        /// <summary>"Ala ↔ Bob".</summary>
        public string Title { get; }

        /// <summary>"Ala daje: 500 zł, Paryż".</summary>
        public string ProposerText { get; }

        /// <summary>"Bob daje: nic".</summary>
        public string TargetText { get; }

        public IBrush RowBrush
        {
            get { return IsIncoming ? IncomingBrush : (IsOutgoing ? OutgoingBrush : OtherBrush); }
        }

        public bool IsConfirming
        {
            get { return _isConfirming; }
            private set
            {
                if (SetProperty(ref _isConfirming, value))
                {
                    OnPropertyChanged(nameof(ShowAnswerButtons));
                    OnPropertyChanged(nameof(ShowConfirmButtons));
                }
            }
        }

        /// <summary>"Akceptuj" and "Odrzuć": an offer for me that I have not started to accept.</summary>
        public bool ShowAnswerButtons
        {
            get { return IsIncoming && !_isConfirming; }
        }

        /// <summary>"Potwierdź" and "Wróć": appear after "Akceptuj".</summary>
        public bool ShowConfirmButtons
        {
            get { return IsIncoming && _isConfirming; }
        }

        public IRelayCommand AskAcceptCommand { get; }
        public IRelayCommand BackCommand { get; }
        public IAsyncRelayCommand ConfirmAcceptCommand { get; }
        public IAsyncRelayCommand RejectCommand { get; }
        public IAsyncRelayCommand CancelCommand { get; }

        private void AskAccept()
        {
            IsConfirming = true;
            _confirmingChanged(OfferId);
        }

        private void Back()
        {
            IsConfirming = false;
            _confirmingChanged(null);
        }
    }

    /// <summary>
    /// The trade window (composer) and the lists of open offers. The client only builds the proposal and sends it;
    /// the server validates everything and carries the exchange out atomically.
    /// </summary>
    public sealed class TradeViewModel : ObservableObject
    {
        private readonly IGameHost _host;
        private readonly BoardViewModel _board;
        private readonly EventLogFormatter _formatter;
        private readonly AsyncRelayCommand _send;
        private readonly RelayCommand _close;

        private bool _isOpen;
        private bool _isAlive;
        private bool _suppressPartnerChange;
        private PlayerChoice? _selectedPartner;
        private double _offeredCash;
        private double _requestedCash;
        private double _offeredJailCards;
        private double _requestedJailCards;
        private double _offeredCashMax;
        private double _requestedCashMax;
        private double _offeredJailCardsMax;
        private double _requestedJailCardsMax;
        private string _errorText = string.Empty;
        private string _myInfo = string.Empty;
        private string _partnerInfo = string.Empty;
        private GameStateDto? _game;
        private string _myId = string.Empty;
        private int? _confirmingOfferId;

        public TradeViewModel(IGameHost host, BoardViewModel board, EventLogFormatter formatter)
        {
            _host = host;
            _board = board;
            _formatter = formatter;
            _send = new AsyncRelayCommand(SendAsync);
            _close = new RelayCommand(Close);
        }

        public ObservableCollection<PlayerChoice> Partners { get; } = new ObservableCollection<PlayerChoice>();
        public ObservableCollection<SelectableSpace> OfferedSpaces { get; } = new ObservableCollection<SelectableSpace>();
        public ObservableCollection<SelectableSpace> RequestedSpaces { get; } = new ObservableCollection<SelectableSpace>();

        /// <summary>All open trades of the game: who trades with whom, and what for what.</summary>
        public ObservableCollection<TradeOfferViewModel> OpenTrades { get; } = new ObservableCollection<TradeOfferViewModel>();

        public IAsyncRelayCommand SendCommand { get { return _send; } }
        public IRelayCommand CloseCommand { get { return _close; } }

        public bool IsOpen
        {
            get { return _isOpen; }
            private set { SetProperty(ref _isOpen, value); }
        }

        public bool HasOpenTrades
        {
            get { return OpenTrades.Count > 0; }
        }

        /// <summary>The offer and request sections show up only after a player has been chosen.</summary>
        public bool HasPartner
        {
            get { return _selectedPartner != null; }
        }

        public bool HasNoPartner
        {
            get { return _selectedPartner == null; }
        }

        public PlayerChoice? SelectedPartner
        {
            get { return _selectedPartner; }
            set
            {
                if (SetProperty(ref _selectedPartner, value))
                {
                    OnPropertyChanged(nameof(HasPartner));
                    OnPropertyChanged(nameof(HasNoPartner));
                    if (!_suppressPartnerChange)
                    {
                        RebuildRequested(new HashSet<int>());
                    }
                }
            }
        }

        // The sliders go from 0 up to what the player really has, so a trade cannot ask for more than exists.

        public double OfferedCash
        {
            get { return _offeredCash; }
            set
            {
                if (SetProperty(ref _offeredCash, Clamp(value, _offeredCashMax)))
                {
                    OnPropertyChanged(nameof(OfferedCashLabel));
                }
            }
        }

        public double RequestedCash
        {
            get { return _requestedCash; }
            set
            {
                if (SetProperty(ref _requestedCash, Clamp(value, _requestedCashMax)))
                {
                    OnPropertyChanged(nameof(RequestedCashLabel));
                }
            }
        }

        public double OfferedJailCards
        {
            get { return _offeredJailCards; }
            set
            {
                if (SetProperty(ref _offeredJailCards, Clamp(value, _offeredJailCardsMax)))
                {
                    OnPropertyChanged(nameof(OfferedJailCardsLabel));
                }
            }
        }

        public double RequestedJailCards
        {
            get { return _requestedJailCards; }
            set
            {
                if (SetProperty(ref _requestedJailCards, Clamp(value, _requestedJailCardsMax)))
                {
                    OnPropertyChanged(nameof(RequestedJailCardsLabel));
                }
            }
        }

        public double OfferedCashMax
        {
            get { return _offeredCashMax; }
            private set
            {
                if (SetProperty(ref _offeredCashMax, value))
                {
                    OnPropertyChanged(nameof(OfferedCashLabel));
                    OnPropertyChanged(nameof(HasOfferedCash));
                    OfferedCash = _offeredCash;
                }
            }
        }

        public double RequestedCashMax
        {
            get { return _requestedCashMax; }
            private set
            {
                if (SetProperty(ref _requestedCashMax, value))
                {
                    OnPropertyChanged(nameof(RequestedCashLabel));
                    OnPropertyChanged(nameof(HasRequestedCash));
                    RequestedCash = _requestedCash;
                }
            }
        }

        public double OfferedJailCardsMax
        {
            get { return _offeredJailCardsMax; }
            private set
            {
                if (SetProperty(ref _offeredJailCardsMax, value))
                {
                    OnPropertyChanged(nameof(OfferedJailCardsLabel));
                    OnPropertyChanged(nameof(HasOfferedJailCards));
                    OfferedJailCards = _offeredJailCards;
                }
            }
        }

        public double RequestedJailCardsMax
        {
            get { return _requestedJailCardsMax; }
            private set
            {
                if (SetProperty(ref _requestedJailCardsMax, value))
                {
                    OnPropertyChanged(nameof(RequestedJailCardsLabel));
                    OnPropertyChanged(nameof(HasRequestedJailCards));
                    RequestedJailCards = _requestedJailCards;
                }
            }
        }

        public bool HasOfferedCash { get { return _offeredCashMax > 0; } }
        public bool HasRequestedCash { get { return _requestedCashMax > 0; } }
        public bool HasOfferedJailCards { get { return _offeredJailCardsMax > 0; } }
        public bool HasRequestedJailCards { get { return _requestedJailCardsMax > 0; } }

        public string OfferedCashLabel
        {
            get { return "Gotówka: " + PolishText.Money((int)_offeredCash) + " (maksymalnie " + PolishText.Money((int)_offeredCashMax) + ")"; }
        }

        public string RequestedCashLabel
        {
            get { return "Gotówka: " + PolishText.Money((int)_requestedCash) + " (maksymalnie " + PolishText.Money((int)_requestedCashMax) + ")"; }
        }

        public string OfferedJailCardsLabel
        {
            get { return "Karty wyjścia z więzienia: " + (int)_offeredJailCards + " (maksymalnie " + (int)_offeredJailCardsMax + ")"; }
        }

        public string RequestedJailCardsLabel
        {
            get { return "Karty wyjścia z więzienia: " + (int)_requestedJailCards + " (maksymalnie " + (int)_requestedJailCardsMax + ")"; }
        }

        private static double Clamp(double value, double max)
        {
            double rounded = Math.Round(value);
            if (rounded < 0)
            {
                return 0;
            }
            if (rounded > max)
            {
                return max;
            }
            return rounded;
        }

        public string ErrorText
        {
            get { return _errorText; }
            private set
            {
                if (SetProperty(ref _errorText, value))
                {
                    OnPropertyChanged(nameof(HasError));
                }
            }
        }

        public bool HasError
        {
            get { return _errorText.Length > 0; }
        }

        /// <summary>"Masz: 1 500 zł, 2 karty wyjścia z więzienia".</summary>
        public string MyInfo
        {
            get { return _myInfo; }
            private set { SetProperty(ref _myInfo, value); }
        }

        public string PartnerInfo
        {
            get { return _partnerInfo; }
            private set { SetProperty(ref _partnerInfo, value); }
        }

        public void Open()
        {
            if (!_isAlive)
            {
                return;
            }
            ErrorText = string.Empty;
            ResetForm();
            IsOpen = true;
        }

        /// <summary>A new trade starts from nothing: no player chosen, nothing ticked, all amounts 0.</summary>
        private void ResetForm()
        {
            OfferedCash = 0;
            RequestedCash = 0;
            OfferedJailCards = 0;
            RequestedJailCards = 0;
            foreach (SelectableSpace item in OfferedSpaces)
            {
                item.IsSelected = false;
            }
            _suppressPartnerChange = true;
            SelectedPartner = null;
            _suppressPartnerChange = false;
            RequestedSpaces.Clear();
            PartnerInfo = string.Empty;
        }

        public void Close()
        {
            IsOpen = false;
        }

        /// <summary>Refreshes the lists of partners, properties and open offers from a new state.</summary>
        public void Apply(RoomStateDto room, string myPlayerId)
        {
            _game = room.Game;
            _myId = myPlayerId;

            PlayerStateDto? me = null;
            if (_game != null)
            {
                foreach (PlayerStateDto player in _game.Players)
                {
                    if (player.Id == myPlayerId)
                    {
                        me = player;
                    }
                }
            }
            _isAlive = _game != null && !_game.IsGameOver && me != null && !me.IsBankrupt;
            if (!_isAlive)
            {
                IsOpen = false;
            }

            HashSet<int> keepOffered = SelectedIndexes(OfferedSpaces);
            HashSet<int> keepRequested = SelectedIndexes(RequestedSpaces);
            string? keepPartnerId = _selectedPartner != null ? _selectedPartner.Id : null;

            _suppressPartnerChange = true;
            Partners.Clear();
            PlayerChoice? reselect = null;
            if (_game != null && _isAlive)
            {
                foreach (PlayerStateDto player in _game.Players)
                {
                    if (player.Id == myPlayerId || player.IsBankrupt)
                    {
                        continue;
                    }
                    PlayerChoice choice = new PlayerChoice(player.Id, player.Name);
                    Partners.Add(choice);
                    if (player.Id == keepPartnerId)
                    {
                        reselect = choice;
                    }
                }
                if (reselect == null)
                {
                    keepRequested = new HashSet<int>();
                }
            }
            SelectedPartner = reselect;
            _suppressPartnerChange = false;

            OfferedSpaces.Clear();
            if (me != null && _isAlive)
            {
                foreach (int index in SortedCopy(me.OwnedSpaces))
                {
                    SelectableSpace item = new SelectableSpace(index, SpaceLabel(index));
                    item.IsSelected = keepOffered.Contains(index);
                    OfferedSpaces.Add(item);
                }
            }
            RebuildRequested(keepRequested);

            OfferedCashMax = me != null && !me.IsBankrupt ? Math.Max(0, me.Cash) : 0;
            OfferedJailCardsMax = me != null && !me.IsBankrupt ? me.JailCards : 0;
            MyInfo = me != null ? "Masz: " + DescribeAssets(me) : string.Empty;
            RebuildOffers();
        }

        private void RebuildRequested(HashSet<int> keep)
        {
            RequestedSpaces.Clear();
            PartnerInfo = string.Empty;
            RequestedCashMax = 0;
            RequestedJailCardsMax = 0;
            if (_game == null || _selectedPartner == null)
            {
                return;
            }
            foreach (PlayerStateDto player in _game.Players)
            {
                if (player.Id != _selectedPartner.Id)
                {
                    continue;
                }
                foreach (int index in SortedCopy(player.OwnedSpaces))
                {
                    SelectableSpace item = new SelectableSpace(index, SpaceLabel(index));
                    item.IsSelected = keep.Contains(index);
                    RequestedSpaces.Add(item);
                }
                PartnerInfo = player.Name + " ma: " + DescribeAssets(player);
                RequestedCashMax = Math.Max(0, player.Cash);
                RequestedJailCardsMax = player.JailCards;
            }
        }

        private void RebuildOffers()
        {
            OpenTrades.Clear();
            bool confirmingStillOpen = false;
            if (_game != null)
            {
                foreach (TradeOfferDto offer in _game.OpenTrades)
                {
                    string proposer = PlayerName(offer.ProposerId);
                    string target = PlayerName(offer.TargetId);
                    bool incoming = offer.TargetId == _myId;
                    bool outgoing = offer.ProposerId == _myId;
                    bool confirming = incoming && _confirmingOfferId.HasValue && _confirmingOfferId.Value == offer.Id;
                    if (confirming)
                    {
                        confirmingStillOpen = true;
                    }
                    OpenTrades.Add(new TradeOfferViewModel(
                        offer.Id, incoming, outgoing,
                        proposer + " \u2194 " + target,
                        proposer + " daje: " + _formatter.DescribeSide(offer.Offered),
                        target + " daje: " + _formatter.DescribeSide(offer.Requested),
                        confirming, _host, SetConfirming));
                }
            }
            if (!confirmingStillOpen)
            {
                _confirmingOfferId = null;
            }
            OnPropertyChanged(nameof(HasOpenTrades));
        }

        private void SetConfirming(int? offerId)
        {
            _confirmingOfferId = offerId;
        }

        private async Task SendAsync()
        {
            ErrorText = string.Empty;
            PlayerChoice? partner = _selectedPartner;
            if (partner == null)
            {
                ErrorText = "Wybierz gracza, z którym chcesz się wymienić.";
                return;
            }

            int offeredCash = (int)_offeredCash;
            int requestedCash = (int)_requestedCash;
            int offeredCards = (int)_offeredJailCards;
            int requestedCards = (int)_requestedJailCards;

            TradeSideDto offered = new TradeSideDto();
            offered.Cash = offeredCash;
            offered.JailCards = offeredCards;
            offered.SpaceIndices = SelectedIndexList(OfferedSpaces);

            TradeSideDto requested = new TradeSideDto();
            requested.Cash = requestedCash;
            requested.JailCards = requestedCards;
            requested.SpaceIndices = SelectedIndexList(RequestedSpaces);

            bool sent = await _host.TrySendAsync(ContractNames.ProposeTrade, partner.Id, offered, requested);
            if (sent)
            {
                ResetForm();
                IsOpen = false;
            }
        }

        private static HashSet<int> SelectedIndexes(ObservableCollection<SelectableSpace> items)
        {
            HashSet<int> result = new HashSet<int>();
            foreach (SelectableSpace item in items)
            {
                if (item.IsSelected)
                {
                    result.Add(item.Index);
                }
            }
            return result;
        }

        private static List<int> SelectedIndexList(ObservableCollection<SelectableSpace> items)
        {
            List<int> result = new List<int>();
            foreach (SelectableSpace item in items)
            {
                if (item.IsSelected)
                {
                    result.Add(item.Index);
                }
            }
            return result;
        }

        private static List<int> SortedCopy(List<int> source)
        {
            List<int> copy = new List<int>(source);
            copy.Sort();
            return copy;
        }

        private string DescribeAssets(PlayerStateDto player)
        {
            TradeSideDto all = new TradeSideDto();
            all.Cash = player.Cash;
            all.JailCards = player.JailCards;
            return _formatter.DescribeSide(all);
        }

        /// <summary>"Paryż (Francja)" for a property, the plain name for other spaces.</summary>
        private string SpaceLabel(int index)
        {
            if (index >= 0 && index < _board.Spaces.Count)
            {
                SpaceViewModel space = _board.Spaces[index];
                if (space.CountryName.Length > 0)
                {
                    return space.Name + " (" + space.CountryName + ")";
                }
                return space.Name;
            }
            return "pole " + index;
        }

        private string PlayerName(string playerId)
        {
            if (_game != null)
            {
                foreach (PlayerStateDto player in _game.Players)
                {
                    if (player.Id == playerId)
                    {
                        return player.Name;
                    }
                }
            }
            return playerId;
        }
    }
}
