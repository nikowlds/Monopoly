using System;
using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Avalonia.Media.Imaging;
using Monopoly.Client.Services;
using System.Collections.ObjectModel;
using System.Collections.Generic;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Monopoly.Contracts;

namespace Monopoly.Client.ViewModels
{
    /// <summary>The waiting room: room code, the players who joined, and (for the host) the start button.</summary>
    public sealed class LobbyViewModel : ObservableObject
    {
        private readonly AsyncRelayCommand _start;
        private readonly RelayCommand _leave;
        private readonly IGameHost _host;
        private readonly AsyncRelayCommand _openConfig;
        private readonly AsyncRelayCommand _saveConfig;
        private readonly RelayCommand _closeConfig;
        private readonly AsyncRelayCommand _resetConfig;

        private Bitmap? _myAvatar;
        private bool _isHost;
        private bool _isConfigOpen;
        private string _boardJson = string.Empty;
        private string _cardsJson = string.Empty;
        private string _rulesJson = string.Empty;
        private int _configVersion;
        private readonly ObservableCollection<RuleRowViewModel> _ruleRows = new ObservableCollection<RuleRowViewModel>();
        private bool _updatingRules;
        private readonly ObservableCollection<ConfigRowViewModel> _boardRows = new ObservableCollection<ConfigRowViewModel>();
        private readonly ObservableCollection<ConfigRowViewModel> _cardRows = new ObservableCollection<ConfigRowViewModel>();
        private bool _updatingBoard;
        private bool _updatingCards;

        private bool _canStart;
        private string _roomCode = string.Empty;
        private string _statusText = string.Empty;

        public LobbyViewModel(IGameHost host, Action leave)
        {
            _host = host;
            _openConfig = new AsyncRelayCommand(OpenConfigAsync, () => _isHost);
            _saveConfig = new AsyncRelayCommand(SaveConfigAsync, () => _isHost);
            _closeConfig = new RelayCommand(() => { IsConfigOpen = false; });
            _resetConfig = new AsyncRelayCommand(ResetConfigAsync, () => _isHost);
            _start = new AsyncRelayCommand(() => host.TrySendAsync(ContractNames.StartGame), () => _canStart);
            _leave = new RelayCommand(leave);
        }

        public ObservableCollection<string> Members { get; } = new ObservableCollection<string>();

        public IAsyncRelayCommand StartCommand
        {
            get { return _start; }
        }

        public IAsyncRelayCommand OpenConfigCommand { get { return _openConfig; } }
        public IAsyncRelayCommand SaveConfigCommand { get { return _saveConfig; } }
        public IRelayCommand CloseConfigCommand { get { return _closeConfig; } }
        public IAsyncRelayCommand ResetConfigCommand { get { return _resetConfig; } }

        /// <summary>Only the host sees the settings button.</summary>
        public bool IsHost
        {
            get { return _isHost; }
            private set { SetProperty(ref _isHost, value); }
        }

        public bool IsConfigOpen
        {
            get { return _isConfigOpen; }
            private set { SetProperty(ref _isConfigOpen, value); }
        }

        public string BoardJson
        {
            get { return _boardJson; }
            set
            {
                if (SetProperty(ref _boardJson, value) && !_updatingBoard)
                {
                    FillRows(_boardRows, ConfigTables.BuildSpaceRows(_boardJson, OnBoardCellChanged));
                }
            }
        }

        /// <summary>The spaces of board.json as a table (names, prices, rents); the JSON tab shows the same text.</summary>
        public ObservableCollection<ConfigRowViewModel> BoardRows
        {
            get { return _boardRows; }
        }

        /// <summary>The cards of cards.json as a table.</summary>
        public ObservableCollection<ConfigRowViewModel> CardRows
        {
            get { return _cardRows; }
        }

        private static void FillRows(ObservableCollection<ConfigRowViewModel> target, System.Collections.Generic.IReadOnlyList<ConfigRowViewModel> rows)
        {
            target.Clear();
            foreach (ConfigRowViewModel row in rows)
            {
                target.Add(row);
            }
        }

        private void OnBoardCellChanged(ConfigRowViewModel row, ConfigCellViewModel cell)
        {
            string? updated = ConfigTables.ApplyEdit(_boardJson, ConfigTables.SpacesArray, row.Position, cell.Key, cell.Kind, cell.Text);
            if (updated == null)
            {
                return;
            }
            _updatingBoard = true;
            try
            {
                BoardJson = updated;
            }
            finally
            {
                _updatingBoard = false;
            }
        }

        private void OnCardCellChanged(ConfigRowViewModel row, ConfigCellViewModel cell)
        {
            string? updated = ConfigTables.ApplyEdit(_cardsJson, ConfigTables.CardsArray, row.Position, cell.Key, cell.Kind, cell.Text);
            if (updated == null)
            {
                return;
            }
            _updatingCards = true;
            try
            {
                CardsJson = updated;
            }
            finally
            {
                _updatingCards = false;
            }
        }

        public string CardsJson
        {
            get { return _cardsJson; }
            set
            {
                if (SetProperty(ref _cardsJson, value) && !_updatingCards)
                {
                    FillRows(_cardRows, ConfigTables.BuildCardRows(_cardsJson, OnCardCellChanged));
                }
            }
        }

        public string RulesJson
        {
            get { return _rulesJson; }
            set
            {
                if (SetProperty(ref _rulesJson, value) && !_updatingRules)
                {
                    RebuildRuleRows();
                }
            }
        }

        /// <summary>The simple settings of rules.json as a table (the JSON tab shows the same text, both stay in step).</summary>
        public ObservableCollection<RuleRowViewModel> RuleRows
        {
            get { return _ruleRows; }
        }

        private void RebuildRuleRows()
        {
            _ruleRows.Clear();
            JsonObject? root = ParseRules();
            if (root == null)
            {
                return;
            }
            foreach (System.Collections.Generic.KeyValuePair<string, JsonNode?> pair in root)
            {
                if (pair.Key.StartsWith("_", StringComparison.Ordinal) || pair.Key == "status")
                {
                    continue;
                }
                JsonValue? value = pair.Value as JsonValue;
                if (value == null)
                {
                    continue;
                }
                JsonValueKind kind = value.GetValueKind();
                if (kind == JsonValueKind.True || kind == JsonValueKind.False)
                {
                    _ruleRows.Add(new RuleRowViewModel(pair.Key, true, string.Empty, kind == JsonValueKind.True, OnRuleRowChanged));
                }
                else if (kind == JsonValueKind.Number)
                {
                    _ruleRows.Add(new RuleRowViewModel(pair.Key, false, value.ToJsonString(), false, OnRuleRowChanged));
                }
                else if (kind == JsonValueKind.String)
                {
                    _ruleRows.Add(new RuleRowViewModel(pair.Key, false, value.GetValue<string>(), false, OnRuleRowChanged));
                }
            }
        }

        private JsonObject? ParseRules()
        {
            try
            {
                return JsonNode.Parse(_rulesJson) as JsonObject;
            }
            catch (JsonException)
            {
                return null;
            }
        }

        /// <summary>A row of the table was edited: the change goes into the rules text. A number that cannot be read is ignored until it is valid.</summary>
        private void OnRuleRowChanged(RuleRowViewModel row)
        {
            JsonObject? root = ParseRules();
            if (root == null || !root.ContainsKey(row.Key))
            {
                return;
            }

            JsonValue? current = root[row.Key] as JsonValue;
            if (current == null)
            {
                return;
            }
            JsonValueKind kind = current.GetValueKind();
            if (row.IsFlag)
            {
                root[row.Key] = JsonValue.Create(row.Flag);
            }
            else if (kind == JsonValueKind.Number)
            {
                long whole;
                double fraction;
                string typed = row.Text.Trim();
                if (long.TryParse(typed, NumberStyles.Integer, CultureInfo.InvariantCulture, out whole))
                {
                    root[row.Key] = JsonValue.Create(whole);
                }
                else if (double.TryParse(typed, NumberStyles.Float, CultureInfo.InvariantCulture, out fraction))
                {
                    root[row.Key] = JsonValue.Create(fraction);
                }
                else
                {
                    return;
                }
            }
            else
            {
                root[row.Key] = JsonValue.Create(row.Text);
            }

            JsonSerializerOptions options = new JsonSerializerOptions();
            options.WriteIndented = true;
            options.Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping;
            _updatingRules = true;
            try
            {
                RulesJson = root.ToJsonString(options);
            }
            finally
            {
                _updatingRules = false;
            }
        }

        /// <summary>The player's own pawn picture, or null.</summary>
        public Bitmap? MyAvatar
        {
            get { return _myAvatar; }
            private set
            {
                if (SetProperty(ref _myAvatar, value))
                {
                    OnPropertyChanged(nameof(HasMyAvatar));
                    OnPropertyChanged(nameof(HasNoMyAvatar));
                }
            }
        }

        public bool HasMyAvatar
        {
            get { return _myAvatar != null; }
        }

        public bool HasNoMyAvatar
        {
            get { return _myAvatar == null; }
        }

        public void RefreshAvatars(AvatarCache avatars, string myPlayerId)
        {
            MyAvatar = avatars.Get(myPlayerId);
        }

        /// <summary>Sends the picked picture to the server (already scaled to a small PNG).</summary>
        public async Task UploadAvatarAsync(byte[] png)
        {
            await _host.TrySendAsync(ContractNames.SetAvatar, png);
        }

        public void ReportAvatarProblem(string message)
        {
            _host.ReportError(message);
        }

        private async Task OpenConfigAsync()
        {
            RoomConfigDto? dto = await _host.RequestAsync<RoomConfigDto>(ContractNames.GetRoomConfig);
            if (dto == null)
            {
                return;
            }
            BoardJson = dto.BoardJson;
            CardsJson = dto.CardsJson;
            RulesJson = dto.RulesJson;
            IsConfigOpen = true;
        }

        /// <summary>Goes back to the server's default settings and shows them in the editor.</summary>
        private async Task ResetConfigAsync()
        {
            bool reset = await _host.TrySendAsync(ContractNames.ResetRoomConfig);
            if (!reset)
            {
                return;
            }
            RoomConfigDto? dto = await _host.RequestAsync<RoomConfigDto>(ContractNames.GetRoomConfig);
            if (dto == null)
            {
                return;
            }
            BoardJson = dto.BoardJson;
            CardsJson = dto.CardsJson;
            RulesJson = dto.RulesJson;
        }

        private async Task SaveConfigAsync()
        {
            RoomConfigDto dto = new RoomConfigDto();
            dto.BoardJson = _boardJson;
            dto.CardsJson = _cardsJson;
            dto.RulesJson = _rulesJson;
            bool saved = await _host.TrySendAsync(ContractNames.SetRoomConfig, dto);
            if (saved)
            {
                IsConfigOpen = false;
            }
        }

        public IRelayCommand LeaveCommand
        {
            get { return _leave; }
        }

        public string RoomCode
        {
            get { return _roomCode; }
            private set { SetProperty(ref _roomCode, value); }
        }

        public string StatusText
        {
            get { return _statusText; }
            private set { SetProperty(ref _statusText, value); }
        }

        public void Apply(RoomStateDto room, string myPlayerId)
        {
            RoomCode = room.RoomCode;

            List<MemberDto> sorted = new List<MemberDto>(room.Members);
            sorted.Sort((a, b) => a.Seat.CompareTo(b.Seat));
            Members.Clear();
            for (int i = 0; i < sorted.Count; i++)
            {
                MemberDto member = sorted[i];
                string text = (i + 1) + ". " + member.Name;
                if (member.PlayerId == room.HostPlayerId)
                {
                    text += " (gospodarz)";
                }
                if (member.PlayerId == myPlayerId)
                {
                    text += " (Ty)";
                }
                if (!member.Connected)
                {
                    text += " - rozłączony(a)";
                }
                Members.Add(text);
            }

            bool isHost = room.HostPlayerId == myPlayerId;
            IsHost = isHost;
            _configVersion = room.ConfigVersion;
            _openConfig.NotifyCanExecuteChanged();
            _saveConfig.NotifyCanExecuteChanged();
            _resetConfig.NotifyCanExecuteChanged();
            _canStart = isHost && room.Members.Count >= room.MinPlayers;
            if (!isHost)
            {
                StatusText = "Czekamy, aż gospodarz rozpocznie grę. Graczy: " + room.Members.Count + " (najwyżej " + room.MaxPlayers + ").";
            }
            else if (!_canStart)
            {
                StatusText = "Do rozpoczęcia gry potrzeba co najmniej " + room.MinPlayers + " graczy. Przekaż innym kod pokoju.";
            }
            else
            {
                StatusText = "Możesz rozpocząć grę. Graczy: " + room.Members.Count + " (najwyżej " + room.MaxPlayers + ").";
            }
            if (_configVersion > 0)
            {
                StatusText += " Gospodarz zmienił ustawienia gry (planszę, karty lub zasady).";
            }
            _start.NotifyCanExecuteChanged();
        }
    }
}
