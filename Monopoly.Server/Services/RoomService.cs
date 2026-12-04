using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Monopoly.Core;
using Monopoly.Contracts;
using Monopoly.Core.Cards;
using Monopoly.Core.Config;
using Monopoly.Core.Events;
using Monopoly.Core.Turns;
using Monopoly.Server.Data;
using Monopoly.Server.Dto;
using Monopoly.Server.Game;
using Monopoly.Server.Persistence;

namespace Monopoly.Server.Services
{
    /// <summary>The result of a successful command: what happened and the state to send to the whole room.</summary>
    public sealed class CommandOutcome
    {
        public CommandOutcome(string roomCode, IReadOnlyList<GameEvent> events, RoomUpdateDto update)
        {
            RoomCode = roomCode;
            Events = events;
            Update = update;
        }

        public string RoomCode { get; }
        public IReadOnlyList<GameEvent> Events { get; }
        public RoomUpdateDto Update { get; }
    }

    /// <summary>
    /// Rooms and commands. The server is authoritative: it checks WHO may send a command (membership, host, turn)
    /// and hands the command to Monopoly.Core, which decides whether the move is legal. No game rules live here.
    /// One command at a time per room; every change is saved to SQLite before the update goes out.
    /// </summary>
    public sealed class RoomService
    {
        private const string CodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        private const int CodeLength = 5;
        private const int CodeAttempts = 200;

        private readonly GameContent _content;
        private readonly IDice _dice;
        private readonly RoomStore _store;
        private readonly ConnectionRegistry _connections;
        private readonly ILogger<RoomService> _logger;
        private readonly TimeProvider _time;
        private readonly AvatarStore _avatars;

        private readonly object _sync = new object();
        private readonly Dictionary<string, Room> _rooms = new Dictionary<string, Room>();
        private readonly Dictionary<string, string> _roomOfPlayer = new Dictionary<string, string>();

        public RoomService(GameContent content, IDice dice, RoomStore store, ConnectionRegistry connections, ILogger<RoomService> logger, TimeProvider time, AvatarStore avatars)
        {
            _content = content;
            _dice = dice;
            _store = store;
            _connections = connections;
            _logger = logger;
            _time = time;
            _avatars = avatars;
        }

        /// <summary>The content the room plays with: the host's custom config, or the server's default.</summary>
        private GameContent ContentOf(Room room)
        {
            return room.CustomContent ?? _content;
        }

        /// <summary>Loads the unfinished rooms saved before the last shutdown.</summary>
        public async Task LoadFromDatabaseAsync()
        {
            IReadOnlyList<RoomRecord> records = await _store.LoadUnfinishedAsync();
            foreach (RoomRecord record in records)
            {
                try
                {
                    Room room = RoomSerializer.Deserialize(record.Json, _content, _dice);
                    ResetDeadlinesAfterRestore(room);
                    lock (_sync)
                    {
                        _rooms[room.Code] = room;
                        foreach (RoomMember member in room.Members)
                        {
                            _roomOfPlayer[member.PlayerId] = room.Code;
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Could not restore room {Code}; it is skipped.", record.Code);
                }
            }
        }

        public async Task<CommandOutcome> CreateRoomAsync(PlayerAccount player)
        {
            Room room;
            lock (_sync)
            {
                RequireNoUnfinishedRoom(player.Id);
                room = new Room(NewCode(), player.Id);
                room.Members.Add(new RoomMember(player.Id, player.Name));
                _rooms[room.Code] = room;
                _roomOfPlayer[player.Id] = room.Code;
            }

            await room.Gate.WaitAsync();
            try
            {
                room.Version++;
                await SaveAsync(room);
                return BuildOutcome(room, "CreateRoom", new List<GameEvent>());
            }
            finally
            {
                room.Gate.Release();
            }
        }

        public async Task<CommandOutcome> JoinRoomAsync(PlayerAccount player, string roomCode)
        {
            Room room = FindRoom(roomCode);
            await room.Gate.WaitAsync();
            try
            {
                if (room.FindMember(player.Id) != null)
                {
                    // Already sitting here (for example after a reconnect): just send the state again.
                    return BuildOutcome(room, "JoinRoom", new List<GameEvent>());
                }
                if (room.Status != RoomStatus.Lobby)
                {
                    throw new GameCommandException("Gra w tym pokoju już się rozpoczęła.");
                }
                if (room.Members.Count >= ContentOf(room).Rules.MaxPlayers)
                {
                    throw new GameCommandException("Pokój jest pełny (najwyżej " + ContentOf(room).Rules.MaxPlayers + " graczy).");
                }

                lock (_sync)
                {
                    RequireNoUnfinishedRoom(player.Id);
                    _roomOfPlayer[player.Id] = room.Code;
                }

                room.Members.Add(new RoomMember(player.Id, player.Name));
                room.Version++;
                await SaveAsync(room);
                return BuildOutcome(room, "JoinRoom", new List<GameEvent>());
            }
            finally
            {
                room.Gate.Release();
            }
        }

        public async Task<CommandOutcome> StartGameAsync(string playerId)
        {
            Room room = RequireRoomOf(playerId);
            await room.Gate.WaitAsync();
            try
            {
                if (room.HostPlayerId != playerId)
                {
                    throw new GameCommandException("Tylko gospodarz pokoju może rozpocząć grę.");
                }
                if (room.Status != RoomStatus.Lobby)
                {
                    throw new GameCommandException("Gra już się rozpoczęła.");
                }
                if (room.Members.Count < ContentOf(room).Rules.MinPlayers)
                {
                    throw new GameCommandException("Do rozpoczęcia gry potrzeba co najmniej " + ContentOf(room).Rules.MinPlayers + " graczy.");
                }

                room.Game = GameSession.StartNew(ContentOf(room), room.Members, _dice);
                room.Status = RoomStatus.InProgress;
                room.TurnDeadlineUtc = null;
                room.AuctionDeadlineUtc = null;
                StartTurnClock(room);
                room.Version++;
                await SaveAsync(room);
                return BuildOutcome(room, "StartGame", new List<GameEvent>());
            }
            finally
            {
                room.Gate.Release();
            }
        }

        /// <summary>
        /// The player leaves the room for good. In the lobby they are removed (the host role passes to the next member;
        /// the last one out closes the room). In a running game leaving is a bankruptcy. Afterwards the player may create
        /// or join another room. Returns the update for the people still in the room, or null when nobody is left.
        /// </summary>
        public async Task<CommandOutcome?> LeaveRoomAsync(string playerId)
        {
            Room room = RequireRoomOf(playerId);
            await room.Gate.WaitAsync();
            try
            {
                CommandOutcome? outcome = null;
                bool closeRoom = false;

                if (room.Status == RoomStatus.Lobby)
                {
                    RoomMember? member = room.FindMember(playerId);
                    if (member != null)
                    {
                        room.Members.Remove(member);
                    }
                    if (room.Members.Count == 0)
                    {
                        room.Status = RoomStatus.Finished;
                        closeRoom = true;
                    }
                    else if (room.HostPlayerId == playerId)
                    {
                        room.HostPlayerId = room.Members[0].PlayerId;
                    }
                    room.Version++;
                    await SaveAsync(room);
                    if (!closeRoom)
                    {
                        outcome = BuildOutcome(room, "LeaveRoom", new List<GameEvent>());
                    }
                }
                else if (room.Status == RoomStatus.InProgress && room.Game != null)
                {
                    GameSession game = room.Game;
                    Player? player = game.State.FindPlayer(playerId);
                    IReadOnlyList<GameEvent> events = new List<GameEvent>();
                    if (player != null && !player.IsBankrupt)
                    {
                        events = game.Engine.DeclareBankruptcy(playerId);
                    }
                    outcome = await CompleteCommandAsync(room, game, "LeaveRoom", events);
                }

                lock (_sync)
                {
                    _roomOfPlayer.Remove(playerId);
                    if (closeRoom)
                    {
                        _rooms.Remove(room.Code);
                    }
                }
                return outcome;
            }
            finally
            {
                room.Gate.Release();
            }
        }

        /// <summary>
        /// Runs one game command for a player. When requiresTurn is true only the player whose turn it is may send it.
        /// The action calls Monopoly.Core; if Core refuses (InvalidOperationException) the player gets the reason.
        /// </summary>
        public async Task<CommandOutcome> RunGameCommandAsync(string playerId, string command, bool requiresTurn, Func<GameSession, IReadOnlyList<GameEvent>> action)
        {
            Room room = RequireRoomOf(playerId);
            await room.Gate.WaitAsync();
            try
            {
                GameSession? game = room.Game;
                if (room.Status != RoomStatus.InProgress || game == null)
                {
                    throw new GameCommandException("Gra nie jest w toku.");
                }
                if (requiresTurn && game.Engine.CurrentPlayer.Id != playerId)
                {
                    throw new GameCommandException("To nie jest twoja tura.");
                }

                IReadOnlyList<GameEvent> events;
                try
                {
                    events = action(game);
                }
                catch (InvalidOperationException ex)
                {
                    throw new GameCommandException("Niedozwolona komenda: " + ex.Message);
                }
                catch (ArgumentException ex)
                {
                    throw new GameCommandException("Niepoprawne dane komendy: " + ex.Message);
                }

                return await CompleteCommandAsync(room, game, command, events);
            }
            finally
            {
                room.Gate.Release();
            }
        }

        /// <summary>
        /// Called by the background clock about once a second. Settles every room whose auction or turn time has run out
        /// and returns the updates to broadcast.
        /// </summary>
        public async Task<IReadOnlyList<CommandOutcome>> TickAsync()
        {
            List<Room> rooms;
            lock (_sync)
            {
                rooms = new List<Room>(_rooms.Values);
            }

            List<CommandOutcome> outcomes = new List<CommandOutcome>();
            foreach (Room room in rooms)
            {
                if (room.Status != RoomStatus.InProgress || room.Game == null)
                {
                    continue;
                }

                await room.Gate.WaitAsync();
                try
                {
                    GameSession? game = room.Game;
                    if (room.Status != RoomStatus.InProgress || game == null)
                    {
                        continue;
                    }

                    DateTime now = _time.GetUtcNow().UtcDateTime;
                    IReadOnlyList<GameEvent>? events = null;
                    string command = string.Empty;
                    int grace = ContentOf(room).Rules.DisconnectedGraceSeconds;
                    UpdateDisconnections(room, now);
                    try
                    {
                        string? gone = FindGoneForGood(room, game, now, ContentOf(room).Rules.DisconnectedEliminationSeconds);
                        if (gone != null)
                        {
                            command = "AbsentEliminated";
                            events = game.Engine.DeclareBankruptcy(gone);
                        }
                        else if (grace > 0 && game.Engine.Phase == TurnPhase.Auction)
                        {
                            string? absent = FindAbsentBidder(room, game, now, grace);
                            if (absent != null)
                            {
                                command = "AbsentPassAuction";
                                events = game.Engine.PassAuction(absent);
                            }
                        }
                        else if (grace > 0 && IsAbsent(room, game.Engine.CurrentPlayer.Id, now, grace))
                        {
                            command = "AbsentSkipTurn";
                            events = game.Engine.ForceEndTurn();
                        }

                        if (events != null)
                        {
                            // Settled by the absence rule above.
                        }
                        else if (game.Engine.Phase == TurnPhase.Auction)
                        {
                            if (room.AuctionDeadlineUtc.HasValue && room.AuctionDeadlineUtc.Value <= now)
                            {
                                command = "AuctionTimeout";
                                events = game.Engine.ExpireAuction();
                            }
                        }
                        else if (room.TurnDeadlineUtc.HasValue && room.TurnDeadlineUtc.Value <= now)
                        {
                            command = "TurnTimeout";
                            events = game.Engine.ForceEndTurn();
                        }
                    }
                    catch (InvalidOperationException ex)
                    {
                        _logger.LogError(ex, "The clock could not settle room {Code}.", room.Code);
                        room.TurnDeadlineUtc = null;
                        room.AuctionDeadlineUtc = null;
                    }

                    if (events != null)
                    {
                        outcomes.Add(await CompleteCommandAsync(room, game, command, events));
                    }
                }
                finally
                {
                    room.Gate.Release();
                }
            }
            return outcomes;
        }

        /// <summary>Call inside room.Gate. Remembers since when each player of a running game is disconnected.</summary>
        private void UpdateDisconnections(Room room, DateTime now)
        {
            // Nobody there (for example right after a server restart): nobody is "absent" yet, the clocks start with the first return.
            bool anyoneConnected = false;
            foreach (RoomMember member in room.Members)
            {
                if (_connections.IsConnected(member.PlayerId))
                {
                    anyoneConnected = true;
                }
            }
            if (!anyoneConnected)
            {
                room.DisconnectedSinceUtc.Clear();
                return;
            }

            foreach (RoomMember member in room.Members)
            {
                if (_connections.IsConnected(member.PlayerId))
                {
                    room.DisconnectedSinceUtc.Remove(member.PlayerId);
                }
                else if (!room.DisconnectedSinceUtc.ContainsKey(member.PlayerId))
                {
                    room.DisconnectedSinceUtc[member.PlayerId] = now;
                }
            }
        }

        private static bool IsAbsent(Room room, string playerId, DateTime now, int graceSeconds)
        {
            DateTime since;
            return room.DisconnectedSinceUtc.TryGetValue(playerId, out since) && since.AddSeconds(graceSeconds) <= now;
        }

        /// <summary>A player who has been away longer than the elimination time (they are thrown out of the game), or null.</summary>
        private static string? FindGoneForGood(Room room, GameSession game, DateTime now, int eliminationSeconds)
        {
            if (eliminationSeconds <= 0)
            {
                return null;
            }
            foreach (Player player in game.State.Players)
            {
                if (!player.IsBankrupt && IsAbsent(room, player.Id, now, eliminationSeconds))
                {
                    return player.Id;
                }
            }
            return null;
        }

        /// <summary>The first auction participant who has been away longer than the grace time and may still give up (not the high bidder).</summary>
        private static string? FindAbsentBidder(Room room, GameSession game, DateTime now, int graceSeconds)
        {
            AuctionState? auction = game.Engine.Auction;
            if (auction == null)
            {
                return null;
            }
            foreach (string id in auction.ParticipantIds)
            {
                Player? player = game.State.FindPlayer(id);
                if (player == null || player.IsBankrupt || auction.PassedIds.Contains(id) || auction.HighBidderId == id)
                {
                    continue;
                }
                if (IsAbsent(room, id, now, graceSeconds))
                {
                    return id;
                }
            }
            return null;
        }

        /// <summary>Call inside room.Gate: finishes a command (or a clock event): status, clocks, version, save, update.</summary>
        private async Task<CommandOutcome> CompleteCommandAsync(Room room, GameSession game, string command, IReadOnlyList<GameEvent> events)
        {
            if (game.Engine.IsGameOver)
            {
                room.Status = RoomStatus.Finished;
            }
            UpdateDeadlines(room, game, events);
            room.Version++;
            await SaveAsync(room);
            return BuildOutcome(room, command, events);
        }

        /// <summary>
        /// The turn clock starts with every turn and restarts at every roll; the auction clock starts with the auction
        /// and restarts at every bid. While an auction runs the turn clock waits.
        /// </summary>
        private void UpdateDeadlines(Room room, GameSession game, IReadOnlyList<GameEvent> events)
        {
            DateTime now = _time.GetUtcNow().UtcDateTime;
            GameRules rules = ContentOf(room).Rules;

            if (game.Engine.IsGameOver || room.Status != RoomStatus.InProgress)
            {
                room.TurnDeadlineUtc = null;
                room.AuctionDeadlineUtc = null;
                return;
            }

            foreach (GameEvent gameEvent in events)
            {
                // The turn clock starts with the turn and starts again at every roll (also after a double)
                // and when an auction is over. The last of these events in the update wins.
                if ((gameEvent is DiceRolled || gameEvent is TurnStarted || gameEvent is AuctionWon || gameEvent is AuctionEndedWithoutSale)
                    && rules.TurnTimeLimitSeconds > 0)
                {
                    room.TurnDeadlineUtc = now.AddSeconds(rules.TurnTimeLimitSeconds);
                }
                else if ((gameEvent is AuctionStarted || gameEvent is AuctionBidPlaced) && rules.AuctionSeconds > 0)
                {
                    room.AuctionDeadlineUtc = now.AddSeconds(rules.AuctionSeconds);
                }
            }

            if (game.Engine.Phase != TurnPhase.Auction)
            {
                room.AuctionDeadlineUtc = null;
            }
            else if (!room.AuctionDeadlineUtc.HasValue && rules.AuctionSeconds > 0)
            {
                room.AuctionDeadlineUtc = now.AddSeconds(rules.AuctionSeconds);
            }
        }

        /// <summary>Clocks are not saved: after a restart a running auction or a finished roll gets a fresh clock.</summary>
        private void ResetDeadlinesAfterRestore(Room room)
        {
            room.TurnDeadlineUtc = null;
            room.AuctionDeadlineUtc = null;
            if (room.Status != RoomStatus.InProgress || room.Game == null)
            {
                return;
            }

            DateTime now = _time.GetUtcNow().UtcDateTime;
            TurnPhase phase = room.Game.Engine.Phase;
            GameRules restoredRules = ContentOf(room).Rules;
            if (phase == TurnPhase.Auction && restoredRules.AuctionSeconds > 0)
            {
                room.AuctionDeadlineUtc = now.AddSeconds(restoredRules.AuctionSeconds);
            }
            StartTurnClock(room);
        }

        private void StartTurnClock(Room room)
        {
            int limit = ContentOf(room).Rules.TurnTimeLimitSeconds;
            if (limit > 0)
            {
                room.TurnDeadlineUtc = _time.GetUtcNow().UtcDateTime.AddSeconds(limit);
            }
        }

        /// <summary>The room's config as text (the host's custom one, or the default). Any member may read it.</summary>
        public RoomConfigDto GetRoomConfig(string playerId)
        {
            Room room = RequireRoomOf(playerId);
            if (room.CustomConfig != null)
            {
                return room.CustomConfig;
            }
            RoomConfigDto dto = new RoomConfigDto();
            dto.BoardJson = _content.BoardJson;
            dto.CardsJson = _content.CardsJson;
            dto.RulesJson = _content.RulesJson;
            return dto;
        }

        /// <summary>Host only, before the game starts: the room goes back to the server's default board, cards and rules.</summary>
        public async Task<CommandOutcome> ResetRoomConfigAsync(string playerId)
        {
            Room room = RequireRoomOf(playerId);
            await room.Gate.WaitAsync();
            try
            {
                if (room.HostPlayerId != playerId)
                {
                    throw new GameCommandException("Tylko gospodarz pokoju może zmieniać ustawienia.");
                }
                if (room.Status != RoomStatus.Lobby)
                {
                    throw new GameCommandException("Ustawienia można zmieniać tylko przed rozpoczęciem gry.");
                }

                room.CustomConfig = null;
                room.CustomContent = null;
                room.ConfigVersion++;
                room.Version++;
                await SaveAsync(room);
                return BuildOutcome(room, "ResetRoomConfig", new List<GameEvent>());
            }
            finally
            {
                room.Gate.Release();
            }
        }

        /// <summary>Host only, before the game starts. The text is checked as thoroughly as a real game start would.</summary>
        public async Task<CommandOutcome> SetRoomConfigAsync(string playerId, RoomConfigDto config)
        {
            Room room = RequireRoomOf(playerId);
            await room.Gate.WaitAsync();
            try
            {
                if (room.HostPlayerId != playerId)
                {
                    throw new GameCommandException("Tylko gospodarz pokoju może zmieniać ustawienia.");
                }
                if (room.Status != RoomStatus.Lobby)
                {
                    throw new GameCommandException("Ustawienia można zmieniać tylko przed rozpoczęciem gry.");
                }
                if (config == null)
                {
                    throw new GameCommandException("Brak ustawień.");
                }

                GameContent content = BuildCustomContent(config);
                room.CustomConfig = config;
                room.CustomContent = content;
                room.ConfigVersion++;
                room.Version++;
                await SaveAsync(room);
                return BuildOutcome(room, "SetRoomConfig", new List<GameEvent>());
            }
            finally
            {
                room.Gate.Release();
            }
        }

        private GameContent BuildCustomContent(RoomConfigDto config)
        {
            try
            {
                GameContent content = GameContent.FromJson(config.BoardJson ?? string.Empty, config.CardsJson ?? string.Empty, config.RulesJson ?? string.Empty);

                // A trial start: the engine checks the board with the rules and the cards with the board.
                GameState state = new GameState(content.Board);
                state.AddPlayer(new Player("trial1", "Trial 1", content.Rules.StartingCash));
                state.AddPlayer(new Player("trial2", "Trial 2", content.Rules.StartingCash));
                CardDeck deck = CardDeck.CreateShuffled(content.CardsOfDeck(DeckNames.Chance), _dice);
                CardDeck fundDeck = CardDeck.CreateShuffled(content.CardsOfDeck(DeckNames.Fund), _dice);
                TurnEngine trial = new TurnEngine(state, _dice, content.Rules, deck, fundDeck.AllCards.Count > 0 ? fundDeck : null);
                return content;
            }
            catch (GameCommandException)
            {
                throw;
            }
            catch (Exception ex)
            {
                throw new GameCommandException("Niepoprawne ustawienia: " + ex.Message);
            }
        }

        /// <summary>Saves the player's pawn picture and returns the state of their room (null when they have none) to broadcast.</summary>
        public async Task<CommandOutcome?> SetAvatarAsync(string playerId, byte[] png)
        {
            _avatars.Save(playerId, png);
            return await GetStateAsync(playerId, "SetAvatar");
        }

        /// <summary>The current state of the player's room without changing anything (reconnect, presence). Null when they have no room.</summary>
        public async Task<CommandOutcome?> GetStateAsync(string playerId, string command)
        {
            Room? room = FindRoomOf(playerId);
            if (room == null)
            {
                return null;
            }
            await room.Gate.WaitAsync();
            try
            {
                return BuildOutcome(room, command, new List<GameEvent>());
            }
            finally
            {
                room.Gate.Release();
            }
        }

        // ---------- internals ----------

        private CommandOutcome BuildOutcome(Room room, string command, IReadOnlyList<GameEvent> events)
        {
            RoomUpdateDto update = StateMapper.ToUpdate(room, command, events, ContentOf(room).Rules, _connections.IsConnected, _avatars.GetHash, _time.GetUtcNow().UtcDateTime);
            return new CommandOutcome(room.Code, events, update);
        }

        /// <summary>Persistence problems are logged, not thrown: the game in memory stays authoritative and the next save retries.</summary>
        private async Task SaveAsync(Room room)
        {
            try
            {
                await _store.SaveAsync(room);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Could not save room {Code}.", room.Code);
            }
        }

        private Room FindRoom(string roomCode)
        {
            string code = (roomCode ?? string.Empty).Trim().ToUpperInvariant();
            lock (_sync)
            {
                Room? room;
                if (!_rooms.TryGetValue(code, out room))
                {
                    throw new GameCommandException("Nie ma pokoju o kodzie " + code + ".");
                }
                return room;
            }
        }

        private Room? FindRoomOf(string playerId)
        {
            lock (_sync)
            {
                string? code;
                Room? room;
                if (_roomOfPlayer.TryGetValue(playerId, out code) && _rooms.TryGetValue(code, out room))
                {
                    return room;
                }
                return null;
            }
        }

        private Room RequireRoomOf(string playerId)
        {
            Room? room = FindRoomOf(playerId);
            if (room == null)
            {
                throw new GameCommandException("Nie jesteś w żadnym pokoju.");
            }
            return room;
        }

        /// <summary>Call inside lock (_sync). A player may sit in only one unfinished room.</summary>
        private void RequireNoUnfinishedRoom(string playerId)
        {
            string? code;
            Room? existing;
            if (_roomOfPlayer.TryGetValue(playerId, out code) && _rooms.TryGetValue(code, out existing) && existing.Status != RoomStatus.Finished)
            {
                throw new GameCommandException("Jesteś już w pokoju " + code + ".");
            }
        }

        /// <summary>Call inside lock (_sync).</summary>
        private string NewCode()
        {
            for (int attempt = 0; attempt < CodeAttempts; attempt++)
            {
                char[] chars = new char[CodeLength];
                for (int i = 0; i < CodeLength; i++)
                {
                    chars[i] = CodeAlphabet[RandomNumberGenerator.GetInt32(CodeAlphabet.Length)];
                }
                string code = new string(chars);
                if (!_rooms.ContainsKey(code))
                {
                    return code;
                }
            }
            throw new GameCommandException("Nie udało się utworzyć kodu pokoju. Spróbuj ponownie.");
        }
    }
}
