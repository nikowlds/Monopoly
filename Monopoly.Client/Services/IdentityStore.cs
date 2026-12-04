using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Monopoly.Client.Services
{
    /// <summary>An identity remembered on this computer, so the player can come back to their seat.</summary>
    public sealed class StoredIdentity
    {
        public string ServerUrl { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string PlayerId { get; set; } = string.Empty;

        /// <summary>Secret token. Stored only in the user's own application data folder.</summary>
        public string Token { get; set; } = string.Empty;
    }

    /// <summary>One small file per (server, player name), so two clients on one computer can use different names.</summary>
    public sealed class IdentityStore
    {
        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web);

        private readonly string _directory;

        public IdentityStore(string directory)
        {
            _directory = directory;
        }

        public static string DefaultDirectory
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Monopoly"); }
        }

        public StoredIdentity? Load(string serverUrl, string name)
        {
            try
            {
                string path = GetPath(serverUrl, name);
                if (!File.Exists(path))
                {
                    return null;
                }
                StoredIdentity? identity = JsonSerializer.Deserialize<StoredIdentity>(File.ReadAllText(path), JsonOptions);
                if (identity == null || string.IsNullOrEmpty(identity.Token) || string.IsNullOrEmpty(identity.PlayerId))
                {
                    return null;
                }
                return identity;
            }
            catch (Exception ex) when (ex is IOException || ex is JsonException || ex is UnauthorizedAccessException)
            {
                return null;
            }
        }

        public void Save(StoredIdentity identity)
        {
            try
            {
                Directory.CreateDirectory(_directory);
                File.WriteAllText(GetPath(identity.ServerUrl, identity.Name), JsonSerializer.Serialize(identity, JsonOptions));
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // Not being able to remember the identity only means the player cannot resume after restarting the client.
            }
        }

        public void Delete(string serverUrl, string name)
        {
            try
            {
                string path = GetPath(serverUrl, name);
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
            }
        }

        private string GetPath(string serverUrl, string name)
        {
            string key = serverUrl.Trim().TrimEnd('/').ToLowerInvariant() + "|" + name.Trim().ToLowerInvariant();
            byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(key));
            return Path.Combine(_directory, "identity-" + Convert.ToHexString(hash).Substring(0, 24) + ".json");
        }
    }
}
