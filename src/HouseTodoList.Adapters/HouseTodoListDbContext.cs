using HouseTodoList.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace HouseTodoList.Adapters;

/// <summary>The app's SQLite database.</summary>
public sealed class HouseTodoListDbContext(DbContextOptions<HouseTodoListDbContext> options) : DbContext(options)
{
    /// <summary>The longest a house name may be.</summary>
    internal const int HouseNameMaxLength = 200;

    /// <summary>The longest a member's email may be.</summary>
    internal const int EmailMaxLength = 320;

    /// <summary>The longest a stored role name may be.</summary>
    internal const int RoleMaxLength = 20;

    private static readonly ValueConverter<HouseId, Guid> HouseIdConverter = new(id => id.Value, value => new HouseId(value));

    private static readonly ValueConverter<MemberId, Guid> MemberIdConverter = new(id => id.Value, value => new MemberId(value));

    /// <summary>The houses; one row for now.</summary>
    public DbSet<House> Houses => Set<House>();

    /// <summary>The members of every house.</summary>
    public DbSet<Member> Members => Set<Member>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.Entity<House>(house =>
        {
            house.ToTable("Houses");
            house.HasKey(h => h.Id);
            house.Property(h => h.Id).HasConversion(HouseIdConverter);
            house.Property(h => h.Name).IsRequired().HasMaxLength(HouseNameMaxLength);
        });

        modelBuilder.Entity<Member>(member =>
        {
            member.ToTable("Members");
            member.HasKey(m => m.Id);
            member.Property(m => m.Id).HasConversion(MemberIdConverter);
            member.Property(m => m.HouseId).HasConversion(HouseIdConverter);
            member.HasOne<House>().WithMany().HasForeignKey(m => m.HouseId).IsRequired();
            member.Property(m => m.Email).IsRequired().HasMaxLength(EmailMaxLength).UseCollation("NOCASE");
            member.Property(m => m.Role).IsRequired().HasConversion<string>().HasMaxLength(RoleMaxLength);
            member.HasIndex(m => new { m.HouseId, m.Email }).IsUnique();
        });
    }
}
