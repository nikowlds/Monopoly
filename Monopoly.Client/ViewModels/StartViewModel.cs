using System;
using System.IO;
using System.Threading.Tasks;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Monopoly.Client.ViewModels
{
    /// <summary>The start screen: player name, server address and creating or joining a room.</summary>
    public sealed class StartViewModel : ObservableObject
    {
        private readonly Func<string, string, string?, Task<string?>> _connect;
        private readonly AsyncRelayCommand _create;
        private readonly AsyncRelayCommand _join;

        private string _playerName = string.Empty;
        private string _serverUrl;
        private string _roomCode = string.Empty;
        private string _errorText = string.Empty;
        private bool _isBusy;
        private byte[]? _pendingAvatar;
        private Bitmap? _avatarPreview;

        /// <param name="serverUrl">The default address, read from config/client.json.</param>
        /// <param name="connect">Connects and then creates (room code null) or joins a room. Returns null on success or an error message.</param>
        public StartViewModel(string serverUrl, Func<string, string, string?, Task<string?>> connect)
        {
            _serverUrl = serverUrl;
            _connect = connect;
            _create = new AsyncRelayCommand(CreateRoomAsync, () => !_isBusy);
            _join = new AsyncRelayCommand(JoinRoomAsync, () => !_isBusy);
        }

        public string PlayerName
        {
            get { return _playerName; }
            set { SetProperty(ref _playerName, value); }
        }

        public string ServerUrl
        {
            get { return _serverUrl; }
            set { SetProperty(ref _serverUrl, value); }
        }

        public string RoomCode
        {
            get { return _roomCode; }
            set { SetProperty(ref _roomCode, value); }
        }

        /// <summary>The pawn picture chosen on this screen (PNG bytes), sent to the server right after connecting. Null when none was chosen.</summary>
        public byte[]? PendingAvatar
        {
            get { return _pendingAvatar; }
        }

        public Bitmap? AvatarPreview
        {
            get { return _avatarPreview; }
            private set
            {
                if (SetProperty(ref _avatarPreview, value))
                {
                    OnPropertyChanged(nameof(HasAvatarPreview));
                    OnPropertyChanged(nameof(HasNoAvatarPreview));
                }
            }
        }

        public bool HasAvatarPreview
        {
            get { return _avatarPreview != null; }
        }

        public bool HasNoAvatarPreview
        {
            get { return _avatarPreview == null; }
        }

        /// <summary>Remembers the picture (PNG bytes made by AvatarImage) and shows it as a preview.</summary>
        public void SetPendingAvatar(byte[] png)
        {
            using (MemoryStream stream = new MemoryStream(png))
            {
                AvatarPreview = new Bitmap(stream);
            }
            _pendingAvatar = png;
            ErrorText = string.Empty;
        }

        public void ReportAvatarProblem(string message)
        {
            ErrorText = message;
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

        public bool IsBusy
        {
            get { return _isBusy; }
            private set
            {
                if (SetProperty(ref _isBusy, value))
                {
                    _create.NotifyCanExecuteChanged();
                    _join.NotifyCanExecuteChanged();
                }
            }
        }

        public IAsyncRelayCommand CreateRoomCommand
        {
            get { return _create; }
        }

        public IAsyncRelayCommand JoinRoomCommand
        {
            get { return _join; }
        }

        private Task CreateRoomAsync()
        {
            return RunAsync(null);
        }

        private async Task JoinRoomAsync()
        {
            string code = _roomCode.Trim();
            if (code.Length == 0)
            {
                ErrorText = "Wpisz kod pokoju, do którego chcesz dołączyć.";
                return;
            }
            await RunAsync(code);
        }

        private async Task RunAsync(string? roomCode)
        {
            ErrorText = string.Empty;
            IsBusy = true;
            try
            {
                string? error = await _connect(_playerName, _serverUrl, roomCode);
                if (error != null)
                {
                    ErrorText = error;
                }
            }
            finally
            {
                IsBusy = false;
            }
        }
    }
}
