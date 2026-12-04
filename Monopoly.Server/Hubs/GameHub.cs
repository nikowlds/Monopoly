using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.SignalR;
using Monopoly.Core.Events;
using Monopoly.Contracts;
using Monopoly.Core.Trading;
using Monopoly.Server.Data;
using Monopoly.Server.Dto;
using Monopoly.Server.Game;
using Monopoly.Server.Services;

namespace Monopoly.Server.Hubs
{
    /// <summary>
    /// The only door into the game. Clients send commands; the server checks who may send them and lets Monopoly.Core
    /// decide. A refused command throws HubException (the caller gets the reason). A successful one is answered with
    /// an "Update" message sent to everybody in the room: the new domain events plus the full state.
    /// The caller is identified by the token given when connecting (see PlayerService).
    /// </summary>
    public class GameHub : Hub
    {
        public const string UpdateMethod = "Update";

        private readonly RoomService _rooms;
        private readonly ConnectionRegistry _connections;

        public GameHub(RoomService rooms, ConnectionRegistry connections)
        {
            _rooms = rooms;
            _connections = connections;
        }

        // ---------- connection ----------

        public override async Task OnConnectedAsync()
        {
            PlayerAccount? account = null;
            HttpContext? http = Context.GetHttpContext();
            object? stored;
            if (http != null && http.Items.TryGetValue(ServerApp.PlayerItemKey, out stored))
            {
                account = stored as PlayerAccount;
            }
            if (account == null)
            {
                Context.Abort();
                return;
            }

            Context.Items[ServerApp.PlayerItemKey] = account;
            _connections.Add(account.Id, Context.ConnectionId);

            // A player coming back finds their room again and gets the current state.
            CommandOutcome? outcome = await _rooms.GetStateAsync(account.Id, "Connected");
            if (outcome != null)
            {
                await Groups.AddToGroupAsync(Context.ConnectionId, outcome.RoomCode);
                await Clients.Group(outcome.RoomCode).SendAsync(UpdateMethod, outcome.Update);
            }
            await base.OnConnectedAsync();
        }

        public override async Task OnDisconnectedAsync(Exception? exception)
        {
            PlayerAccount? account = FindAccount();
            if (account != null)
            {
                _connections.Remove(account.Id, Context.ConnectionId);
                CommandOutcome? outcome = await _rooms.GetStateAsync(account.Id, "Disconnected");
                if (outcome != null)
                {
                    await Clients.Group(outcome.RoomCode).SendAsync(UpdateMethod, outcome.Update);
                }
            }
            await base.OnDisconnectedAsync(exception);
        }

        // ---------- lobby ----------

        /// <summary>Creates a room with the caller as host. Returns the room code.</summary>
        public async Task<string> CreateRoom()
        {
            PlayerAccount me = Me;
            CommandOutcome outcome = await SendAsync(() => _rooms.CreateRoomAsync(me), true);
            return outcome.RoomCode;
        }

        /// <summary>Joins a room that has not started yet. Returns the room code.</summary>
        public async Task<string> JoinRoom(string roomCode)
        {
            PlayerAccount me = Me;
            CommandOutcome outcome = await SendAsync(() => _rooms.JoinRoomAsync(me, roomCode), true);
            return outcome.RoomCode;
        }

        /// <summary>Host only.</summary>
        public async Task StartGame()
        {
            PlayerAccount me = Me;
            await SendAsync(() => _rooms.StartGameAsync(me.Id), false);
        }

        /// <summary>
        /// Leaves the room for good: removed in the lobby, bankruptcy in a running game. The caller stops getting updates
        /// of that room and may create or join another one.
        /// </summary>
        public async Task LeaveRoom()
        {
            PlayerAccount me = Me;
            CommandOutcome? outcome;
            string? code = null;
            try
            {
                outcome = await _rooms.LeaveRoomAsync(me.Id);
            }
            catch (GameCommandException ex)
            {
                throw new HubException(ex.Message);
            }
            if (outcome != null)
            {
                code = outcome.RoomCode;
                await Clients.Group(code).SendAsync(UpdateMethod, outcome.Update);
                await Groups.RemoveFromGroupAsync(Context.ConnectionId, code);
            }
        }

        // ---------- turn commands (only the player whose turn it is) ----------

        public async Task RollDice()
        {
            await TurnCommand("RollDice", game => game.Engine.Roll());
        }

        public async Task BuyProperty()
        {
            await TurnCommand("BuyProperty", game => game.Engine.BuyCurrentSpace());
        }

        public async Task DeclineBuy()
        {
            await TurnCommand("DeclineBuy", game => game.Engine.DeclinePurchase());
        }

        public async Task BuildHouse(int spaceIndex)
        {
            await TurnCommand("BuildHouse", game => game.Engine.Build(spaceIndex));
        }

        public async Task SellHouse(int spaceIndex)
        {
            await TurnCommand("SellHouse", game => game.Engine.SellBuilding(spaceIndex));
        }

        public async Task SellProperty(int spaceIndex)
        {
            await TurnCommand("SellProperty", game => game.Engine.SellProperty(spaceIndex));
        }

        public async Task MortgageProperty(int spaceIndex)
        {
            await TurnCommand("MortgageProperty", game => game.Engine.Mortgage(spaceIndex));
        }

        public async Task RedeemProperty(int spaceIndex)
        {
            await TurnCommand("RedeemProperty", game => game.Engine.Redeem(spaceIndex));
        }

        public async Task PayJailFine()
        {
            await TurnCommand("PayJailFine", game => game.Engine.PayJailFine());
        }

        public async Task UseJailCard()
        {
            await TurnCommand("UseJailCard", game => game.Engine.UseGetOutOfJailCard());
        }

        public async Task EndTurn()
        {
            await TurnCommand("EndTurn", game => game.Engine.EndTurn());
        }

        // ---------- pawn picture and room settings ----------

        /// <summary>Uploads the caller's pawn picture (PNG, up to 256 KB). Everybody in the room gets the new picture.</summary>
        public async Task SetAvatar(byte[] png)
        {
            PlayerAccount me = Me;
            CommandOutcome? outcome;
            try
            {
                outcome = await _rooms.SetAvatarAsync(me.Id, png);
            }
            catch (GameCommandException ex)
            {
                throw new HubException(ex.Message);
            }
            if (outcome != null)
            {
                await Clients.Group(outcome.RoomCode).SendAsync(UpdateMethod, outcome.Update);
            }
        }

        /// <summary>The room's board, cards and rules as JSON text.</summary>
        public Task<RoomConfigDto> GetRoomConfig()
        {
            PlayerAccount me = Me;
            try
            {
                return Task.FromResult(_rooms.GetRoomConfig(me.Id));
            }
            catch (GameCommandException ex)
            {
                throw new HubException(ex.Message);
            }
        }

        /// <summary>Host only, in the lobby: replaces the room's board, cards and rules (checked before they are accepted).</summary>
        public async Task SetRoomConfig(RoomConfigDto config)
        {
            PlayerAccount me = Me;
            await SendAsync(() => _rooms.SetRoomConfigAsync(me.Id, config), false);
        }

        /// <summary>Host only, in the lobby: back to the server's default board, cards and rules.</summary>
        public async Task ResetRoomConfig()
        {
            PlayerAccount me = Me;
            await SendAsync(() => _rooms.ResetRoomConfigAsync(me.Id), false);
        }

        // ---------- commands any player in the game may send ----------

        /// <summary>A bid in the running auction (every active player may bid).</summary>
        public async Task Bid(int amount)
        {
            PlayerAccount me = Me;
            await AnyTimeCommand("Bid", game => game.Engine.PlaceBid(me.Id, amount));
        }

        /// <summary>The caller gives up the running auction.</summary>
        public async Task PassAuction()
        {
            PlayerAccount me = Me;
            await AnyTimeCommand("PassAuction", game => game.Engine.PassAuction(me.Id));
        }

        /// <summary>The bankruptcy button: the caller loses at once, in or out of turn.</summary>
        public async Task DeclareBankruptcy()
        {
            PlayerAccount me = Me;
            await AnyTimeCommand("DeclareBankruptcy", game => game.Engine.DeclareBankruptcy(me.Id));
        }

        /// <summary>Proposes a trade to another player. Returns the offer id.</summary>
        public async Task<int> ProposeTrade(string targetPlayerId, TradeSideDto offered, TradeSideDto requested)
        {
            PlayerAccount me = Me;
            TradeSide give = StateMapper.FromDto(offered);
            TradeSide ask = StateMapper.FromDto(requested);
            CommandOutcome outcome = await AnyTimeCommand("ProposeTrade", game =>
            {
                TradeOffer offer;
                return game.Trades.Propose(me.Id, targetPlayerId, give, ask, out offer);
            });
            return outcome.Events.OfType<TradeProposed>().Single().OfferId;
        }

        public async Task AcceptTrade(int offerId)
        {
            PlayerAccount me = Me;
            await AnyTimeCommand("AcceptTrade", game => game.Trades.Accept(offerId, me.Id));
        }

        public async Task RejectTrade(int offerId)
        {
            PlayerAccount me = Me;
            await AnyTimeCommand("RejectTrade", game => game.Trades.Reject(offerId, me.Id));
        }

        /// <summary>The proposer withdraws an offer that is still open.</summary>
        public async Task CancelTrade(int offerId)
        {
            PlayerAccount me = Me;
            await AnyTimeCommand("CancelTrade", game => game.Trades.Cancel(offerId, me.Id));
        }

        // ---------- helpers ----------

        private PlayerAccount? FindAccount()
        {
            object? stored;
            if (Context.Items.TryGetValue(ServerApp.PlayerItemKey, out stored))
            {
                return stored as PlayerAccount;
            }
            return null;
        }

        private PlayerAccount Me
        {
            get
            {
                PlayerAccount? account = FindAccount();
                if (account == null)
                {
                    throw new HubException("Nie rozpoznano gracza. Połącz się ponownie z tokenem.");
                }
                return account;
            }
        }

        private async Task<CommandOutcome> TurnCommand(string name, Func<GameSession, IReadOnlyList<GameEvent>> action)
        {
            PlayerAccount me = Me;
            return await SendAsync(() => _rooms.RunGameCommandAsync(me.Id, name, true, action), false);
        }

        private async Task<CommandOutcome> AnyTimeCommand(string name, Func<GameSession, IReadOnlyList<GameEvent>> action)
        {
            PlayerAccount me = Me;
            return await SendAsync(() => _rooms.RunGameCommandAsync(me.Id, name, false, action), false);
        }

        /// <summary>Runs the work, turns a refusal into a HubException and broadcasts the update to the room.</summary>
        private async Task<CommandOutcome> SendAsync(Func<Task<CommandOutcome>> work, bool addCallerToGroup)
        {
            CommandOutcome outcome;
            try
            {
                outcome = await work();
            }
            catch (GameCommandException ex)
            {
                throw new HubException(ex.Message);
            }

            if (addCallerToGroup)
            {
                await Groups.AddToGroupAsync(Context.ConnectionId, outcome.RoomCode);
            }
            await Clients.Group(outcome.RoomCode).SendAsync(UpdateMethod, outcome.Update);
            return outcome;
        }
    }
}
