using System;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Monopoly.Server.Data;

namespace Monopoly.Server.Services
{
    /// <summary>A freshly created identity. The token is shown once and only its hash is stored.</summary>
    public sealed class IssuedIdentity
    {
        public IssuedIdentity(PlayerAccount account, string token)
        {
            Account = account;
            Token = token;
        }

        public PlayerAccount Account { get; }
        public string Token { get; }
    }

    /// <summary>Simple identity: a name and a random secret token. No passwords yet.</summary>
    public sealed class PlayerService
    {
        public const int MaxNameLength = 24;
        private const int TokenBytes = 32;

        private readonly IDbContextFactory<MonopolyDbContext> _factory;

        public PlayerService(IDbContextFactory<MonopolyDbContext> factory)
        {
            _factory = factory;
        }

        public async Task<IssuedIdentity> CreateAsync(string? name)
        {
            string trimmed = (name ?? string.Empty).Trim();
            if (trimmed.Length == 0 || trimmed.Length > MaxNameLength)
            {
                throw new GameCommandException("Nazwa gracza musi mieć od 1 do " + MaxNameLength + " znaków.");
            }

            string token = Convert.ToHexString(RandomNumberGenerator.GetBytes(TokenBytes));
            PlayerAccount account = new PlayerAccount();
            account.Id = Guid.NewGuid().ToString("N");
            account.Name = trimmed;
            account.TokenHash = Hash(token);
            account.CreatedUtc = DateTime.UtcNow;

            await using (MonopolyDbContext db = await _factory.CreateDbContextAsync())
            {
                db.Players.Add(account);
                await db.SaveChangesAsync();
            }
            return new IssuedIdentity(account, token);
        }

        public async Task<PlayerAccount?> FindByTokenAsync(string token)
        {
            if (string.IsNullOrWhiteSpace(token))
            {
                return null;
            }
            string hash = Hash(token);
            await using (MonopolyDbContext db = await _factory.CreateDbContextAsync())
            {
                return await db.Players.AsNoTracking().FirstOrDefaultAsync(p => p.TokenHash == hash);
            }
        }

        private static string Hash(string token)
        {
            byte[] bytes = SHA256.HashData(Encoding.UTF8.GetBytes(token));
            return Convert.ToHexString(bytes);
        }
    }
}
