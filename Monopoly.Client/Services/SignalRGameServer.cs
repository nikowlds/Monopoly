using System;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.SignalR.Client;
using Monopoly.Contracts;

namespace Monopoly.Client.Services
{
    /// <summary>Talks to the server over SignalR and HTTP. Reconnects by itself after a lost connection.</summary>
    public sealed class SignalRGameServer : IGameServer
    {
        private static readonly HttpClient Http = new HttpClient();

        private HubConnection? _hub;
        private ConnectionState _state = ConnectionState.Disconnected;

        public event Action<RoomUpdateDto>? UpdateReceived;
        public event Action<ConnectionState>? ConnectionStateChanged;

        public ConnectionState State
        {
            get { return _state; }
        }

        public async Task<CreatePlayerResponse> CreateIdentityAsync(string serverUrl, string name)
        {
            string url = NormalizeUrl(serverUrl) + ContractNames.CreatePlayerPath;
            HttpResponseMessage response = await Http.PostAsJsonAsync(url, new CreatePlayerRequest { Name = name });
            if (!response.IsSuccessStatusCode)
            {
                throw new ServerRefusedException(await ReadErrorAsync(response));
            }
            CreatePlayerResponse? identity = await response.Content.ReadFromJsonAsync<CreatePlayerResponse>();
            if (identity == null)
            {
                throw new ServerRefusedException("Serwer nie zwrócił tożsamości gracza.");
            }
            return identity;
        }

        public async Task ConnectAsync(string serverUrl, string token)
        {
            await DisconnectAsync();

            HubConnection hub = new HubConnectionBuilder()
                .WithUrl(NormalizeUrl(serverUrl) + ContractNames.HubPath, options =>
                {
                    options.AccessTokenProvider = () => Task.FromResult<string?>(token);
                })
                .WithAutomaticReconnect(new PatientRetryPolicy())
                .Build();

            hub.On<RoomUpdateDto>(ContractNames.UpdateMethod, update =>
            {
                Action<RoomUpdateDto>? handler = UpdateReceived;
                if (handler != null)
                {
                    handler(update);
                }
            });
            hub.Reconnecting += error =>
            {
                SetState(ConnectionState.Reconnecting);
                return Task.CompletedTask;
            };
            hub.Reconnected += connectionId =>
            {
                SetState(ConnectionState.Connected);
                return Task.CompletedTask;
            };
            hub.Closed += error =>
            {
                SetState(ConnectionState.Disconnected);
                return Task.CompletedTask;
            };

            _hub = hub;
            SetState(ConnectionState.Connecting);
            try
            {
                await hub.StartAsync();
            }
            catch
            {
                _hub = null;
                SetState(ConnectionState.Disconnected);
                await hub.DisposeAsync();
                throw;
            }
            SetState(ConnectionState.Connected);
        }

        public async Task DisconnectAsync()
        {
            HubConnection? hub = _hub;
            _hub = null;
            if (hub != null)
            {
                try
                {
                    await hub.StopAsync();
                }
                finally
                {
                    await hub.DisposeAsync();
                }
            }
            SetState(ConnectionState.Disconnected);
        }

        public Task SendAsync(string command, params object[] args)
        {
            return RequireHub().InvokeCoreAsync(command, args);
        }

        public Task<T> RequestAsync<T>(string command, params object[] args)
        {
            return RequireHub().InvokeCoreAsync<T>(command, args);
        }

        public async ValueTask DisposeAsync()
        {
            await DisconnectAsync();
        }

        private HubConnection RequireHub()
        {
            HubConnection? hub = _hub;
            if (hub == null || hub.State != HubConnectionState.Connected)
            {
                throw new ServerRefusedException("Brak połączenia z serwerem.");
            }
            return hub;
        }

        private void SetState(ConnectionState state)
        {
            _state = state;
            Action<ConnectionState>? handler = ConnectionStateChanged;
            if (handler != null)
            {
                handler(state);
            }
        }

        private static string NormalizeUrl(string serverUrl)
        {
            return serverUrl.Trim().TrimEnd('/');
        }

        private static async Task<string> ReadErrorAsync(HttpResponseMessage response)
        {
            try
            {
                string body = await response.Content.ReadAsStringAsync();
                using (JsonDocument document = JsonDocument.Parse(body))
                {
                    JsonElement error;
                    if (document.RootElement.ValueKind == JsonValueKind.Object &&
                        document.RootElement.TryGetProperty("error", out error) &&
                        error.ValueKind == JsonValueKind.String)
                    {
                        return error.GetString() ?? "Serwer odrzucił żądanie.";
                    }
                }
            }
            catch (JsonException)
            {
            }
            return "Serwer odrzucił żądanie (" + (int)response.StatusCode + ").";
        }

        /// <summary>Keeps trying for a few minutes: quickly at first, then every ten seconds.</summary>
        private sealed class PatientRetryPolicy : IRetryPolicy
        {
            private const int MaxAttempts = 40;
            private static readonly int[] FirstDelaysSeconds = new int[] { 0, 2, 5 };
            private const int LaterDelaySeconds = 10;

            public TimeSpan? NextRetryDelay(RetryContext retryContext)
            {
                if (retryContext.PreviousRetryCount >= MaxAttempts)
                {
                    return null;
                }
                int attempt = (int)retryContext.PreviousRetryCount;
                int seconds = attempt < FirstDelaysSeconds.Length ? FirstDelaysSeconds[attempt] : LaterDelaySeconds;
                return TimeSpan.FromSeconds(seconds);
            }
        }
    }

    /// <summary>The server (or the client itself) refused something; the message is meant for the player.</summary>
    public sealed class ServerRefusedException : Exception
    {
        public ServerRefusedException(string message) : base(message)
        {
        }
    }
}
