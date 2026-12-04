using Microsoft.EntityFrameworkCore;

namespace Monopoly.Server.Data
{
    public class MonopolyDbContext : DbContext
    {
        public MonopolyDbContext(DbContextOptions<MonopolyDbContext> options) : base(options)
        {
        }

        public DbSet<PlayerAccount> Players
        {
            get { return Set<PlayerAccount>(); }
        }

        public DbSet<RoomRecord> Rooms
        {
            get { return Set<RoomRecord>(); }
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<PlayerAccount>(entity =>
            {
                entity.ToTable("Players");
                entity.HasKey(p => p.Id);
                entity.Property(p => p.Name).IsRequired();
                entity.Property(p => p.TokenHash).IsRequired();
                entity.HasIndex(p => p.TokenHash).IsUnique();
            });

            modelBuilder.Entity<RoomRecord>(entity =>
            {
                entity.ToTable("Rooms");
                entity.HasKey(r => r.Code);
                entity.Property(r => r.HostPlayerId).IsRequired();
                entity.Property(r => r.Status).IsRequired();
                entity.Property(r => r.Json).IsRequired();
            });
        }
    }
}
