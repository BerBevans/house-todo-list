using HouseTodoList.Core;
using Microsoft.EntityFrameworkCore;

namespace HouseTodoList.Adapters;

/// <summary>The app's SQLite database.</summary>
public sealed class HouseTodoListDbContext(DbContextOptions<HouseTodoListDbContext> options) : DbContext(options)
{
    /// <summary>The longest a house name may be.</summary>
    internal const int HouseNameMaxLength = 200;

    /// <summary>The houses; one row for now.</summary>
    public DbSet<House> Houses => Set<House>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.Entity<House>(house =>
        {
            house.ToTable("Houses");
            house.HasKey(h => h.Id);
            house.Property(h => h.Name).IsRequired().HasMaxLength(HouseNameMaxLength);
        });
    }
}
