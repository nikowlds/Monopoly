using System;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Monopoly.Client.Services;
using Monopoly.Contracts;

namespace Monopoly.Client.ViewModels
{
    /// <summary>
    /// The root of the client: owns the connection and switches between the start screen, the lobby and the game.
    /// The client does not apply any rules; every screen only shows the state and events sent by the server.
    /// </summary>
    public sealed class MainWindowViewModel : ObservableObject, IGameHost
    {
        private const int ResumeWaitMilliseconds = 1500;

        private readonly GameConfiguration? _config;
        private readonly IGameServer _server;
        private readonly ClientMedia _media;
        private readonly IdentityStore _store;
        private readonly IUiScheduler _ui;
        private readonly StartViewModel _start;
        private readonly AsyncRelayCommand _reconnect;
        private readonly RelayCommand _dismissError;
        private readonly AvatarCache _avatars = new AvatarCache();
        private RoomUpdateDto? _pendingGameUpdate;
        private bool _startingGame;

        private object? _currentScreen;
        private LobbyViewModel? _lobby;
        private GameViewModel? _game;
        private StoredIdentity? _identity;
        private TaskCompletionSource<bool>? _resumeWait;
        private int _lastVersion = -1;
        private string _lastRoomCode = string.Empty;
        private bool _leaving;
        private string _errorText = string.Empty;
        private string _connectionText = string.Empty;
        private bool _canReconnect;

        public MainWindowViewModel(GameConfiguration? config, string configError, ClientSettings settings, ClientMedia media, IGameServer server, IdentityStore store, IUiScheduler ui)
        {
            _config = config;
            ConfigError = configError;
            _media = media;
            _server = server;
            _store = store;
            _ui = ui;

            _start = new StartViewModel(settings.ServerUrl, ConnectAsync);
            _reconnect = new AsyncRelayCommand(ReconnectAsync, () => _canReconnect);
            _dismissError = new RelayCommand(() => { ErrorText = string.Empty; });
            _currentScreen = _start;

            _avatars.Changed += OnAvatarsChanged;
            _server.UpdateReceived += OnUpdateFromThread;
            _server.ConnectionStateChanged += OnConnectionStateFromThread;
        }

        /// <summary>Not empty when board.json or rules.json could not be read; the window then shows only this message.</summary>
        public string ConfigError { get; }

        public bool HasConfigError
        {
            get { return ConfigError.Length > 0; }
        }

        public bool IsConfigOk
        {
            get { return ConfigError.Length == 0; }
        }

        /// <summary>StartViewModel, LobbyViewModel or GameViewModel; the window picks the view by type.</summary>
        public object? CurrentScreen
        {
            get { return _currentScreen; }
            private set { SetProperty(ref _currentScreen, value); }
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

        public string ConnectionText
        {
            get { return _connectionText; }
            private set
            {
                if (SetProperty(ref _connectionText, value))
                {
                    OnPropertyChanged(nameof(HasConnectionProblem));
                }
            }
        }

        public bool HasConnectionProblem
        {
            get { return _connectionText.Length > 0; }
        }

        public IAsyncRelayCommand ReconnectCommand
        {
            get { return _reconnect; }
        }

        public IRelayCommand DismissErrorCommand
        {
            get { return _dismissError; }
        }

        // ---------- IGameHost ----------

        public async Task<bool> TrySendAsync(string command, params object[] args)
        {
            ErrorText = string.Empty;
            try
            {
                await _server.SendAsync(command, args);
                return true;
            }
            catch (Exception ex)
            {
                ReportError(ServerErrors.ToMessage(ex));
                return false;
            }
        }

        public async Task<T?> RequestAsync<T>(string command, params object[] args) where T : class
        {
            ErrorText = string.Empty;
            try
            {
                return await _server.RequestAsync<T>(command, args);
            }
            catch (Exception ex)
            {
                ReportError(ServerErrors.ToMessage(ex));
                return null;
            }
        }

        public void ReportError(string message)
        {
            ErrorText = message;
        }

        // ---------- start screen ----------

        /// <summary>Returns null on success, otherwise a message for the player.</summary>
        private async Task<string?> ConnectAsync(string name, string serverUrl, string? roomCode)
        {
            if (_config == null)
            {
                return "Brak konfiguracji planszy: " + ConfigError;
            }
            string playerName = name.Trim();
            string url = serverUrl.Trim();
            if (playerName.Length == 0)
            {
                return "Wpisz nazwę gracza.";
            }
            if (url.Length == 0)
            {
                return "Wpisz adres serwera.";
            }

            TaskCompletionSource<bool> wait = new TaskCompletionSource<bool>();
            _resumeWait = wait;
            try
            {
                await EnsureConnectedAsync(playerName, url);
                await SendChosenAvatarAsync();

                // A player who comes back to an unfinished game gets the state from the server right after connecting.
                Task finished = await Task.WhenAny(wait.Task, Task.Delay(ResumeWaitMilliseconds));
                bool resumed = finished == wait.Task && wait.Task.Result;
                _resumeWait = null;
                if (resumed)
                {
                    return null;
                }

                if (string.IsNullOrEmpty(roomCode))
                {
                    await _server.SendAsync(ContractNames.CreateRoom);
                }
                else
                {
                    await _server.SendAsync(ContractNames.JoinRoom, roomCode.Trim().ToUpperInvariant());
                }
                return null;
            }
            catch (Exception ex)
            {
                _resumeWait = null;
                string message = ServerErrors.ToMessage(ex);
                try
                {
                    _leaving = true;
                    await _server.DisconnectAsync();
                }
                catch (Exception)
                {
                    // The connection is being thrown away anyway.
                }
                finally
                {
                    _leaving = false;
                }
                return message;
            }
        }

        /// <summary>The picture chosen on the start screen goes to the server once connected. A failure only means no picture.</summary>
        private async Task SendChosenAvatarAsync()
        {
            byte[]? avatar = _start.PendingAvatar;
            if (avatar == null)
            {
                return;
            }
            try
            {
                await _server.SendAsync(ContractNames.SetAvatar, avatar);
            }
            catch (Exception)
            {
                // The picture can still be set in the lobby.
            }
        }

        private async Task EnsureConnectedAsync(string name, string url)
        {
            StoredIdentity? identity = _store.Load(url, name);
            if (identity == null)
            {
                identity = await CreateIdentityAsync(url, name);
            }

            try
            {
                await _server.ConnectAsync(url, identity.Token);
            }
            catch (Exception ex) when (ServerErrors.IsUnauthorized(ex))
            {
                // The server does not know this token any more (for example a new database): start with a new identity.
                _store.Delete(url, name);
                identity = await CreateIdentityAsync(url, name);
                await _server.ConnectAsync(url, identity.Token);
            }
            _identity = identity;
            _avatars.SetServer(url);
        }

        private async Task<StoredIdentity> CreateIdentityAsync(string url, string name)
        {
            CreatePlayerResponse created = await _server.CreateIdentityAsync(url, name);
            StoredIdentity identity = new StoredIdentity();
            identity.ServerUrl = url;
            identity.Name = name;
            identity.PlayerId = created.PlayerId;
            identity.Token = created.Token;
            _store.Save(identity);
            return identity;
        }

        // ---------- updates from the server ----------

        private void OnUpdateFromThread(RoomUpdateDto update)
        {
            _ui.Post(() => OnUpdate(update));
        }

        private void OnConnectionStateFromThread(ConnectionState state)
        {
            _ui.Post(() => OnConnectionState(state));
        }

        private void OnUpdate(RoomUpdateDto update)
        {
            RoomStateDto room = update.State;

            TaskCompletionSource<bool>? waiting = _resumeWait;
            if (waiting != null && !waiting.Task.IsCompleted)
            {
                // A finished game from before is not resumed: the player goes on to create or join a new room.
                bool unfinished = room.Status != ContractNames.RoomFinished;
                waiting.TrySetResult(unfinished);
                if (!unfinished)
                {
                    return;
                }
            }

            if (_identity == null)
            {
                return;
            }
            if (room.RoomCode == _lastRoomCode && update.Version < _lastVersion)
            {
                return;
            }
            _lastRoomCode = room.RoomCode;
            _lastVersion = update.Version;

            string myId = _identity.PlayerId;
            _avatars.Observe(room.Members);
            if (room.Status == ContractNames.RoomLobby)
            {
                if (_lobby == null)
                {
                    _lobby = new LobbyViewModel(this, LeaveToStart);
                }
                _game = null;
                _lobby.Apply(room, myId);
                _lobby.RefreshAvatars(_avatars, myId);
                CurrentScreen = _lobby;
            }
            else
            {
                if (_game == null && _config != null)
                {
                    if (room.ConfigVersion > 0)
                    {
                        // The host changed the board, cards or rules: the board is drawn from the room's own config.
                        _pendingGameUpdate = update;
                        if (!_startingGame)
                        {
                            _startingGame = true;
                            Task discard = StartCustomGameAsync(myId);
                        }
                        return;
                    }
                    _game = new GameViewModel(this, _config, _media, myId, LeaveToStart);
                }
                _lobby = null;
                ShowGame(update);
            }
        }

        private void ShowGame(RoomUpdateDto update)
        {
            if (_game != null)
            {
                _game.Apply(update);
                _game.RefreshAvatars(_avatars);
                CurrentScreen = _game;
            }
        }

        private async Task StartCustomGameAsync(string myId)
        {
            try
            {
                RoomConfigDto? dto = await RequestAsync<RoomConfigDto>(ContractNames.GetRoomConfig);
                if (dto == null || _leaving)
                {
                    return;
                }
                GameConfiguration custom = GameConfiguration.FromJson(dto.BoardJson, dto.RulesJson);
                _game = new GameViewModel(this, custom, _media, myId, LeaveToStart);
                _lobby = null;
                RoomUpdateDto? pending = _pendingGameUpdate;
                if (pending != null)
                {
                    ShowGame(pending);
                }
            }
            catch (Exception ex)
            {
                ReportError("Nie udało się wczytać ustawień planszy z serwera: " + ex.Message);
            }
            finally
            {
                _startingGame = false;
            }
        }

        private void OnAvatarsChanged()
        {
            if (_game != null)
            {
                _game.RefreshAvatars(_avatars);
            }
            if (_lobby != null && _identity != null)
            {
                _lobby.RefreshAvatars(_avatars, _identity.PlayerId);
            }
        }

        private void OnConnectionState(ConnectionState state)
        {
            bool inRoom = _lobby != null || _game != null;
            if (_leaving || !inRoom)
            {
                ConnectionText = string.Empty;
                _canReconnect = false;
            }
            else if (state == ConnectionState.Reconnecting || state == ConnectionState.Connecting)
            {
                ConnectionText = "Utracono połączenie z serwerem. Łączę ponownie...";
                _canReconnect = false;
            }
            else if (state == ConnectionState.Disconnected)
            {
                ConnectionText = "Rozłączono z serwerem. Gra toczy się dalej, możesz wrócić do swojego miejsca.";
                _canReconnect = true;
            }
            else
            {
                ConnectionText = string.Empty;
                _canReconnect = false;
            }
            _reconnect.NotifyCanExecuteChanged();
        }

        private async Task ReconnectAsync()
        {
            StoredIdentity? identity = _identity;
            if (identity == null)
            {
                return;
            }
            try
            {
                // After connecting the server sends the current state, so the screen refreshes by itself.
                await _server.ConnectAsync(identity.ServerUrl, identity.Token);
            }
            catch (Exception ex)
            {
                ReportError(ServerErrors.ToMessage(ex));
            }
        }

        private void LeaveToStart()
        {
            _ = LeaveAsync();
        }

        private async Task LeaveAsync()
        {
            _leaving = true;
            try
            {
                if (_server.State == ConnectionState.Connected && _lastRoomCode.Length > 0)
                {
                    await _server.SendAsync(ContractNames.LeaveRoom);
                }
            }
            catch (Exception)
            {
                // Leaving must always work, also when the server refuses or is gone.
            }
            try
            {
                await _server.DisconnectAsync();
            }
            catch (Exception)
            {
                // Leaving must always work.
            }
            _leaving = false;

            _lobby = null;
            if (_game != null)
            {
                _game.Stop();
            }
            _game = null;
            _pendingGameUpdate = null;
            _lastVersion = -1;
            _lastRoomCode = string.Empty;
            ErrorText = string.Empty;
            ConnectionText = string.Empty;
            _canReconnect = false;
            _reconnect.NotifyCanExecuteChanged();
            CurrentScreen = _start;
        }
    }
}
