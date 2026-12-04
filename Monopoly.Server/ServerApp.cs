using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Monopoly.Contracts;
using Monopoly.Core;
using Monopoly.Server.Data;
using Monopoly.Server.Hubs;
using Monopoly.Server.Persistence;
using Monopoly.Server.Services;

namespace Monopoly.Server
{
    /// <summary>Builds the server. Kept separate from Program.cs so tests can start (and restart) it.</summary>
    public static class ServerApp
    {
        public const string PlayerItemKey = "monopoly.player";
        public const string HubPath = ContractNames.HubPath;
        public const string CreatePlayerPath = ContractNames.CreatePlayerPath;

        /// <summary>
        /// Builds the web application, applies the database migrations and loads the saved rooms.
        /// configureServices runs last, so tests can replace services (for example IDice).
        /// </summary>
        public static WebApplication Build(string[] args, Action<IServiceCollection>? configureServices)
        {
            WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

            ServerOptions options = new ServerOptions();
            builder.Configuration.GetSection(ServerOptions.SectionName).Bind(options);
            builder.Services.AddSingleton(options);

            string connectionString = "Data Source=" + options.DatabasePath + ";Pooling=False";
            builder.Services.AddDbContextFactory<MonopolyDbContext>(db =>
            {
                db.UseSqlite(connectionString);
                // The migration and its snapshot are written by hand; do not fail startup over cosmetic differences.
                db.ConfigureWarnings(warnings => warnings.Ignore(RelationalEventId.PendingModelChangesWarning));
            });

            builder.Services.AddSingleton(TimeProvider.System);
            builder.Services.AddSingleton<IDice>(new SystemDice(Random.Shared));
            builder.Services.AddSingleton(GameContent.Load(options.GetConfigDirectory()));
            builder.Services.AddSingleton<AvatarStore>();
            builder.Services.AddSingleton<PlayerService>();
            builder.Services.AddSingleton<RoomStore>();
            builder.Services.AddSingleton<ConnectionRegistry>();
            builder.Services.AddSingleton<RoomService>();
            builder.Services.AddHostedService<TurnClockService>();
            // Pawn pictures and the config texts are bigger than the default 32 KB message limit.
            builder.Services.AddSignalR(hub => { hub.MaximumReceiveMessageSize = 1048576; });

            if (configureServices != null)
            {
                configureServices(builder.Services);
            }

            WebApplication app = builder.Build();

            using (MonopolyDbContext db = app.Services.GetRequiredService<IDbContextFactory<MonopolyDbContext>>().CreateDbContext())
            {
                db.Database.Migrate();
            }
            app.Services.GetRequiredService<RoomService>().LoadFromDatabaseAsync().GetAwaiter().GetResult();

            // Everything under /game needs a valid token (header "Authorization: Bearer ..." or query "access_token").
            app.Use(async (context, next) =>
            {
                if (context.Request.Path.StartsWithSegments(HubPath))
                {
                    string? token = ReadToken(context.Request);
                    PlayerAccount? account = null;
                    if (token != null)
                    {
                        account = await context.RequestServices.GetRequiredService<PlayerService>().FindByTokenAsync(token);
                    }
                    if (account == null)
                    {
                        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                        return;
                    }
                    context.Items[PlayerItemKey] = account;
                }
                await next();
            });

            app.MapHub<GameHub>(HubPath);

            app.MapGet(ContractNames.AvatarPath + "{playerId}", (string playerId, AvatarStore avatars) =>
            {
                byte[]? png = avatars.Load(playerId);
                if (png == null)
                {
                    return Results.NotFound();
                }
                return Results.File(png, "image/png");
            });

            app.MapPost(CreatePlayerPath, async Task<IResult> (CreatePlayerRequest request, PlayerService players) =>
            {
                try
                {
                    IssuedIdentity identity = await players.CreateAsync(request.Name);
                    CreatePlayerResponse response = new CreatePlayerResponse();
                    response.PlayerId = identity.Account.Id;
                    response.Name = identity.Account.Name;
                    response.Token = identity.Token;
                    return Results.Ok(response);
                }
                catch (GameCommandException ex)
                {
                    return Results.BadRequest(new { error = ex.Message });
                }
            });

            return app;
        }

        public static WebApplication Build(string[] args)
        {
            return Build(args, null);
        }

        private static string? ReadToken(HttpRequest request)
        {
            const string prefix = "Bearer ";
            string header = request.Headers["Authorization"].ToString();
            if (header.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                return header.Substring(prefix.Length).Trim();
            }
            string query = request.Query["access_token"].ToString();
            if (query.Length > 0)
            {
                return query;
            }
            return null;
        }
    }
}
