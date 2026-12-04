using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Threading.Tasks;
using Avalonia.Media.Imaging;
using Monopoly.Contracts;

namespace Monopoly.Client.Services
{
    /// <summary>
    /// Pawn pictures of the players in the room, downloaded from the server when their hash changes.
    /// A missing or broken picture simply means the pawn shows the colored circle with the initial.
    /// Call Observe from the UI thread; Changed is raised on the UI thread too.
    /// </summary>
    public sealed class AvatarCache
    {
        private static readonly HttpClient Http = new HttpClient();

        private readonly Dictionary<string, string> _hashes = new Dictionary<string, string>();
        private readonly Dictionary<string, Bitmap> _images = new Dictionary<string, Bitmap>();
        private readonly HashSet<string> _loading = new HashSet<string>();
        private string _serverUrl = string.Empty;

        public event Action? Changed;

        public void SetServer(string serverUrl)
        {
            if (_serverUrl != serverUrl)
            {
                _serverUrl = serverUrl.Trim().TrimEnd('/');
                _hashes.Clear();
                _images.Clear();
            }
        }

        public Bitmap? Get(string playerId)
        {
            Bitmap? image;
            if (_images.TryGetValue(playerId, out image))
            {
                return image;
            }
            return null;
        }

        /// <summary>Starts downloading the pictures that are new or changed.</summary>
        public void Observe(IEnumerable<MemberDto> members)
        {
            bool removed = false;
            foreach (MemberDto member in members)
            {
                if (member.AvatarHash.Length == 0)
                {
                    if (_images.Remove(member.PlayerId))
                    {
                        _hashes.Remove(member.PlayerId);
                        removed = true;
                    }
                    continue;
                }

                string? known;
                if (_hashes.TryGetValue(member.PlayerId, out known) && known == member.AvatarHash)
                {
                    continue;
                }
                string key = member.PlayerId + ":" + member.AvatarHash;
                if (_loading.Add(key))
                {
                    Task discard = FetchAsync(member.PlayerId, member.AvatarHash, key);
                }
            }
            if (removed)
            {
                RaiseChanged();
            }
        }

        private async Task FetchAsync(string playerId, string hash, string key)
        {
            try
            {
                byte[] bytes = await Http.GetByteArrayAsync(_serverUrl + ContractNames.AvatarPath + playerId);
                Bitmap bitmap = new Bitmap(new MemoryStream(bytes));
                _images[playerId] = bitmap;
                _hashes[playerId] = hash;
                RaiseChanged();
            }
            catch (Exception)
            {
                // No picture is not an error.
            }
            finally
            {
                _loading.Remove(key);
            }
        }

        private void RaiseChanged()
        {
            Action? handler = Changed;
            if (handler != null)
            {
                handler();
            }
        }
    }
}
