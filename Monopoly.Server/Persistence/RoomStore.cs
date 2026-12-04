using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Monopoly.Server.Data;
using Monopoly.Server.Game;

namespace Monopoly.Server.Persistence
{
    /// <summary>Saves rooms to SQLite and reads the unfinished ones back at startup.</summary>
    public sealed class RoomStore
    {
        private readonly IDbContextFactory<MonopolyDbContext> _factory;

        public RoomStore(IDbContextFactory<MonopolyDbContext> factory)
        {
            _factory = factory;
        }

        public async Task SaveAsync(Room room)
        {
            string json = RoomSerializer.Serialize(room);
            await using (MonopolyDbContext db = await _factory.CreateDbContextAsync())
            {
                RoomRecord? record = await db.Rooms.FindAsync(room.Code);
                if (record == null)
                {
                    record = new RoomRecord();
                    record.Code = room.Code;
                    db.Rooms.Add(record);
                }
                record.HostPlayerId = room.HostPlayerId;
                record.Status = room.Status.ToString();
                record.Json = json;
                record.UpdatedUtc = DateTime.UtcNow;
                await db.SaveChangesAsync();
            }
        }

        public async Task<IReadOnlyList<RoomRecord>> LoadUnfinishedAsync()
        {
            string finished = RoomStatus.Finished.ToString();
            await using (MonopolyDbContext db = await _factory.CreateDbContextAsync())
            {
                List<RoomRecord> records = await db.Rooms.AsNoTracking().Where(r => r.Status != finished).ToListAsync();
                return records;
            }
        }
    }
}
