using System;
using System.Threading.Tasks;
using Monopoly.Contracts;

namespace Monopoly.Client.Services
{
    public enum ConnectionState
    {
        Disconnected,
        Connecting,
        Connected,
        Reconnecting
    }

    /// <summary>
    /// The server as the client sees it: commands go out, "Update" messages (events + full state) come in.
    /// Command names are in ContractNames. A refused command throws an exception whose message is for the player.
    /// </summary>
    public interface IGameServer : IAsyncDisposable
    {
        /// <summary>Raised on a background thread.</summary>
        event Action<RoomUpdateDto>? UpdateReceived;

        /// <summary>Raised on a background thread.</summary>
        event Action<ConnectionState>? ConnectionStateChanged;

        ConnectionState State { get; }

        Task<CreatePlayerResponse> CreateIdentityAsync(string serverUrl, string name);

        Task ConnectAsync(string serverUrl, string token);

        Task DisconnectAsync();

        Task SendAsync(string command, params object[] args);

        Task<T> RequestAsync<T>(string command, params object[] args);
    }
}
