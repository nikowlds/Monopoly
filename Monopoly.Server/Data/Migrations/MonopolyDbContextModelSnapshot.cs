#nullable disable
// Snapshot of the model after the InitialCreate migration (written by hand; `dotnet ef` regenerates it).
using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Monopoly.Server.Data.Migrations
{
    [DbContext(typeof(MonopolyDbContext))]
    public class MonopolyDbContextModelSnapshot : ModelSnapshot
    {
        protected override void BuildModel(ModelBuilder modelBuilder)
        {
#pragma warning disable 612, 618
            modelBuilder.HasAnnotation("ProductVersion", "10.0.10");

            modelBuilder.Entity("Monopoly.Server.Data.PlayerAccount", b =>
            {
                b.Property<string>("Id")
                    .HasColumnType("TEXT");

                b.Property<DateTime>("CreatedUtc")
                    .HasColumnType("TEXT");

                b.Property<string>("Name")
                    .IsRequired()
                    .HasColumnType("TEXT");

                b.Property<string>("TokenHash")
                    .IsRequired()
                    .HasColumnType("TEXT");

                b.HasKey("Id");

                b.HasIndex("TokenHash")
                    .IsUnique();

                b.ToTable("Players", (string)null);
            });

            modelBuilder.Entity("Monopoly.Server.Data.RoomRecord", b =>
            {
                b.Property<string>("Code")
                    .HasColumnType("TEXT");

                b.Property<string>("HostPlayerId")
                    .IsRequired()
                    .HasColumnType("TEXT");

                b.Property<string>("Json")
                    .IsRequired()
                    .HasColumnType("TEXT");

                b.Property<string>("Status")
                    .IsRequired()
                    .HasColumnType("TEXT");

                b.Property<DateTime>("UpdatedUtc")
                    .HasColumnType("TEXT");

                b.HasKey("Code");

                b.ToTable("Rooms", (string)null);
            });
#pragma warning restore 612, 618
        }
    }
}
