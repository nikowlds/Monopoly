using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Monopoly.Contracts;
using Monopoly.Server.Hubs;

namespace Monopoly.Server.Services
{
    /// <summary>Once a second asks the rooms whether an auction or a turn has run out of time and broadcasts what happened.</summary>
    public sealed class TurnClockService : BackgroundService
    {
        private readonly RoomService _rooms;
        private readonly IHubContext<GameHub> _hub;
        private readonly ILogger<TurnClockService> _logger;

        public TurnClockService(RoomService rooms, IHubContext<GameHub> hub, ILogger<TurnClockService> logger)
        {
            _rooms = rooms;
            _hub = hub;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(1), stoppingToken);
                    IReadOnlyList<CommandOutcome> outcomes = await _rooms.TickAsync();
                    foreach (CommandOutcome outcome in outcomes)
                    {
                        await _hub.Clients.Group(outcome.RoomCode).SendAsync(ContractNames.UpdateMethod, outcome.Update, stoppingToken);
                    }
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "The turn clock failed; it keeps running.");
                }
            }
        }
    }
}
