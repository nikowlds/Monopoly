using System.Threading.Tasks;
using Monopoly.Tests.Helpers;
using Xunit;

namespace Monopoly.Tests
{
    /// <summary>A player who stays disconnected longer than disconnectedGraceSeconds is decided for by the server.</summary>
    public class ServerAbsentPlayerTests
    {
        [Fact]
        public async Task ADisconnectedPlayerOnTurn_IsSkippedAfterTheGraceTime()
        {
            await using ServerTestHost host = await ServerTestHost.StartAsync(ServerTestHost.NewDatabasePath(), 1, rules => rules.DisconnectedGraceSeconds = 1);
            await using HubTestClient alice = await HubTestClient.CreateAsync(host, "Ala");
            await using HubTestClient bob = await HubTestClient.CreateAsync(host, "Bob");
            string code = await alice.InvokeAsync<string>("CreateRoom");
            await alice.WaitForAsync(u => u.State.Members.Count == 1);
            await bob.InvokeAsync<string>("JoinRoom", code);
            await alice.WaitForAsync(u => u.State.Members.Count == 2);
            await alice.InvokeAsync("StartGame");
            await bob.WaitForAsync(u => u.State.Status == "InProgress" && u.State.Game!.CurrentPlayerId == alice.PlayerId);

            await alice.StopAsync();

            await bob.WaitForAsync(u => u.State.Game != null && u.State.Game.CurrentPlayerId == bob.PlayerId);
        }

        [Fact]
        public async Task APlayerAwayLongerThanTheEliminationTime_IsThrownOutOfTheGame()
        {
            await using ServerTestHost host = await ServerTestHost.StartAsync(ServerTestHost.NewDatabasePath(), 1, rules => rules.DisconnectedEliminationSeconds = 1);
            await using HubTestClient alice = await HubTestClient.CreateAsync(host, "Ala");
            await using HubTestClient bob = await HubTestClient.CreateAsync(host, "Bob");
            string code = await alice.InvokeAsync<string>("CreateRoom");
            await alice.WaitForAsync(u => u.State.Members.Count == 1);
            await bob.InvokeAsync<string>("JoinRoom", code);
            await alice.WaitForAsync(u => u.State.Members.Count == 2);
            await alice.InvokeAsync("StartGame");
            await bob.WaitForAsync(u => u.State.Status == "InProgress");

            await alice.StopAsync();

            await bob.WaitForAsync(u => u.State.Status == "Finished");
        }

        [Fact]
        public async Task WithoutTheGraceTime_ADisconnectedPlayerKeepsTheTurn()
        {
            await using ServerTestHost host = await ServerTestHost.StartAsync(ServerTestHost.NewDatabasePath(), 1);
            await using HubTestClient alice = await HubTestClient.CreateAsync(host, "Ala");
            await using HubTestClient bob = await HubTestClient.CreateAsync(host, "Bob");
            string code = await alice.InvokeAsync<string>("CreateRoom");
            await alice.WaitForAsync(u => u.State.Members.Count == 1);
            await bob.InvokeAsync<string>("JoinRoom", code);
            await alice.WaitForAsync(u => u.State.Members.Count == 2);
            await alice.InvokeAsync("StartGame");
            await bob.WaitForAsync(u => u.State.Status == "InProgress");

            await alice.StopAsync();
            await Task.Delay(3000);

            Assert.Equal(alice.PlayerId, bob.LastUpdate!.State.Game!.CurrentPlayerId);
        }
    }
}
