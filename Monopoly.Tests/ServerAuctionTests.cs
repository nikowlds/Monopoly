using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.SignalR;
using Monopoly.Contracts;
using Monopoly.Tests.Helpers;
using Xunit;

namespace Monopoly.Tests
{
    /// <summary>Auctions, the automatic end of the turn and the turn clock through the real server (rules.json as it is).</summary>
    public class ServerAuctionTests
    {
        private static async Task StartGameAsync(HubTestClient host, HubTestClient guest)
        {
            string code = await host.InvokeAsync<string>("CreateRoom");
            await host.WaitForAsync(u => u.State.Members.Count == 1);
            await guest.InvokeAsync<string>("JoinRoom", code);
            await host.WaitForAsync(u => u.State.Members.Count == 2);
            await guest.WaitForAsync(u => u.State.Members.Count == 2);
            await host.InvokeAsync("StartGame");
            await host.WaitForAsync(u => u.State.Status == "InProgress");
            await guest.WaitForAsync(u => u.State.Status == "InProgress");
        }

        /// <summary>Rolls (whoever is on turn) until somebody is offered a space. Returns the client on turn.</summary>
        private static async Task<HubTestClient> RollUntilOfferAsync(HubTestClient alice, HubTestClient bob)
        {
            for (int guard = 0; guard < 200; guard++)
            {
                GameStateDto game = alice.LastUpdate!.State.Game!;
                HubTestClient actor = game.CurrentPlayerId == alice.PlayerId ? alice : bob;
                if (game.PendingPurchaseSpaceIndex.HasValue)
                {
                    return actor;
                }
                if (game.Phase == ContractNames.PhaseAwaitingRoll)
                {
                    int version = alice.LastVersion;
                    await actor.SendAsync("RollDice");
                    await alice.WaitForAsync(u => u.Version > version);
                    continue;
                }
                await Task.Delay(20);
            }
            throw new InvalidOperationException("Nobody was offered a space.");
        }

        [Fact]
        public async Task DecliningAnOffer_StartsAnAuction_AndPassingEndsItAndTheTurn()
        {
            await using ServerTestHost host = await ServerTestHost.StartAsync(ServerTestHost.NewDatabasePath(), 1, true);
            await using HubTestClient alice = await HubTestClient.CreateAsync(host, "Ala");
            await using HubTestClient bob = await HubTestClient.CreateAsync(host, "Bob");
            await StartGameAsync(alice, bob);

            HubTestClient actor = await RollUntilOfferAsync(alice, bob);
            HubTestClient other = actor == alice ? bob : alice;
            await actor.SendAsync("DeclineBuy");

            RoomUpdateDto auctionUpdate = await alice.WaitForAsync(u => u.State.Game!.Phase == ContractNames.PhaseAuction);
            Assert.NotNull(auctionUpdate.State.Game!.Auction);
            Assert.True(auctionUpdate.State.Game.Auction!.SecondsLeft > 0);

            // The player who is NOT on turn may bid.
            await other.SendAsync("Bid", auctionUpdate.State.Game.Auction.NextMinimumBid);
            await actor.SendAsync("PassAuction");

            RoomUpdateDto after = await alice.WaitForAsync(u => u.Events.Any(e => e.Type == "AuctionWon"));
            Assert.Null(after.State.Game!.Auction);
            Assert.NotEqual(ContractNames.PhaseAuction, after.State.Game.Phase);
        }

        [Fact]
        public async Task AfterARollWithNothingToDecide_TheTurnEndsByItself()
        {
            await using ServerTestHost host = await ServerTestHost.StartAsync(ServerTestHost.NewDatabasePath(), 2, true);
            await using HubTestClient alice = await HubTestClient.CreateAsync(host, "Ala");
            await using HubTestClient bob = await HubTestClient.CreateAsync(host, "Bob");
            await StartGameAsync(alice, bob);

            // Roll until some roll ends with TurnEnded in the same update (no offer, no double).
            bool sawAutoEnd = false;
            for (int guard = 0; guard < 100 && !sawAutoEnd; guard++)
            {
                GameStateDto game = alice.LastUpdate!.State.Game!;
                HubTestClient actor = game.CurrentPlayerId == alice.PlayerId ? alice : bob;
                if (game.PendingPurchaseSpaceIndex.HasValue)
                {
                    await actor.SendAsync("BuyProperty");
                    continue;
                }
                int version = alice.LastVersion;
                await actor.SendAsync("RollDice");
                RoomUpdateDto update = await alice.WaitForAsync(u => u.Version > version);
                sawAutoEnd = update.Events.Any(e => e.Type == "DiceRolled") && update.Events.Any(e => e.Type == "TurnEnded");
            }
            Assert.True(sawAutoEnd);
        }

        [Fact]
        public async Task EndTurnWithAnOfferOpen_IsRefused()
        {
            await using ServerTestHost host = await ServerTestHost.StartAsync(ServerTestHost.NewDatabasePath(), 1, true);
            await using HubTestClient alice = await HubTestClient.CreateAsync(host, "Ala");
            await using HubTestClient bob = await HubTestClient.CreateAsync(host, "Bob");
            await StartGameAsync(alice, bob);

            HubTestClient actor = await RollUntilOfferAsync(alice, bob);

            await Assert.ThrowsAsync<HubException>(() => actor.InvokeAsync("EndTurn"));
        }

        [Fact]
        public async Task TheTurnClockRunsFromTheStartOfTheTurn()
        {
            await using ServerTestHost host = await ServerTestHost.StartAsync(ServerTestHost.NewDatabasePath(), 1, true);
            await using HubTestClient alice = await HubTestClient.CreateAsync(host, "Ala");
            await using HubTestClient bob = await HubTestClient.CreateAsync(host, "Bob");
            await StartGameAsync(alice, bob);

            GameStateDto game = alice.LastUpdate!.State.Game!;

            Assert.True(game.TurnSecondsLeft.HasValue);
            Assert.True(game.TurnSecondsLeft!.Value > 0);
        }
    }
}
