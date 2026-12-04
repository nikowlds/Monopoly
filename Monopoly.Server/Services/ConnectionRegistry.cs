using System.Collections.Generic;

namespace Monopoly.Server.Services
{
    /// <summary>Which SignalR connections each player currently has. A player is "connected" while they have at least one.</summary>
    public sealed class ConnectionRegistry
    {
        private readonly object _sync = new object();
        private readonly Dictionary<string, HashSet<string>> _byPlayer = new Dictionary<string, HashSet<string>>();

        public void Add(string playerId, string connectionId)
        {
            lock (_sync)
            {
                HashSet<string>? connections;
                if (!_byPlayer.TryGetValue(playerId, out connections))
                {
                    connections = new HashSet<string>();
                    _byPlayer[playerId] = connections;
                }
                connections.Add(connectionId);
            }
        }

        public void Remove(string playerId, string connectionId)
        {
            lock (_sync)
            {
                HashSet<string>? connections;
                if (_byPlayer.TryGetValue(playerId, out connections))
                {
                    connections.Remove(connectionId);
                    if (connections.Count == 0)
                    {
                        _byPlayer.Remove(playerId);
                    }
                }
            }
        }

        public bool IsConnected(string playerId)
        {
            lock (_sync)
            {
                return _byPlayer.ContainsKey(playerId);
            }
        }
    }
}
