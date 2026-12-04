using System;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Monopoly.Contracts;

namespace Monopoly.Client.ViewModels
{
    /// <summary>
    /// The buttons and decision windows of the player. A button is enabled when the state from the server suggests
    /// the command is possible. This is only a hint to avoid pointless clicks: the server decides, and its refusal is shown.
    /// Decisions (buy a space, leave jail) are not buttons in the menu: a window pops up when they are possible.
    /// </summary>
    public sealed class ActionsViewModel : ObservableObject
    {
        private readonly IGameHost _host;
        private readonly BoardViewModel _board;
        private readonly int _jailFine;
        private readonly TradeViewModel _trade;

        private readonly AsyncRelayCommand _roll;
        private readonly AsyncRelayCommand _buy;
        private readonly AsyncRelayCommand _decline;
        private readonly AsyncRelayCommand _payJailFine;
        private readonly AsyncRelayCommand _useJailCard;
        private readonly AsyncRelayCommand _endTurn;
        private readonly AsyncRelayCommand _confirmBankruptcy;
        private readonly RelayCommand _askBankruptcy;
        private readonly RelayCommand _cancelBankruptcy;
        private readonly RelayCommand _openTradeCommand;
        private readonly RelayCommand _dismissJailPrompt;
        private readonly AsyncRelayCommand _bid;
        private readonly AsyncRelayCommand _passAuction;

        private bool _isBusy;
        private bool _gameActive;
        private bool _isAlive;
        private bool _isMyTurn;
        private bool _awaitingRoll;
        private bool _awaitingEndTurn;
        private bool _hasPendingPurchase;
        private bool _inJail;
        private bool _hasJailCard;
        private bool _justJailed;
        private int _jailTurnsRemaining;
        private string _jailKeyBase = string.Empty;
        private string _dismissedJailKey = string.Empty;
        private string _promptText = string.Empty;
        private string _purchasePromptText = string.Empty;
        private string _jailPromptText = string.Empty;
        private bool _isBankruptcyPromptVisible;

        private AuctionDto? _auction;
        private bool _iPassedAuction;
        private int _myCash;
        private DateTime? _auctionDeadline;
        private DateTime? _turnDeadline;
        private string _auctionTitleText = string.Empty;
        private string _auctionInfoText = string.Empty;
        private string _auctionClockText = string.Empty;
        private string _turnClockText = string.Empty;
        private string _bidLabel = string.Empty;
        private double _bidAmount;
        private double _bidMin;
        private double _bidMax;
        private string _auctionKey = string.Empty;
        private readonly System.Collections.Generic.HashSet<string> _allowedCommands = new System.Collections.Generic.HashSet<string>();

        public ActionsViewModel(IGameHost host, BoardViewModel board, int jailFine, TradeViewModel trade)
        {
            _host = host;
            _board = board;
            _jailFine = jailFine;
            _trade = trade;

            _roll = new AsyncRelayCommand(() => _host.TrySendAsync(ContractNames.RollDice), () => CanDo(ContractNames.RollDice));
            _buy = new AsyncRelayCommand(() => _host.TrySendAsync(ContractNames.BuyProperty), () => CanDo(ContractNames.BuyProperty));
            _decline = new AsyncRelayCommand(() => _host.TrySendAsync(ContractNames.DeclineBuy), () => CanDo(ContractNames.DeclineBuy));
            _payJailFine = new AsyncRelayCommand(() => _host.TrySendAsync(ContractNames.PayJailFine), () => CanDo(ContractNames.PayJailFine));
            _useJailCard = new AsyncRelayCommand(() => _host.TrySendAsync(ContractNames.UseJailCard), () => CanDo(ContractNames.UseJailCard));
            _endTurn = new AsyncRelayCommand(() => _host.TrySendAsync(ContractNames.EndTurn), () => CanDo(ContractNames.EndTurn));
            _askBankruptcy = new RelayCommand(() => { IsBankruptcyPromptVisible = true; }, () => _isAlive);
            _cancelBankruptcy = new RelayCommand(() => { IsBankruptcyPromptVisible = false; });
            _confirmBankruptcy = new AsyncRelayCommand(ConfirmBankruptcyAsync);
            _openTradeCommand = new RelayCommand(() => { _trade.Open(); }, () => _isAlive);
            _dismissJailPrompt = new RelayCommand(DismissJailPrompt);
            _bid = new AsyncRelayCommand(() => _host.TrySendAsync(ContractNames.Bid, (int)Math.Round(_bidAmount)), CanBid);
            _passAuction = new AsyncRelayCommand(() => _host.TrySendAsync(ContractNames.PassAuction), () => _auction != null && _isAlive && !_iPassedAuction);
        }

        /// <summary>The server lists what the player on turn may do; the buttons only follow that list (and wait while a pawn walks).</summary>
        private bool CanDo(string command)
        {
            return _isMyTurn && !_isBusy && _allowedCommands.Contains(command);
        }

        private bool CanBid()
        {
            return _auction != null && _isAlive && !_iPassedAuction && _myCash >= _auction.NextMinimumBid;
        }

        /// <summary>The licytacja window: shown to every living player while an auction runs and no pawn is walking.</summary>
        public bool IsAuctionPromptVisible
        {
            get { return _auction != null && _isAlive && !_isBusy; }
        }

        public string AuctionTitleText
        {
            get { return _auctionTitleText; }
            private set { SetProperty(ref _auctionTitleText, value); }
        }

        public string AuctionInfoText
        {
            get { return _auctionInfoText; }
            private set { SetProperty(ref _auctionInfoText, value); }
        }

        public string AuctionClockText
        {
            get { return _auctionClockText; }
            private set { SetProperty(ref _auctionClockText, value); }
        }

        /// <summary>"Czas na ruch: 73 s" (the clock of the player on turn, after their roll). Empty when it does not run.</summary>
        public string TurnClockText
        {
            get { return _turnClockText; }
            private set
            {
                if (SetProperty(ref _turnClockText, value))
                {
                    OnPropertyChanged(nameof(HasTurnClock));
                }
            }
        }

        /// <summary>Seconds left of the turn clock, or null when no clock runs (no limit, auction, no turn). Updated by Tick.</summary>
        public int? TurnSecondsLeftNow { get; private set; }

        /// <summary>True when the player at this client has the turn.</summary>
        public bool IsMyTurn
        {
            get { return _isMyTurn; }
        }

        private IBrush _turnClockBrush = Palettes.Brush(TurnClockStyle.Green);

        /// <summary>Green, red from the last 10 seconds.</summary>
        public IBrush TurnClockBrush
        {
            get { return _turnClockBrush; }
            private set { SetProperty(ref _turnClockBrush, value); }
        }

        public bool HasTurnClock
        {
            get { return _turnClockText.Length > 0; }
        }

        public string BidLabel
        {
            get { return _bidLabel; }
            private set { SetProperty(ref _bidLabel, value); }
        }

        public double BidAmount
        {
            get { return _bidAmount; }
            set
            {
                double rounded = Math.Round(value);
                if (rounded < _bidMin)
                {
                    rounded = _bidMin;
                }
                if (rounded > _bidMax)
                {
                    rounded = _bidMax;
                }
                if (SetProperty(ref _bidAmount, rounded))
                {
                    BidLabel = BuildBidLabel();
                }
            }
        }

        public double BidMin
        {
            get { return _bidMin; }
            private set { SetProperty(ref _bidMin, value); }
        }

        public double BidMax
        {
            get { return _bidMax; }
            private set { SetProperty(ref _bidMax, value); }
        }

        public IAsyncRelayCommand BidCommand { get { return _bid; } }
        public IAsyncRelayCommand PassAuctionCommand { get { return _passAuction; } }

        private string BuildBidLabel()
        {
            return "Twoja oferta: " + PolishText.Money((int)Math.Round(_bidAmount));
        }

        /// <summary>Called about twice a second: refreshes the countdowns from the deadlines.</summary>
        public void Tick()
        {
            DateTime now = DateTime.UtcNow;
            if (_auction != null && _auctionDeadline.HasValue)
            {
                AuctionClockText = "Do końca licytacji: " + SecondsLeft(_auctionDeadline.Value, now) + " s";
            }
            else
            {
                AuctionClockText = string.Empty;
            }

            int? turnSeconds = null;
            if (_turnDeadline.HasValue && _auction == null)
            {
                turnSeconds = SecondsLeft(_turnDeadline.Value, now);
            }
            TurnSecondsLeftNow = turnSeconds;

            // The clock at the top of the window is only for the player who has the turn; the others see it at the player in the panel.
            if (turnSeconds.HasValue && _isMyTurn)
            {
                TurnClockText = "Czas na ruch: " + TurnClockStyle.TextFor(turnSeconds.Value);
                TurnClockBrush = Palettes.Brush(TurnClockStyle.ColorFor(true, turnSeconds.Value));
            }
            else
            {
                TurnClockText = string.Empty;
            }
        }

        private static int SecondsLeft(DateTime deadlineUtc, DateTime nowUtc)
        {
            double seconds = (deadlineUtc - nowUtc).TotalSeconds;
            if (seconds <= 0)
            {
                return 0;
            }
            return (int)Math.Ceiling(seconds);
        }

        private void ApplyAuction(GameStateDto? game, PlayerStateDto? me)
        {
            _auction = game != null ? game.Auction : null;
            _myCash = me != null ? me.Cash : 0;
            _turnDeadline = null;
            _auctionDeadline = null;
            _iPassedAuction = false;

            if (game != null && game.TurnSecondsLeft.HasValue)
            {
                _turnDeadline = DateTime.UtcNow.AddSeconds(game.TurnSecondsLeft.Value);
            }

            if (_auction == null)
            {
                _auctionKey = string.Empty;
                AuctionTitleText = string.Empty;
                AuctionInfoText = string.Empty;
                Tick();
                return;
            }

            _auctionDeadline = DateTime.UtcNow.AddSeconds(_auction.SecondsLeft);
            if (me != null)
            {
                _iPassedAuction = _auction.PassedIds.Contains(me.Id);
            }

            string name = SpaceName(_auction.SpaceIndex);
            string price = _auction.SpaceIndex >= 0 && _auction.SpaceIndex < _board.Spaces.Count ? _board.Spaces[_auction.SpaceIndex].PriceText : string.Empty;
            AuctionTitleText = "Licytacja: " + name;
            string info = price.Length > 0 ? "Cena w sklepie: " + price + ". " : string.Empty;
            if (_auction.HighBidderId == null)
            {
                info += "Nikt jeszcze nie licytuje. Najniższa oferta: " + PolishText.Money(_auction.NextMinimumBid) + ".";
            }
            else
            {
                string bidder = _auction.HighBidderId;
                if (game != null)
                {
                    foreach (PlayerStateDto player in game.Players)
                    {
                        if (player.Id == _auction.HighBidderId)
                        {
                            bidder = player.Name;
                        }
                    }
                }
                info += "Najwyższa oferta: " + PolishText.Money(_auction.HighBid) + " (" + bidder + "). Następna co najmniej " + PolishText.Money(_auction.NextMinimumBid) + ".";
            }
            if (_iPassedAuction)
            {
                info += " Spasowałeś(aś): czekasz na wynik.";
            }
            AuctionInfoText = info;

            double min = _auction.NextMinimumBid;
            double max = Math.Max(min, _myCash);
            BidMin = min;
            BidMax = max;
            string key = _auction.SpaceIndex + ":" + _auction.NextMinimumBid;
            if (key != _auctionKey)
            {
                _auctionKey = key;
                _bidAmount = min;
                OnPropertyChanged(nameof(BidAmount));
                BidLabel = BuildBidLabel();
            }
            Tick();
        }

        /// <summary>The trade view model: the menu shows its list of open trades.</summary>
        public TradeViewModel Trade
        {
            get { return _trade; }
        }

        /// <summary>True while a pawn is walking: the turn buttons wait until it stops.</summary>
        public bool IsBusy
        {
            get { return _isBusy; }
        }

        public string PromptText
        {
            get { return _promptText; }
            private set { SetProperty(ref _promptText, value); }
        }

        public string PurchasePromptText
        {
            get { return _purchasePromptText; }
            private set { SetProperty(ref _purchasePromptText, value); }
        }

        public string JailPromptText
        {
            get { return _jailPromptText; }
            private set { SetProperty(ref _jailPromptText, value); }
        }

        public string PayJailFineText
        {
            get { return "Zapłać " + PolishText.Money(_jailFine); }
        }

        /// <summary>"Kupić to pole?" window: it is my turn, a free space is on offer and my pawn has stopped.</summary>
        public bool IsPurchasePromptVisible
        {
            get { return _isMyTurn && !_isBusy && _hasPendingPurchase; }
        }

        /// <summary>Right after being sent to jail with a card in hand: use it now?</summary>
        public bool IsJailCardPromptVisible
        {
            get { return JailPromptAllowed() && _justJailed && _hasJailCard && _awaitingEndTurn; }
        }

        /// <summary>In jail at the start of my turn: pay the fine or roll for a double. (The fine works only from the next turn.)</summary>
        public bool IsJailFinePromptVisible
        {
            get { return JailPromptAllowed() && _awaitingRoll; }
        }

        public bool IsBankruptcyPromptVisible
        {
            get { return _isBankruptcyPromptVisible; }
            private set { SetProperty(ref _isBankruptcyPromptVisible, value); }
        }

        public IAsyncRelayCommand RollCommand { get { return _roll; } }
        public IAsyncRelayCommand BuyCommand { get { return _buy; } }
        public IAsyncRelayCommand DeclineCommand { get { return _decline; } }
        public IAsyncRelayCommand PayJailFineCommand { get { return _payJailFine; } }
        public IAsyncRelayCommand UseJailCardCommand { get { return _useJailCard; } }
        public IAsyncRelayCommand EndTurnCommand { get { return _endTurn; } }
        public IAsyncRelayCommand ConfirmBankruptcyCommand { get { return _confirmBankruptcy; } }
        public IRelayCommand AskBankruptcyCommand { get { return _askBankruptcy; } }
        public IRelayCommand CancelBankruptcyCommand { get { return _cancelBankruptcy; } }
        public IRelayCommand OpenTradeCommand { get { return _openTradeCommand; } }
        public IRelayCommand DismissJailPromptCommand { get { return _dismissJailPrompt; } }

        /// <summary>Called by the game screen while a pawn is walking, so the turn buttons do not work in the middle of it.</summary>
        public void SetBusy(bool busy)
        {
            if (_isBusy == busy)
            {
                return;
            }
            _isBusy = busy;
            OnPropertyChanged(nameof(IsBusy));
            NotifyAll();
        }

        /// <summary>True from the moment I am sent to jail until my turn ends (a card can be used only in that turn).</summary>
        public void SetJustJailed(bool value)
        {
            if (_justJailed == value)
            {
                return;
            }
            _justJailed = value;
            JailPromptText = BuildJailPrompt();
            NotifyAll();
        }

        /// <summary>Recomputes what is enabled from a new state.</summary>
        public void Apply(RoomStateDto room, string myPlayerId)
        {
            GameStateDto? game = room.Game;
            PlayerStateDto? me = null;
            if (game != null)
            {
                foreach (PlayerStateDto player in game.Players)
                {
                    if (player.Id == myPlayerId)
                    {
                        me = player;
                    }
                }
            }

            _gameActive = game != null && !game.IsGameOver && room.Status == ContractNames.RoomInProgress;
            _isAlive = _gameActive && me != null && !me.IsBankrupt;
            _isMyTurn = _isAlive && game != null && game.CurrentPlayerId == myPlayerId;
            _awaitingRoll = game != null && game.Phase == ContractNames.PhaseAwaitingRoll;
            _awaitingEndTurn = game != null && game.Phase == ContractNames.PhaseAwaitingEndTurn;
            _hasPendingPurchase = game != null && game.PendingPurchaseSpaceIndex.HasValue;
            _inJail = me != null && me.IsInJail;
            _hasJailCard = me != null && me.JailCards > 0;
            _allowedCommands.Clear();
            if (game != null)
            {
                foreach (string command in game.AllowedCommands)
                {
                    _allowedCommands.Add(command);
                }
            }
            _jailTurnsRemaining = me != null ? me.JailTurnsRemaining : 0;
            if (!_inJail)
            {
                _justJailed = false;
            }
            _jailKeyBase = (game != null ? game.CurrentPlayerId + ":" + game.Phase : string.Empty) + ":" + _jailTurnsRemaining;

            ApplyAuction(game, me);
            PurchasePromptText = BuildPurchasePrompt(game);
            JailPromptText = BuildJailPrompt();
            PromptText = BuildPrompt(game, me);

            if (!_isAlive)
            {
                IsBankruptcyPromptVisible = false;
            }
            NotifyAll();
        }

        private string JailKey
        {
            get { return _jailKeyBase + ":" + _justJailed; }
        }

        private bool JailPromptAllowed()
        {
            return _isMyTurn && !_isBusy && _inJail && !_hasPendingPurchase && JailKey != _dismissedJailKey;
        }

        private void DismissJailPrompt()
        {
            _dismissedJailKey = JailKey;
            NotifyAll();
        }

        private string BuildPurchasePrompt(GameStateDto? game)
        {
            if (game == null || !game.PendingPurchaseSpaceIndex.HasValue)
            {
                return string.Empty;
            }
            int index = game.PendingPurchaseSpaceIndex.Value;
            string name = SpaceName(index);
            string price = index >= 0 && index < _board.Spaces.Count ? _board.Spaces[index].PriceText : string.Empty;
            string text = "Stanąłeś na polu \"" + name + "\".";
            if (price.Length > 0)
            {
                text += " Cena: " + price + ".";
            }
            return text + " Czy chcesz je kupić?";
        }

        private string BuildJailPrompt()
        {
            if (_justJailed && _hasJailCard && _awaitingEndTurn)
            {
                return "Trafiłeś do więzienia, ale masz kartę wyjścia. Użyć jej teraz? Wyjdziesz od razu, ale ta tura się kończy.";
            }
            return "Siedzisz w więzieniu (pozostało tur: " + _jailTurnsRemaining + "). Możesz zapłacić " + PolishText.Money(_jailFine) +
                   " za wyjście albo rzucić kośćmi (dubel cię uwolni). Dopóki tu siedzisz, nie pobierasz czynszu.";
        }

        private string BuildPrompt(GameStateDto? game, PlayerStateDto? me)
        {
            if (game == null)
            {
                return string.Empty;
            }
            if (game.IsGameOver)
            {
                return "Gra zakończona.";
            }
            if (me == null)
            {
                return "Obserwujesz grę.";
            }
            if (me.IsBankrupt)
            {
                return "Przegrałeś(aś). Możesz już tylko obserwować grę.";
            }
            if (!_isMyTurn)
            {
                string who = game.CurrentPlayerId;
                foreach (PlayerStateDto player in game.Players)
                {
                    if (player.Id == game.CurrentPlayerId)
                    {
                        who = player.Name;
                    }
                }
                return "Tura gracza " + who + ". Poczekaj na swoją kolej.";
            }
            if (_hasPendingPurchase)
            {
                return "Zdecyduj, czy kupujesz to pole.";
            }
            if (_auction != null)
            {
                return "Trwa licytacja.";
            }
            if (_awaitingRoll)
            {
                if (me.IsInJail)
                {
                    return "Siedzisz w więzieniu. Rzuć kośćmi albo zapłać za wyjście.";
                }
                return "Twoja tura: rzuć kością.";
            }
            return "Kliknij pole na planszy, żeby budować lub sprzedawać. Potem zakończ turę.";
        }

        private string SpaceName(int index)
        {
            if (index >= 0 && index < _board.Spaces.Count)
            {
                return _board.Spaces[index].Name;
            }
            return "pole " + index;
        }

        private async System.Threading.Tasks.Task ConfirmBankruptcyAsync()
        {
            IsBankruptcyPromptVisible = false;
            await _host.TrySendAsync(ContractNames.DeclareBankruptcy);
        }

        private void NotifyAll()
        {
            OnPropertyChanged(nameof(PayJailFineText));
            OnPropertyChanged(nameof(IsPurchasePromptVisible));
            OnPropertyChanged(nameof(IsJailCardPromptVisible));
            OnPropertyChanged(nameof(IsJailFinePromptVisible));
            OnPropertyChanged(nameof(IsAuctionPromptVisible));
            _bid.NotifyCanExecuteChanged();
            _passAuction.NotifyCanExecuteChanged();
            _roll.NotifyCanExecuteChanged();
            _buy.NotifyCanExecuteChanged();
            _decline.NotifyCanExecuteChanged();
            _payJailFine.NotifyCanExecuteChanged();
            _useJailCard.NotifyCanExecuteChanged();
            _endTurn.NotifyCanExecuteChanged();
            _askBankruptcy.NotifyCanExecuteChanged();
            _openTradeCommand.NotifyCanExecuteChanged();
        }
    }
}
