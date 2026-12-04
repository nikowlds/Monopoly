using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Monopoly.Server;
using Monopoly.Contracts;
using Monopoly.Server.Dto;

namespace Monopoly.Tests.Helpers
{
    /// <summary>A player's SignalR connection for tests. Remembers every "Update" the server sends.</summary>
    public sealed class HubTestClient : IAsyncDisposable
    {
        private const int WaitMilliseconds = 8000;

        private readonly HubConnection _connection;
        private readonly object _sync = new object();
        private readonly List<RoomUpdateDto> _updates = new List<RoomUpdateDto>();

        private HubTestClient(string playerId, string name, string token, HubConnection connection)
        {
            PlayerId = playerId;
            Name = name;
            Token = token;
            _connection = connection;
            _connection.On<RoomUpdateDto>("Update", update =>
            {
                lock (_sync)
                {
                    _updates.Add(update);
                }
            });
        }

        public string PlayerId { get; }
        public string Name { get; }
        public string Token { get; }

        public RoomUpdateDto? LastUpdate
        {
            get
            {
                lock (_sync)
                {
                    return _updates.Count == 0 ? null : _updates[_updates.Count - 1];
                }
            }
        }

        public int LastVersion
        {
            get
            {
                RoomUpdateDto? last = LastUpdate;
                return last == null ? 0 : last.Version;
            }
        }

        public IReadOnlyList<RoomUpdateDto> AllUpdates
        {
            get
            {
                lock (_sync)
                {
                    return _updates.ToList();
                }
            }
        }

        /// <summary>Creates a new identity over HTTP and connects with it.</summary>
        public static async Task<HubTestClient> CreateAsync(ServerTestHost host, string name)
        {
            using (HttpClient http = new HttpClient())
            {
                HttpResponseMessage response = await http.PostAsJsonAsync(host.BaseUrl + ServerApp.CreatePlayerPath, new CreatePlayerRequest { Name = name });
                response.EnsureSuccessStatusCode();
                CreatePlayerResponse? identity = await response.Content.ReadFromJsonAsync<CreatePlayerResponse>();
                if (identity == null)
                {
                    throw new InvalidOperationException("The server returned no identity.");
                }
                return await ConnectAsync(host, identity.PlayerId, identity.Name, identity.Token);
            }
        }

        /// <summary>Connects with an existing identity (a returning player).</summary>
        public static async Task<HubTestClient> ConnectAsync(ServerTestHost host, string playerId, string name, string token)
        {
            HubTestClient client = new HubTestClient(playerId, name, token, BuildConnection(host.HubUrl, token));
            await client._connection.StartAsync();
            return client;
        }

        /// <summary>A connection that has not been started, for testing refused connections.</summary>
        public static HubConnection BuildConnection(string hubUrl, string token)
        {
            return new HubConnectionBuilder()
                .WithUrl(hubUrl, options =>
                {
                    options.Transports = HttpTransportType.WebSockets;
                    options.AccessTokenProvider = () => Task.FromResult<string?>(token);
                })
                .Build();
        }

        public Task InvokeAsync(string method, params object[] args)
        {
            return _connection.InvokeCoreAsync(method, args);
        }

        public Task<T> InvokeAsync<T>(string method, params object[] args)
        {
            return _connection.InvokeCoreAsync<T>(method, args);
        }

        /// <summary>
        /// Sends a command that is expected to succeed and waits until this client has seen the resulting update.
        /// A refused command throws HubException instead.
        /// </summary>
        public async Task SendAsync(string method, params object[] args)
        {
            int before = LastVersion;
            await InvokeAsync(method, args);
            await WaitForAsync(update => update.Version > before);
        }

        public async Task<RoomUpdateDto> WaitForAsync(Func<RoomUpdateDto, bool> condition)
        {
            DateTime deadline = DateTime.UtcNow.AddMilliseconds(WaitMilliseconds);
            while (DateTime.UtcNow < deadline)
            {
                RoomUpdateDto? last = LastUpdate;
                if (last != null && condition(last))
                {
                    return last;
                }
                await Task.Delay(10);
            }
            throw new TimeoutException("The client " + Name + " did not receive the expected update in time.");
        }

        public Task StopAsync()
        {
            return _connection.StopAsync();
        }

        public async ValueTask DisposeAsync()
        {
            await _connection.DisposeAsync();
        }
    }
}
