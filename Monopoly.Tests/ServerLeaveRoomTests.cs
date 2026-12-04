using System.Threading.Tasks;
using Microsoft.AspNetCore.SignalR;
using Monopoly.Tests.Helpers;
using Xunit;

namespace Monopoly.Tests
{
    /// <summary>LeaveRoom: removed in the lobby (host passes on, the last one out closes the room), bankruptcy in a running game.</summary>
    public class ServerLeaveRoomTests
    {
        [Fact]
        public async Task LeavingTheLobby_RemovesThePlayer_AndTheyCanOpenAnotherRoom()
        {
            await using ServerTestHost host = await ServerTestHost.StartAsync(ServerTestHost.NewDatabasePath(), 1);
            await using HubTestClient alice = await HubTestClient.CreateAsync(host, "Ala");
            await using HubTestClient bob = await HubTestClient.CreateAsync(host, "Bob");
            string code = await alice.InvokeAsync<string>("CreateRoom");
            await alice.WaitForAsync(u => u.State.Members.Count == 1);
            await bob.InvokeAsync<string>("JoinRoom", code);
            await alice.WaitForAsync(u => u.State.Members.Count == 2);

            await bob.InvokeAsync("LeaveRoom");

            await alice.WaitForAsync(u => u.State.Members.Count == 1);
            string other = await bob.InvokeAsync<string>("CreateRoom");
            Assert.NotEqual(code, other);
        }

        [Fact]
        public async Task WhenTheHostLeavesTheLobby_TheNextMemberBecomesHost()
        {
            await using ServerTestHost host = await ServerTestHost.StartAsync(ServerTestHost.NewDatabasePath(), 1);
            await using HubTestClient alice = await HubTestClient.CreateAsync(host, "Ala");
            await using HubTestClient bob = await HubTestClient.CreateAsync(host, "Bob");
            string code = await alice.InvokeAsync<string>("CreateRoom");
            await alice.WaitForAsync(u => u.State.Members.Count == 1);
            await bob.InvokeAsync<string>("JoinRoom", code);
            await bob.WaitForAsync(u => u.State.Members.Count == 2);

            await alice.InvokeAsync("LeaveRoom");

            await bob.WaitForAsync(u => u.State.Members.Count == 1 && u.State.HostPlayerId == bob.PlayerId);
        }

        [Fact]
        public async Task WhenTheLastPlayerLeaves_TheRoomIsClosed()
        {
            await using ServerTestHost host = await ServerTestHost.StartAsync(ServerTestHost.NewDatabasePath(), 1);
            await using HubTestClient alice = await HubTestClient.CreateAsync(host, "Ala");
            await using HubTestClient bob = await HubTestClient.CreateAsync(host, "Bob");
            string code = await alice.InvokeAsync<string>("CreateRoom");
            await alice.WaitForAsync(u => u.State.Members.Count == 1);

            await alice.InvokeAsync("LeaveRoom");

            await Assert.ThrowsAsync<HubException>(() => bob.InvokeAsync<string>("JoinRoom", code));
        }

        [Fact]
        public async Task LeavingARunningGame_IsABankruptcy_AndEndsATwoPlayerGame()
        {
            await using ServerTestHost host = await ServerTestHost.StartAsync(ServerTestHost.NewDatabasePath(), 1);
            await using HubTestClient alice = await HubTestClient.CreateAsync(host, "Ala");
            await using HubTestClient bob = await HubTestClient.CreateAsync(host, "Bob");
            string code = await alice.InvokeAsync<string>("CreateRoom");
            await alice.WaitForAsync(u => u.State.Members.Count == 1);
            await bob.InvokeAsync<string>("JoinRoom", code);
            await alice.WaitForAsync(u => u.State.Members.Count == 2);
            await alice.InvokeAsync("StartGame");
            await alice.WaitForAsync(u => u.State.Status == "InProgress");

            await bob.InvokeAsync("LeaveRoom");

            await alice.WaitForAsync(u => u.State.Status == "Finished");
        }

        [Fact]
        public async Task LeavingWithoutARoom_IsRefused()
        {
            await using ServerTestHost host = await ServerTestHost.StartAsync(ServerTestHost.NewDatabasePath(), 1);
            await using HubTestClient alice = await HubTestClient.CreateAsync(host, "Ala");

            await Assert.ThrowsAsync<HubException>(() => alice.InvokeAsync("LeaveRoom"));
        }
    }
}
