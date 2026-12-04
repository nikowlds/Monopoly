using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using Monopoly.Contracts;

namespace Monopoly.Client.ViewModels
{
    /// <summary>One player as shown in the players panel and as a pawn on the board.</summary>
    public sealed class PlayerViewModel : ObservableObject
    {
        private static readonly IBrush TurnBorder = Palettes.Brush("#F2B700");
        private static readonly IBrush NoBorder = Palettes.Brush("#00000000");

        private int _cash;
        private int _position;
        private int _ownedCount;
        private int _jailCards;
        private bool _isInJail;
        private bool _isBankrupt;
        private bool _isCurrentTurn;
        private bool _isConnected = true;
        private bool _isMe;

        public PlayerViewModel(string id, string name, IBrush brush)
        {
            Id = id;
            Name = name;
            Brush = brush;
            Initial = name.Length > 0 ? name.Substring(0, 1).ToUpperInvariant() : "?";
        }

        private Bitmap? _avatar;
        private double _pawnSize = PawnSizes.ForCount(1);

        public string Id { get; }
        public string Name { get; }

        /// <summary>The player's own picture on the pawn (and in the log), or null: then the colored circle with the initial is shown.</summary>
        public Bitmap? Avatar
        {
            get { return _avatar; }
            set
            {
                if (SetProperty(ref _avatar, value))
                {
                    OnPropertyChanged(nameof(HasAvatar));
                    OnPropertyChanged(nameof(HasNoAvatar));
                }
            }
        }

        public bool HasAvatar
        {
            get { return _avatar != null; }
        }

        public bool HasNoAvatar
        {
            get { return _avatar == null; }
        }

        /// <summary>Pawn diameter on the board: big when alone on a space, smaller when several pawns share it.</summary>
        public double PawnSize
        {
            get { return _pawnSize; }
            set
            {
                if (SetProperty(ref _pawnSize, value))
                {
                    OnPropertyChanged(nameof(PawnCornerRadius));
                    OnPropertyChanged(nameof(PawnFontSize));
                }
            }
        }

        public CornerRadius PawnCornerRadius
        {
            get { return new CornerRadius(_pawnSize / 2); }
        }

        public double PawnFontSize
        {
            get { return _pawnSize * 0.5; }
        }

        /// <summary>The name with "(Ty)" for the player sitting at this client.</summary>
        public string DisplayName
        {
            get { return _isMe ? Name + " (Ty)" : Name; }
        }
        private string _turnClockText = string.Empty;
        private IBrush _turnClockBrush = Palettes.Brush(TurnClockStyle.Black);

        /// <summary>The time left to move, shown next to the player on turn (empty for the others).</summary>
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

        public bool HasTurnClock
        {
            get { return _turnClockText.Length > 0; }
        }

        public IBrush TurnClockBrush
        {
            get { return _turnClockBrush; }
            private set { SetProperty(ref _turnClockBrush, value); }
        }

        public void SetTurnClock(string text, string colorHex)
        {
            TurnClockText = text;
            if (text.Length > 0)
            {
                TurnClockBrush = Palettes.Brush(colorHex);
            }
        }

        public string Initial { get; }
        public IBrush Brush { get; }

        public int Cash
        {
            get { return _cash; }
            private set
            {
                if (SetProperty(ref _cash, value))
                {
                    OnPropertyChanged(nameof(CashText));
                }
            }
        }

        public int Position
        {
            get { return _position; }
            private set { SetProperty(ref _position, value); }
        }

        public int OwnedCount
        {
            get { return _ownedCount; }
            private set
            {
                if (SetProperty(ref _ownedCount, value))
                {
                    OnPropertyChanged(nameof(OwnedText));
                }
            }
        }

        public int JailCards
        {
            get { return _jailCards; }
            private set
            {
                if (SetProperty(ref _jailCards, value))
                {
                    OnPropertyChanged(nameof(JailCardsText));
                }
            }
        }

        public bool IsInJail
        {
            get { return _isInJail; }
            private set
            {
                if (SetProperty(ref _isInJail, value))
                {
                    OnPropertyChanged(nameof(StatusText));
                    OnPropertyChanged(nameof(HasStatus));
                }
            }
        }

        public bool IsBankrupt
        {
            get { return _isBankrupt; }
            private set
            {
                if (SetProperty(ref _isBankrupt, value))
                {
                    OnPropertyChanged(nameof(StatusText));
                    OnPropertyChanged(nameof(HasStatus));
                    OnPropertyChanged(nameof(RowOpacity));
                }
            }
        }

        public bool IsCurrentTurn
        {
            get { return _isCurrentTurn; }
            private set
            {
                if (SetProperty(ref _isCurrentTurn, value))
                {
                    OnPropertyChanged(nameof(TurnBorderBrush));
                }
            }
        }

        public string CashText
        {
            get { return PolishText.Money(_cash); }
        }

        public string OwnedText
        {
            get { return "Posiadane pola: " + _ownedCount; }
        }

        public string JailCardsText
        {
            get { return "Karty wyjścia z więzienia: " + _jailCards; }
        }

        public string StatusText
        {
            get
            {
                if (_isBankrupt)
                {
                    return "Przegrał(a)";
                }
                if (_isInJail)
                {
                    return _isConnected ? "W więzieniu" : "W więzieniu, rozłączony(a)";
                }
                if (!_isConnected)
                {
                    return "Rozłączony(a)";
                }
                return string.Empty;
            }
        }

        public bool HasStatus
        {
            get { return StatusText.Length > 0; }
        }

        /// <summary>Gold frame around the player whose turn it is.</summary>
        public IBrush TurnBorderBrush
        {
            get { return _isCurrentTurn ? TurnBorder : NoBorder; }
        }

        public double RowOpacity
        {
            get { return _isBankrupt ? 0.45 : 1.0; }
        }

        public void Apply(PlayerStateDto state, bool isCurrentTurn, bool isConnected, bool isMe)
        {
            if (_isMe != isMe)
            {
                _isMe = isMe;
                OnPropertyChanged(nameof(DisplayName));
            }
            if (_isConnected != isConnected)
            {
                _isConnected = isConnected;
                OnPropertyChanged(nameof(StatusText));
                OnPropertyChanged(nameof(HasStatus));
            }
            Cash = state.Cash;
            Position = state.Position;
            OwnedCount = state.OwnedSpaces.Count;
            JailCards = state.JailCards;
            IsInJail = state.IsInJail;
            IsBankrupt = state.IsBankrupt;
            IsCurrentTurn = isCurrentTurn;
        }
    }
}
