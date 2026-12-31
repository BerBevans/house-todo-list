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

    private static readonly ValueConverter<JobId, Guid> JobIdConverter = new(id => id.Value, value => new JobId(value));

    private static readonly ValueConverter<AreaId, Guid> AreaIdConverter = new(id => id.Value, value => new AreaId(value));

    private static readonly ValueConverter<DateTimeOffset, long> UtcTicksConverter = new(time => time.UtcTicks, ticks => new DateTimeOffset(ticks, TimeSpan.Zero));

    /// <summary>The houses; one row for now.</summary>
    public DbSet<House> Houses => Set<House>();

    /// <summary>The members of every house.</summary>
    public DbSet<Member> Members => Set<Member>();

    /// <summary>The jobs of every house.</summary>
    public DbSet<Job> Jobs => Set<Job>();

    /// <summary>The areas of every house.</summary>
    public DbSet<Area> Areas => Set<Area>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.Entity<Job>(job =>
        {
            job.ToTable("Jobs");
            job.HasKey(j => j.Id);
            job.Property(j => j.Id).HasConversion(JobIdConverter);
            job.Property(j => j.HouseId).HasConversion(HouseIdConverter);
            job.HasOne<House>().WithMany().HasForeignKey(j => j.HouseId).IsRequired();
            job.Property(j => j.Title).IsRequired().HasMaxLength(Job.TitleMaxLength);
            job.Property(j => j.Description).HasMaxLength(Job.DescriptionMaxLength);
            job.Property(j => j.Created).HasConversion(UtcTicksConverter);
            job.Property(j => j.Priority).HasDefaultValue(JobPriority.Medium);
            job.Property(j => j.AreaId).HasConversion(AreaIdConverter);
            job.HasOne<Area>().WithMany().HasForeignKey(j => j.AreaId).OnDelete(DeleteBehavior.SetNull);
            job.HasIndex(j => j.AreaId);
        });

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

        modelBuilder.Entity<Area>(area =>
        {
            area.ToTable("Areas");
            area.HasKey(a => a.Id);
            area.Property(a => a.Id).HasConversion(AreaIdConverter);
            area.Property(a => a.HouseId).HasConversion(HouseIdConverter);
            area.HasOne<House>().WithMany().HasForeignKey(a => a.HouseId).IsRequired();
            area.Property(a => a.Name).IsRequired().HasMaxLength(Area.NameMaxLength).UseCollation("NOCASE");
            area.HasIndex(a => new { a.HouseId, a.Name }).IsUnique();
        });
    }
}
