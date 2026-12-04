using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Monopoly.Core;
using Monopoly.Core.Config;
using Monopoly.Server;
using Monopoly.Server.Services;

namespace Monopoly.Tests.Helpers
{
    /// <summary>The real server (Kestrel on a free local port) started inside the test process, with its own SQLite file.</summary>
    public sealed class ServerTestHost : IAsyncDisposable
    {
        private readonly WebApplication _app;

        private ServerTestHost(WebApplication app, string baseUrl)
        {
            _app = app;
            BaseUrl = baseUrl;
        }

        /// <summary>For example http://127.0.0.1:5123</summary>
        public string BaseUrl { get; }

        public string HubUrl
        {
            get { return BaseUrl + ServerApp.HubPath; }
        }

        public static string NewDatabasePath()
        {
            string directory = Path.Combine(Path.GetTempPath(), "monopoly-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            return Path.Combine(directory, "monopoly.db");
        }

        /// <summary>Starts the server. Dice are seeded, so the same test always plays the same game.</summary>
        public static async Task<ServerTestHost> StartAsync(string databasePath, int diceSeed)
        {
            return await StartAsync(databasePath, diceSeed, false);
        }

        /// <summary>
        /// With modernRules false the game runs with the old flow (no auctions, no automatic end of turn, no clock),
        /// which most tests rely on. With true it uses rules.json as it is.
        /// </summary>
        public static async Task<ServerTestHost> StartAsync(string databasePath, int diceSeed, bool modernRules)
        {
            return await StartCoreAsync(databasePath, diceSeed, modernRules, null);
        }

        /// <summary>The old flow (as with modernRules false), then the given change to the rules (for example a short grace time).</summary>
        public static async Task<ServerTestHost> StartAsync(string databasePath, int diceSeed, Action<GameRules> customize)
        {
            return await StartCoreAsync(databasePath, diceSeed, false, customize);
        }

        private static async Task<ServerTestHost> StartCoreAsync(string databasePath, int diceSeed, bool modernRules, Action<GameRules>? customize)
        {
            string[] args = new string[]
            {
                "--urls", "http://127.0.0.1:0",
                "--Monopoly:DatabasePath=" + databasePath,
                "--HostOptions:ShutdownTimeout=00:00:03"
            };
            IDice dice = new SystemDice(new Random(diceSeed));
            WebApplication app = ServerApp.Build(args, services =>
            {
                services.AddSingleton<IDice>(dice);
                if (!modernRules || customize != null)
                {
                    string configDirectory = Path.GetDirectoryName(TestBoards.RulesJsonPath)!;
                    GameContent content = GameContent.Load(configDirectory);
                    if (!modernRules)
                    {
                        content.Rules.AuctionsEnabled = false;
                        content.Rules.AutoEndTurn = false;
                        content.Rules.TurnTimeLimitSeconds = 0;
                        content.Rules.DisconnectedGraceSeconds = 0;
                        content.Rules.DisconnectedEliminationSeconds = 0;
                    }
                    if (customize != null)
                    {
                        customize(content.Rules);
                    }
                    services.AddSingleton(content);
                }
            });
            await app.StartAsync();

            IServerAddressesFeature? addresses = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>();
            if (addresses == null || !addresses.Addresses.Any())
            {
                throw new InvalidOperationException("The test server did not report its address.");
            }
            return new ServerTestHost(app, addresses.Addresses.First());
        }

        public async ValueTask DisposeAsync()
        {
            await _app.StopAsync();
            await _app.DisposeAsync();
        }
    }
}
