using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Text.Json;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Monopoly.Client.Controls;
using Monopoly.Client.Services;
using Monopoly.Contracts;

namespace Monopoly.Client.ViewModels
{
    /// <summary>The game screen: board, players, buttons, trade windows and the event log. It only shows what the server sends.</summary>
    public sealed class GameViewModel : ObservableObject
    {
        private const int MaxLogLines = 400;

        /// <summary>One step of a walking pawn (or a jump, e.g. to jail).</summary>
        private sealed class PawnStep
        {
            public PawnStep(string playerId, int spaceIndex, bool waitForDice)
            {
                PlayerId = playerId;
                SpaceIndex = spaceIndex;
                WaitForDice = waitForDice;
            }

            public string PlayerId { get; }
            public int SpaceIndex { get; }
            public bool WaitForDice { get; }
        }

        private readonly ClientMedia _media;
        private readonly Queue<PawnStep> _pawnSteps = new Queue<PawnStep>();
        private bool _pumpRunning;
        private bool _clockRunning;
        private Task _diceSoundTask = Task.CompletedTask;
        private readonly List<string> _afterWalkSounds = new List<string>();
        private bool _stopped;

        private readonly string _myPlayerId;
        private readonly Dictionary<string, string> _playerNames = new Dictionary<string, string>();
        private readonly EventLogFormatter _formatter;
        private readonly RelayCommand _leave;

        private int _lastEventVersion = -1;
        private string _roomCode = string.Empty;
        private bool _isGameOver;
        private string _winnerText = string.Empty;

        public GameViewModel(IGameHost host, GameConfiguration config, ClientMedia media, string myPlayerId, Action leave)
        {
            _media = media;
            DiceViewModel.SetAnimationMilliseconds(media.DiceAnimationMilliseconds);
            _myPlayerId = myPlayerId;
            _leave = new RelayCommand(leave);

            Board = new BoardViewModel(config.Board, config.Rules.MaxHousesPerProperty, OpenSpace, media);
            PlayersPanel = new PlayersPanelViewModel();
            _formatter = new EventLogFormatter(PlayerName, SpaceName);
            Trade = new TradeViewModel(host, Board, _formatter);
            Actions = new ActionsViewModel(host, Board, config.Rules.JailFine, Trade);
            Details = new SpaceDetailsViewModel(host, config);
        }

        public BoardViewModel Board { get; }
        public PlayersPanelViewModel PlayersPanel { get; }
        public ActionsViewModel Actions { get; }
        public TradeViewModel Trade { get; }
        public SpaceDetailsViewModel Details { get; }

        public ObservableCollection<LogEntryViewModel> Log { get; } = new ObservableCollection<LogEntryViewModel>();

        public IRelayCommand LeaveCommand
        {
            get { return _leave; }
        }

        public string RoomCodeText
        {
            get { return "Pokój: " + _roomCode; }
        }

        public bool IsGameOver
        {
            get { return _isGameOver; }
            private set { SetProperty(ref _isGameOver, value); }
        }

        public string WinnerText
        {
            get { return _winnerText; }
            private set { SetProperty(ref _winnerText, value); }
        }

        /// <summary>Shows a new update from the server: the state first, then the new events in the log.</summary>
        public void Apply(RoomUpdateDto update)
        {
            RoomStateDto room = update.State;
            GameStateDto? game = room.Game;
            if (game == null)
            {
                return;
            }

            _roomCode = room.RoomCode;
            OnPropertyChanged(nameof(RoomCodeText));
            foreach (PlayerStateDto player in game.Players)
            {
                _playerNames[player.Id] = player.Name;
            }

            // Presence updates (someone connected or disconnected) keep the version and carry no new events.
            bool hasNewEvents = update.Version > _lastEventVersion;
            if (hasNewEvents)
            {
                QueuePawnSteps(update.Events);
            }

            PlayersPanel.Apply(room, _myPlayerId);
            Board.Apply(game, PlayersPanel.Players);
            Actions.Apply(room, _myPlayerId);
            Trade.Apply(room, _myPlayerId);
            Details.Apply(room, _myPlayerId);

            if (_pawnSteps.Count > 0 && !_pumpRunning)
            {
                Task discard = RunPawnStepsAsync();
            }
            if (!_clockRunning)
            {
                Task clock = RunClockAsync();
            }

            if (hasNewEvents)
            {
                _lastEventVersion = update.Version;
                foreach (EventDto dto in update.Events)
                {
                    AddEvent(dto);
                }
            }

            IsGameOver = game.IsGameOver || room.Status == Monopoly.Contracts.ContractNames.RoomFinished;
            if (IsGameOver)
            {
                string winnerName = game.WinnerId != null ? PlayerName(game.WinnerId) : string.Empty;
                if (game.WinnerId == _myPlayerId)
                {
                    WinnerText = "Wygrałeś(aś)! Gratulacje!";
                }
                else if (winnerName.Length > 0)
                {
                    WinnerText = "Wygrywa gracz " + winnerName + ".";
                }
                else
                {
                    WinnerText = "Gra zakończona.";
                }
            }
        }

        private void AddEvent(EventDto dto)
        {
            if (dto.Type == "DiceRolled")
            {
                System.Text.Json.JsonElement data = dto.Data;
                System.Text.Json.JsonElement die1;
                System.Text.Json.JsonElement die2;
                System.Text.Json.JsonElement who;
                if (data.ValueKind == System.Text.Json.JsonValueKind.Object &&
                    data.TryGetProperty("die1", out die1) && data.TryGetProperty("die2", out die2) &&
                    data.TryGetProperty("playerId", out who))
                {
                    // The animation is decoration; the numbers are the server's. (The dice sound starts in QueuePawnSteps.)
                    Task discard = Board.Dice.PlayAsync(die1.GetInt32(), die2.GetInt32(), PlayerName(who.GetString() ?? string.Empty));
                }
            }

            string actorId = ReadText(dto.Data, "playerId");
            if (dto.Type == "PropertyPurchased")
            {
                PlayAfterWalking("purchase");
            }
            else if (dto.Type == "AuctionWon")
            {
                PlayAfterWalking("auction");
            }

            if (dto.Type == "SentToJail" && actorId == _myPlayerId)
            {
                Actions.SetJustJailed(true);
            }
            else if (dto.Type == "TurnStarted")
            {
                Actions.SetJustJailed(false);
            }
            else if (dto.Type == "CardDrawn")
            {
                // The deck decides which container shows the card: "fund" goes to the right one, everything else to the left.
                CardSlotViewModel slot = ReadText(dto.Data, "deck") == "fund" ? Board.RightCard : Board.LeftCard;
                slot.Show(ReadText(dto.Data, "text"), PlayerName(actorId));
            }

            string? line = _formatter.Format(dto);
            if (line == null)
            {
                return;
            }
            PlayerViewModel? actor = actorId.Length > 0 ? PlayersPanel.Find(actorId) : null;
            Log.Add(new LogEntryViewModel(line, actor));
            while (Log.Count > MaxLogLines)
            {
                Log.RemoveAt(0);
            }
        }

        /// <summary>Purchase sounds wait until the pawn has stopped, so they do not mix with the walking sounds.</summary>
        private void PlayAfterWalking(string kind)
        {
            if (_pumpRunning || _pawnSteps.Count > 0)
            {
                _afterWalkSounds.Add(kind);
                return;
            }
            PlaySoundKind(kind);
        }

        private void PlaySoundKind(string kind)
        {
            Task discard = PlaySoundKindAsync(kind);
        }

        private Task PlaySoundKindAsync(string kind)
        {
            if (kind == "auction")
            {
                return _media.PlayAuctionWonSoundAsync();
            }
            return _media.PlayPurchaseSoundAsync();
        }

        /// <summary>Refreshes the countdowns twice a second.</summary>
        private async Task RunClockAsync()
        {
            _clockRunning = true;
            try
            {
                while (!_stopped)
                {
                    Actions.Tick();
                    PlayersPanel.ApplyTurnClock(Actions.TurnSecondsLeftNow, Actions.IsMyTurn);
                    await Task.Delay(500);
                }
            }
            finally
            {
                _clockRunning = false;
            }
        }

        private void OpenSpace(int spaceIndex)
        {
            Details.Open(spaceIndex);
        }

        /// <summary>Puts the downloaded pawn pictures on the players.</summary>
        public void RefreshAvatars(AvatarCache avatars)
        {
            foreach (PlayerViewModel player in PlayersPanel.Players)
            {
                player.Avatar = avatars.Get(player.Id);
            }
        }

        /// <summary>Stops the walking animation (the player left the game).</summary>
        public void Stop()
        {
            _stopped = true;
            _pawnSteps.Clear();
        }

        /// <summary>
        /// Turns the movement events of an update into steps, one space each. Until the steps are played,
        /// the pawn is shown where it started, so it does not jump to the end at once.
        /// </summary>
        private void QueuePawnSteps(List<EventDto> events)
        {
            bool diceInUpdate = false;
            bool firstStep = true;
            foreach (EventDto dto in events)
            {
                if (dto.Type == "DiceRolled")
                {
                    diceInUpdate = true;
                    // The pawn waits until this sound has ended (and the dice animation is over).
                    _diceSoundTask = _media.PlayDiceSoundAsync();
                }
                else if (dto.Type == "PlayerMoved")
                {
                    string playerId = ReadText(dto.Data, "playerId");
                    int from = ReadNumber(dto.Data, "fromIndex");
                    int to = ReadNumber(dto.Data, "toIndex");
                    if (playerId.Length == 0 || from < 0 || to < 0)
                    {
                        continue;
                    }
                    if (!Board.HasPawnOverride(playerId))
                    {
                        Board.SetPawnOverride(playerId, from);
                    }

                    int position = from;
                    int safety = 0;
                    while (position != to && safety < BoardMetrics.SpaceCount)
                    {
                        position = (position + 1) % BoardMetrics.SpaceCount;
                        _pawnSteps.Enqueue(new PawnStep(playerId, position, firstStep && diceInUpdate));
                        firstStep = false;
                        safety++;
                    }
                }
                else if (dto.Type == "SentToJail")
                {
                    string playerId = ReadText(dto.Data, "playerId");
                    int from = ReadNumber(dto.Data, "fromIndex");
                    int jailIndex = ReadNumber(dto.Data, "jailIndex");
                    if (playerId.Length == 0 || from < 0 || jailIndex < 0)
                    {
                        continue;
                    }
                    if (!Board.HasPawnOverride(playerId))
                    {
                        Board.SetPawnOverride(playerId, from);
                    }
                    _pawnSteps.Enqueue(new PawnStep(playerId, jailIndex, firstStep && diceInUpdate));
                    firstStep = false;
                }
            }
        }

        /// <summary>Plays the queued steps: one space every StepMilliseconds, with a sound on each step.</summary>
        private async Task RunPawnStepsAsync()
        {
            _pumpRunning = true;
            Actions.SetBusy(true);
            try
            {
                while (_pawnSteps.Count > 0 && !_stopped)
                {
                    PawnStep step = _pawnSteps.Dequeue();
                    if (step.WaitForDice)
                    {
                        // The pawn waits until the dice stop flickering AND the dice sound has ended.
                        Task diceSound = _diceSoundTask;
                        _diceSoundTask = Task.CompletedTask;
                        await Task.WhenAll(Task.Delay(DiceViewModel.AnimationMilliseconds), diceSound);
                        if (_stopped)
                        {
                            break;
                        }
                    }
                    Board.SetPawnOverride(step.PlayerId, step.SpaceIndex);
                    if (_media.HasStepSound)
                    {
                        // The pawn has stopped on the next space: its sound plays to the end, then the next move.
                        await _media.PlayStepSoundAsync();
                    }
                    else if (_pawnSteps.Count > 0)
                    {
                        await Task.Delay(_media.StepMilliseconds);
                    }
                }

                // Purchase sounds come after the walk, one at a time.
                while (_afterWalkSounds.Count > 0 && !_stopped)
                {
                    string kind = _afterWalkSounds[0];
                    _afterWalkSounds.RemoveAt(0);
                    await PlaySoundKindAsync(kind);
                }
            }
            finally
            {
                _pumpRunning = false;
                Board.ClearPawnOverrides();
                Actions.SetBusy(false);
                _afterWalkSounds.Clear();
            }
        }

        private static string ReadText(JsonElement data, string property)
        {
            JsonElement value;
            if (data.ValueKind == JsonValueKind.Object && data.TryGetProperty(property, out value) && value.ValueKind == JsonValueKind.String)
            {
                return value.GetString() ?? string.Empty;
            }
            return string.Empty;
        }

        private static int ReadNumber(JsonElement data, string property)
        {
            JsonElement value;
            int result;
            if (data.ValueKind == JsonValueKind.Object && data.TryGetProperty(property, out value) &&
                value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out result))
            {
                return result;
            }
            return -1;
        }

        private string PlayerName(string playerId)
        {
            string? name;
            if (_playerNames.TryGetValue(playerId, out name))
            {
                return name;
            }
            return playerId;
        }

        private string SpaceName(int index)
        {
            if (index >= 0 && index < Board.Spaces.Count)
            {
                return Board.Spaces[index].Name;
            }
            return "pole " + index;
        }
    }
}
