using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Monopoly.Server;
using Monopoly.Contracts;
using Monopoly.Server.Dto;
using Monopoly.Tests.Helpers;
using Xunit;

namespace Monopoly.Tests
{
    /// <summary>
    /// The real server (SignalR over WebSockets, SQLite in a temp file) with real SignalR clients.
    /// Dice are seeded, so every test plays the same game each time.
    /// </summary>
    public class ServerIntegrationTests
    {
        // ---------- helpers ----------

        private static async Task<string> StartGameAsync(HubTestClient host, HubTestClient guest)
        {
            string code = await host.InvokeAsync<string>("CreateRoom");
            await host.WaitForAsync(u => u.State.Members.Count == 1);
            await guest.InvokeAsync<string>("JoinRoom", code);
            await host.WaitForAsync(u => u.State.Members.Count == 2);
            await guest.WaitForAsync(u => u.State.Members.Count == 2);
            await host.InvokeAsync("StartGame");
            await host.WaitForAsync(u => u.State.Status == "InProgress");
            await guest.WaitForAsync(u => u.State.Status == "InProgress");
            return code;
        }

        /// <summary>Plays one whole turn of the player (rolls again after doubles, buys or declines, ends the turn).</summary>
        private static async Task PlayTurnAsync(HubTestClient actor)
        {
            // The update that hands the turn over may still be on its way to this client.
            await actor.WaitForAsync(u => u.State.Game != null && u.State.Game.CurrentPlayerId == actor.PlayerId);
            for (int guard = 0; guard < 40; guard++)
            {
                GameStateDto game = actor.LastUpdate!.State.Game!;
                Assert.Equal(actor.PlayerId, game.CurrentPlayerId);
                if (game.IsGameOver)
                {
                    return;
                }
                if (game.PendingPurchaseSpaceIndex.HasValue)
                {
                    try
                    {
                        await actor.SendAsync("BuyProperty");
                    }
                    catch (HubException)
                    {
                        await actor.SendAsync("DeclineBuy");
                    }
                    continue;
                }
                if (game.Phase == "AwaitingRoll")
                {
                    await actor.SendAsync("RollDice");
                    continue;
                }
                await actor.SendAsync("EndTurn");
                return;
            }
            Assert.Fail("The turn did not end.");
        }

        private static async Task WaitForSameVersionAsync(params HubTestClient[] clients)
        {
            DateTime deadline = DateTime.UtcNow.AddSeconds(8);
            while (DateTime.UtcNow < deadline)
            {
                int first = clients[0].LastVersion;
                if (first > 0 && clients.All(c => c.LastVersion == first))
                {
                    return;
                }
                await Task.Delay(10);
            }
            throw new TimeoutException("The clients did not reach the same version.");
        }

        private static string GameJson(HubTestClient client)
        {
            return JsonSerializer.Serialize(client.LastUpdate!.State.Game);
        }

        // ---------- identity ----------

        [Fact]
        public async Task CreatingAnIdentity_NeedsAReasonableName()
        {
            await using ServerTestHost host = await ServerTestHost.StartAsync(ServerTestHost.NewDatabasePath(), 1);
            using (HttpClient http = new HttpClient())
            {
                string url = host.BaseUrl + ServerApp.CreatePlayerPath;

                HttpResponseMessage blank = await http.PostAsJsonAsync(url, new CreatePlayerRequest { Name = "   " });
                HttpResponseMessage tooLong = await http.PostAsJsonAsync(url, new CreatePlayerRequest { Name = new string('x', 100) });
                HttpResponseMessage good = await http.PostAsJsonAsync(url, new CreatePlayerRequest { Name = "  Ala  " });
                CreatePlayerResponse? identity = await good.Content.ReadFromJsonAsync<CreatePlayerResponse>();

                Assert.Equal(HttpStatusCode.BadRequest, blank.StatusCode);
                Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
                Assert.Equal(HttpStatusCode.OK, good.StatusCode);
                Assert.Equal("Ala", identity!.Name);
                Assert.False(string.IsNullOrEmpty(identity.Token));
                Assert.False(string.IsNullOrEmpty(identity.PlayerId));
            }
        }

        [Fact]
        public async Task ConnectingWithAnUnknownToken_IsRefused()
        {
            await using ServerTestHost host = await ServerTestHost.StartAsync(ServerTestHost.NewDatabasePath(), 1);
            HubConnection connection = HubTestClient.BuildConnection(host.HubUrl, "not-a-real-token");

            await Assert.ThrowsAnyAsync<Exception>(() => connection.StartAsync());

            await connection.DisposeAsync();
        }

        // ---------- lobby ----------

        [Fact]
        public async Task Lobby_FollowsTheRules()
        {
            await using ServerTestHost host = await ServerTestHost.StartAsync(ServerTestHost.NewDatabasePath(), 1);
            await using HubTestClient alice = await HubTestClient.CreateAsync(host, "Ala");
            await using HubTestClient bob = await HubTestClient.CreateAsync(host, "Bob");
            await using HubTestClient carol = await HubTestClient.CreateAsync(host, "Ola");

            string code = await alice.InvokeAsync<string>("CreateRoom");
            RoomUpdateDto created = await alice.WaitForAsync(u => u.State.Members.Count == 1);
            Assert.Equal(code, created.RoomCode);
            Assert.Equal("Lobby", created.State.Status);
            Assert.Equal(alice.PlayerId, created.State.HostPlayerId);
            Assert.Null(created.State.Game);

            // Not enough players, already in a room, no such room.
            await Assert.ThrowsAsync<HubException>(() => alice.InvokeAsync("StartGame"));
            await Assert.ThrowsAsync<HubException>(() => alice.InvokeAsync<string>("CreateRoom"));
            await Assert.ThrowsAsync<HubException>(() => bob.InvokeAsync<string>("JoinRoom", "ZZZZZ"));

            // The code works in lower case too.
            await bob.InvokeAsync<string>("JoinRoom", code.ToLowerInvariant());
            RoomUpdateDto joined = await alice.WaitForAsync(u => u.State.Members.Count == 2);
            Assert.Equal(new string[] { "Ala", "Bob" }, joined.State.Members.Select(m => m.Name).ToArray());
            Assert.Equal(new int[] { 0, 1 }, joined.State.Members.Select(m => m.Seat).ToArray());
            Assert.All(joined.State.Members, m => Assert.True(m.Connected));

            // Only the host starts the game.
            await Assert.ThrowsAsync<HubException>(() => bob.InvokeAsync("StartGame"));
            await alice.InvokeAsync("StartGame");
            RoomUpdateDto started = await bob.WaitForAsync(u => u.State.Status == "InProgress");
            Assert.Equal(2, started.State.Game!.Players.Count);
            Assert.Equal(alice.PlayerId, started.State.Game.CurrentPlayerId);

            // Nobody joins a running game; a player without a room cannot play.
            await Assert.ThrowsAsync<HubException>(() => carol.InvokeAsync<string>("JoinRoom", code));
            HubException noRoom = await Assert.ThrowsAsync<HubException>(() => carol.InvokeAsync("RollDice"));
            Assert.Contains("pokoju", noRoom.Message);
        }

        [Fact]
        public async Task Room_HoldsAtMostTheConfiguredNumberOfPlayers()
        {
            await using ServerTestHost host = await ServerTestHost.StartAsync(ServerTestHost.NewDatabasePath(), 1);
            List<HubTestClient> clients = new List<HubTestClient>();
            try
            {
                HubTestClient hostClient = await HubTestClient.CreateAsync(host, "Gospodarz");
                clients.Add(hostClient);
                string code = await hostClient.InvokeAsync<string>("CreateRoom");
                RoomUpdateDto created = await hostClient.WaitForAsync(u => u.State.Members.Count == 1);
                int max = created.State.MaxPlayers;
                Assert.True(max >= 2);

                for (int i = 1; i < max; i++)
                {
                    HubTestClient guest = await HubTestClient.CreateAsync(host, "Gracz" + i);
                    clients.Add(guest);
                    await guest.InvokeAsync<string>("JoinRoom", code);
                }
                await hostClient.WaitForAsync(u => u.State.Members.Count == max);

                HubTestClient extra = await HubTestClient.CreateAsync(host, "Nadmiarowy");
                clients.Add(extra);
                HubException full = await Assert.ThrowsAsync<HubException>(() => extra.InvokeAsync<string>("JoinRoom", code));
                Assert.Contains("pełny", full.Message);
            }
            finally
            {
                foreach (HubTestClient client in clients)
                {
                    await client.DisposeAsync();
                }
            }
        }

        // ---------- playing ----------

        [Fact]
        public async Task TwoClients_PlayTheFirstTurns_AndBothSeeTheSameGame()
        {
            await using ServerTestHost host = await ServerTestHost.StartAsync(ServerTestHost.NewDatabasePath(), 1);
            await using HubTestClient alice = await HubTestClient.CreateAsync(host, "Ala");
            await using HubTestClient bob = await HubTestClient.CreateAsync(host, "Bob");
            await StartGameAsync(alice, bob);

            const int turns = 6;
            for (int turn = 0; turn < turns; turn++)
            {
                HubTestClient actor = (turn % 2 == 0) ? alice : bob;
                await PlayTurnAsync(actor);
            }
            await WaitForSameVersionAsync(alice, bob);

            // Both clients got every event, and the same full state.
            foreach (HubTestClient client in new HubTestClient[] { alice, bob })
            {
                List<string> types = client.AllUpdates.SelectMany(u => u.Events).Select(e => e.Type).ToList();
                Assert.Equal(turns, types.Count(t => t == "TurnEnded"));
                Assert.True(types.Count(t => t == "DiceRolled") >= turns);
            }
            Assert.Equal(GameJson(alice), GameJson(bob));

            GameStateDto game = alice.LastUpdate!.State.Game!;
            Assert.Equal(alice.PlayerId, game.CurrentPlayerId);
            Assert.Equal("AwaitingRoll", game.Phase);
            Assert.False(game.IsGameOver);
            Assert.Equal(2, game.Players.Count);

            // Event payloads carry the Core data.
            EventDto rolled = alice.AllUpdates.SelectMany(u => u.Events).First(e => e.Type == "DiceRolled");
            Assert.True(rolled.Data.GetProperty("die1").GetInt32() >= 1);
            Assert.False(string.IsNullOrEmpty(rolled.Data.GetProperty("playerId").GetString()));
        }

        [Fact]
        public async Task CommandsFromThePlayerWhoseTurnItIsNot_AreRefused()
        {
            await using ServerTestHost host = await ServerTestHost.StartAsync(ServerTestHost.NewDatabasePath(), 1);
            await using HubTestClient alice = await HubTestClient.CreateAsync(host, "Ala");
            await using HubTestClient bob = await HubTestClient.CreateAsync(host, "Bob");
            await StartGameAsync(alice, bob);
            await WaitForSameVersionAsync(alice, bob);
            int version = bob.LastVersion;
            string stateBefore = GameJson(alice);

            string[] commands = new string[] { "RollDice", "EndTurn", "BuyProperty", "DeclineBuy", "PayJailFine", "UseJailCard" };
            foreach (string command in commands)
            {
                HubException refused = await Assert.ThrowsAsync<HubException>(() => bob.InvokeAsync(command));
                Assert.Contains("twoja tura", refused.Message);
            }
            await Assert.ThrowsAsync<HubException>(() => bob.InvokeAsync("BuildHouse", 1));
            await Assert.ThrowsAsync<HubException>(() => bob.InvokeAsync("SellHouse", 1));
            await Assert.ThrowsAsync<HubException>(() => bob.InvokeAsync("SellProperty", 1));

            await Task.Delay(150);
            Assert.Equal(version, bob.LastVersion);
            Assert.Equal(version, alice.LastVersion);
            Assert.Equal(stateBefore, GameJson(alice));

            // The refusals did not disturb the game: the right player can still play.
            await alice.SendAsync("RollDice");
            Assert.True(alice.LastVersion > version);
        }

        [Fact]
        public async Task CommandsThatCoreForbids_AreRefusedWithTheReason()
        {
            await using ServerTestHost host = await ServerTestHost.StartAsync(ServerTestHost.NewDatabasePath(), 1);
            await using HubTestClient alice = await HubTestClient.CreateAsync(host, "Ala");
            await using HubTestClient bob = await HubTestClient.CreateAsync(host, "Bob");
            await StartGameAsync(alice, bob);

            // It is Alice's turn, but she has not rolled yet: she cannot end the turn, buy, build or pay a fine.
            HubException endTurn = await Assert.ThrowsAsync<HubException>(() => alice.InvokeAsync("EndTurn"));
            Assert.Contains("Niedozwolona komenda", endTurn.Message);
            await Assert.ThrowsAsync<HubException>(() => alice.InvokeAsync("BuyProperty"));
            await Assert.ThrowsAsync<HubException>(() => alice.InvokeAsync("BuildHouse", 1));
            await Assert.ThrowsAsync<HubException>(() => alice.InvokeAsync("PayJailFine"));
        }

        // ---------- disconnecting ----------

        [Fact]
        public async Task ADisconnectedPlayer_DoesNotEndTheGame_AndComesBackToTheirSeat()
        {
            await using ServerTestHost host = await ServerTestHost.StartAsync(ServerTestHost.NewDatabasePath(), 1);
            await using HubTestClient alice = await HubTestClient.CreateAsync(host, "Ala");
            await using HubTestClient bob = await HubTestClient.CreateAsync(host, "Bob");
            await StartGameAsync(alice, bob);

            await bob.StopAsync();
            RoomUpdateDto away = await alice.WaitForAsync(u => u.State.Members.Any(m => m.PlayerId == bob.PlayerId && !m.Connected));
            Assert.Equal("InProgress", away.State.Status);

            // The game goes on without Bob.
            await PlayTurnAsync(alice);

            await using HubTestClient bobAgain = await HubTestClient.ConnectAsync(host, bob.PlayerId, bob.Name, bob.Token);
            RoomUpdateDto back = await bobAgain.WaitForAsync(u => u.State.Status == "InProgress");
            Assert.Equal(bob.PlayerId, back.State.Game!.Players[1].Id);
            await alice.WaitForAsync(u => u.State.Members.All(m => m.Connected));
            await WaitForSameVersionAsync(alice, bobAgain);
            Assert.Equal(GameJson(alice), GameJson(bobAgain));

            // And it is Bob's turn now: he plays from his old identity.
            Assert.Equal(bob.PlayerId, bobAgain.LastUpdate!.State.Game!.CurrentPlayerId);
            await PlayTurnAsync(bobAgain);
        }

        // ---------- saving and resuming ----------

        private sealed class SavedGame
        {
            public string AliceId = string.Empty;
            public string AliceToken = string.Empty;
            public string BobId = string.Empty;
            public string BobToken = string.Empty;
            public string RoomCode = string.Empty;
            public string GameJson = string.Empty;
            public int Version;
        }

        [Fact]
        public async Task AfterAServerRestart_TheSavedGameResumes()
        {
            string database = ServerTestHost.NewDatabasePath();
            SavedGame saved = new SavedGame();

            await using (ServerTestHost first = await ServerTestHost.StartAsync(database, 3))
            {
                await using HubTestClient alice = await HubTestClient.CreateAsync(first, "Ala");
                await using HubTestClient bob = await HubTestClient.CreateAsync(first, "Bob");
                saved.RoomCode = await StartGameAsync(alice, bob);
                for (int turn = 0; turn < 4; turn++)
                {
                    await PlayTurnAsync((turn % 2 == 0) ? alice : bob);
                }
                await WaitForSameVersionAsync(alice, bob);

                saved.AliceId = alice.PlayerId;
                saved.AliceToken = alice.Token;
                saved.BobId = bob.PlayerId;
                saved.BobToken = bob.Token;
                saved.GameJson = GameJson(alice);
                saved.Version = alice.LastVersion;
            }

            // A new server process (different dice) on the same database file.
            await using (ServerTestHost second = await ServerTestHost.StartAsync(database, 99))
            {
                await using HubTestClient alice = await HubTestClient.ConnectAsync(second, saved.AliceId, "Ala", saved.AliceToken);
                await using HubTestClient bob = await HubTestClient.ConnectAsync(second, saved.BobId, "Bob", saved.BobToken);

                RoomUpdateDto resumed = await alice.WaitForAsync(u => u.State.Status == "InProgress");
                Assert.Equal(saved.RoomCode, resumed.RoomCode);
                Assert.Equal(saved.Version, resumed.Version);
                Assert.Equal(saved.GameJson, GameJson(alice));

                // The game is alive: the player whose turn it was keeps playing.
                string currentId = resumed.State.Game!.CurrentPlayerId;
                HubTestClient actor = (currentId == alice.PlayerId) ? alice : bob;
                await PlayTurnAsync(actor);
                await WaitForSameVersionAsync(alice, bob);
                Assert.True(alice.LastVersion > saved.Version);
                Assert.NotEqual(currentId, alice.LastUpdate!.State.Game!.CurrentPlayerId);
            }
        }

        [Fact]
        public async Task AfterAServerRestart_ALobbyIsStillThere()
        {
            string database = ServerTestHost.NewDatabasePath();
            string code;
            string aliceId;
            string aliceToken;

            await using (ServerTestHost first = await ServerTestHost.StartAsync(database, 1))
            {
                await using HubTestClient alice = await HubTestClient.CreateAsync(first, "Ala");
                code = await alice.InvokeAsync<string>("CreateRoom");
                aliceId = alice.PlayerId;
                aliceToken = alice.Token;
            }

            await using (ServerTestHost second = await ServerTestHost.StartAsync(database, 1))
            {
                await using HubTestClient alice = await HubTestClient.ConnectAsync(second, aliceId, "Ala", aliceToken);
                await using HubTestClient bob = await HubTestClient.CreateAsync(second, "Bob");

                RoomUpdateDto back = await alice.WaitForAsync(u => u.State.Status == "Lobby");
                Assert.Equal(code, back.RoomCode);

                await bob.InvokeAsync<string>("JoinRoom", code);
                await alice.WaitForAsync(u => u.State.Members.Count == 2);
            }
        }

        // ---------- trading and bankruptcy over the wire ----------

        [Fact]
        public async Task Trade_CanBeProposedAnsweredAndRefused_AtAnyTime()
        {
            await using ServerTestHost host = await ServerTestHost.StartAsync(ServerTestHost.NewDatabasePath(), 1);
            await using HubTestClient alice = await HubTestClient.CreateAsync(host, "Ala");
            await using HubTestClient bob = await HubTestClient.CreateAsync(host, "Bob");
            await StartGameAsync(alice, bob);
            await WaitForSameVersionAsync(alice, bob);
            int startCash = alice.LastUpdate!.State.Game!.Players[0].Cash;

            // Bob is not the player on turn, yet he may propose.
            TradeSideDto give = new TradeSideDto { Cash = 100 };
            int rejectedId = await bob.InvokeAsync<int>("ProposeTrade", alice.PlayerId, give, new TradeSideDto());
            RoomUpdateDto open = await alice.WaitForAsync(u => u.State.Game!.OpenTrades.Count == 1);
            Assert.Equal(rejectedId, open.State.Game!.OpenTrades[0].Id);
            Assert.Equal(100, open.State.Game.OpenTrades[0].Offered.Cash);

            // The proposer cannot accept their own offer; a property they do not own cannot be offered.
            await Assert.ThrowsAsync<HubException>(() => bob.InvokeAsync("AcceptTrade", rejectedId));
            TradeSideDto stolen = new TradeSideDto { SpaceIndices = new List<int> { 1 } };
            await Assert.ThrowsAsync<HubException>(() => bob.InvokeAsync<int>("ProposeTrade", alice.PlayerId, stolen, new TradeSideDto()));

            await alice.SendAsync("RejectTrade", rejectedId);
            Assert.Empty(alice.LastUpdate!.State.Game!.OpenTrades);

            // A second offer: Bob gives 100 and asks for 10. Alice accepts. The turn does not change.
            TradeSideDto ask = new TradeSideDto { Cash = 10 };
            int acceptedId = await bob.InvokeAsync<int>("ProposeTrade", alice.PlayerId, give, ask);
            await alice.WaitForAsync(u => u.State.Game!.OpenTrades.Count == 1);
            await alice.SendAsync("AcceptTrade", acceptedId);
            await WaitForSameVersionAsync(alice, bob);

            GameStateDto game = bob.LastUpdate!.State.Game!;
            Assert.Equal(startCash + 90, game.Players[0].Cash);
            Assert.Equal(startCash - 90, game.Players[1].Cash);
            Assert.Equal(alice.PlayerId, game.CurrentPlayerId);
            Assert.Empty(game.OpenTrades);
            Assert.Contains(bob.LastUpdate.Events, e => e.Type == "TradeAccepted");
        }

        [Fact]
        public async Task Bankruptcy_OutOfTurn_EndsTheGame_AndFreesThePlayersForANewRoom()
        {
            await using ServerTestHost host = await ServerTestHost.StartAsync(ServerTestHost.NewDatabasePath(), 1);
            await using HubTestClient alice = await HubTestClient.CreateAsync(host, "Ala");
            await using HubTestClient bob = await HubTestClient.CreateAsync(host, "Bob");
            string code = await StartGameAsync(alice, bob);

            await bob.SendAsync("DeclareBankruptcy");

            RoomUpdateDto over = await alice.WaitForAsync(u => u.State.Status == "Finished");
            Assert.True(over.State.Game!.IsGameOver);
            Assert.Equal(alice.PlayerId, over.State.Game.WinnerId);
            Assert.Contains(over.Events, e => e.Type == "PlayerBankrupt");
            Assert.Contains(over.Events, e => e.Type == "GameOver");

            HubException finished = await Assert.ThrowsAsync<HubException>(() => alice.InvokeAsync("RollDice"));
            Assert.Contains("nie jest w toku", finished.Message);

            string newCode = await alice.InvokeAsync<string>("CreateRoom");
            Assert.NotEqual(code, newCode);
        }
    }
}
