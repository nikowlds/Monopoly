using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.AspNetCore.SignalR;
using Monopoly.Contracts;
using Monopoly.Tests.Helpers;
using Xunit;

namespace Monopoly.Tests
{
    /// <summary>Pawn pictures and the host's custom board, cards and rules (set in the lobby).</summary>
    public class ServerLobbyCustomizationTests
    {
        private static readonly byte[] TinyPng = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3, 4 };

        [Fact]
        public async Task APawnPicture_IsStored_ShownInTheMemberList_AndServedOverHttp()
        {
            await using ServerTestHost host = await ServerTestHost.StartAsync(ServerTestHost.NewDatabasePath(), 1);
            await using HubTestClient alice = await HubTestClient.CreateAsync(host, "Ala");
            string code = await alice.InvokeAsync<string>("CreateRoom");
            await alice.WaitForAsync(u => u.State.Members.Count == 1);

            // A picture change keeps the room version, so wait for the hash instead of a new version.
            await alice.InvokeAsync("SetAvatar", TinyPng);
            await alice.WaitForAsync(u => u.State.Members[0].AvatarHash.Length > 0);
            Assert.False(string.IsNullOrEmpty(code));
            using (HttpClient http = new HttpClient())
            {
                HttpResponseMessage response = await http.GetAsync(host.BaseUrl + ContractNames.AvatarPath + alice.PlayerId);
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                Assert.Equal(TinyPng, await response.Content.ReadAsByteArrayAsync());

                HttpResponseMessage missing = await http.GetAsync(host.BaseUrl + ContractNames.AvatarPath + "nobody");
                Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
            }
        }

        [Fact]
        public async Task AFileThatIsNotAPng_IsRefused()
        {
            await using ServerTestHost host = await ServerTestHost.StartAsync(ServerTestHost.NewDatabasePath(), 1);
            await using HubTestClient alice = await HubTestClient.CreateAsync(host, "Ala");

            await Assert.ThrowsAsync<HubException>(() => alice.InvokeAsync("SetAvatar", new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9 }));
        }

        [Fact]
        public async Task TheHostCanChangeTheRules_AndTheGameStartsWithThem()
        {
            await using ServerTestHost host = await ServerTestHost.StartAsync(ServerTestHost.NewDatabasePath(), 1);
            await using HubTestClient alice = await HubTestClient.CreateAsync(host, "Ala");
            await using HubTestClient bob = await HubTestClient.CreateAsync(host, "Bob");
            string code = await alice.InvokeAsync<string>("CreateRoom");
            await alice.WaitForAsync(u => u.State.Members.Count == 1);

            RoomConfigDto config = await alice.InvokeAsync<RoomConfigDto>("GetRoomConfig");
            config.RulesJson = Regex.Replace(config.RulesJson, "\"startingCash\"\\s*:\\s*\\d+", "\"startingCash\": 777");
            await alice.SendAsync("SetRoomConfig", config);

            RoomUpdateDto changed = await alice.WaitForAsync(u => u.State.ConfigVersion == 1);
            Assert.Equal(1, changed.State.ConfigVersion);

            await bob.InvokeAsync<string>("JoinRoom", code);
            await alice.WaitForAsync(u => u.State.Members.Count == 2);
            await alice.InvokeAsync("StartGame");
            RoomUpdateDto started = await alice.WaitForAsync(u => u.State.Status == "InProgress");

            Assert.All(started.State.Game!.Players, p => Assert.Equal(777, p.Cash));
        }

        [Fact]
        public async Task BrokenSettings_AreRefused_AndNothingChanges()
        {
            await using ServerTestHost host = await ServerTestHost.StartAsync(ServerTestHost.NewDatabasePath(), 1);
            await using HubTestClient alice = await HubTestClient.CreateAsync(host, "Ala");
            await alice.InvokeAsync<string>("CreateRoom");
            await alice.WaitForAsync(u => u.State.Members.Count == 1);
            RoomConfigDto config = await alice.InvokeAsync<RoomConfigDto>("GetRoomConfig");
            config.BoardJson = "{ this is not json";

            HubException refused = await Assert.ThrowsAsync<HubException>(() => alice.InvokeAsync("SetRoomConfig", config));

            Assert.Contains("Niepoprawne ustawienia", refused.Message);
            Assert.Equal(0, alice.LastUpdate!.State.ConfigVersion);
        }

        [Fact]
        public async Task OnlyTheHostCanChangeTheSettings()
        {
            await using ServerTestHost host = await ServerTestHost.StartAsync(ServerTestHost.NewDatabasePath(), 1);
            await using HubTestClient alice = await HubTestClient.CreateAsync(host, "Ala");
            await using HubTestClient bob = await HubTestClient.CreateAsync(host, "Bob");
            string code = await alice.InvokeAsync<string>("CreateRoom");
            await alice.WaitForAsync(u => u.State.Members.Count == 1);
            await bob.InvokeAsync<string>("JoinRoom", code);
            await bob.WaitForAsync(u => u.State.Members.Count == 2);
            RoomConfigDto config = await bob.InvokeAsync<RoomConfigDto>("GetRoomConfig");

            HubException refused = await Assert.ThrowsAsync<HubException>(() => bob.InvokeAsync("SetRoomConfig", config));

            Assert.Contains("gospodarz", refused.Message);
        }

        [Fact]
        public async Task ResettingTheSettings_GoesBackToTheServersDefaults()
        {
            await using ServerTestHost host = await ServerTestHost.StartAsync(ServerTestHost.NewDatabasePath(), 1);
            await using HubTestClient alice = await HubTestClient.CreateAsync(host, "Ala");
            await using HubTestClient bob = await HubTestClient.CreateAsync(host, "Bob");
            string code = await alice.InvokeAsync<string>("CreateRoom");
            await alice.WaitForAsync(u => u.State.Members.Count == 1);
            RoomConfigDto original = await alice.InvokeAsync<RoomConfigDto>("GetRoomConfig");
            RoomConfigDto changed = await alice.InvokeAsync<RoomConfigDto>("GetRoomConfig");
            changed.RulesJson = Regex.Replace(changed.RulesJson, "\"startingCash\"\\s*:\\s*\\d+", "\"startingCash\": 777");
            await alice.SendAsync("SetRoomConfig", changed);

            await alice.SendAsync("ResetRoomConfig");

            RoomConfigDto after = await alice.InvokeAsync<RoomConfigDto>("GetRoomConfig");
            Assert.Equal(original.RulesJson, after.RulesJson);
            await bob.InvokeAsync<string>("JoinRoom", code);
            await alice.WaitForAsync(u => u.State.Members.Count == 2);
            await alice.InvokeAsync("StartGame");
            RoomUpdateDto started = await alice.WaitForAsync(u => u.State.Status == "InProgress");
            Assert.All(started.State.Game!.Players, p => Assert.NotEqual(777, p.Cash));
        }

        [Fact]
        public async Task OnlyTheHost_CanResetTheSettings()
        {
            await using ServerTestHost host = await ServerTestHost.StartAsync(ServerTestHost.NewDatabasePath(), 1);
            await using HubTestClient alice = await HubTestClient.CreateAsync(host, "Ala");
            await using HubTestClient bob = await HubTestClient.CreateAsync(host, "Bob");
            string code = await alice.InvokeAsync<string>("CreateRoom");
            await bob.InvokeAsync<string>("JoinRoom", code);

            await Assert.ThrowsAsync<HubException>(() => bob.InvokeAsync("ResetRoomConfig"));
        }
    }
}
