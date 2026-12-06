using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace HouseTodoList.Adapters;

/// <summary>Lets the EF Core tooling create the context to scaffold migrations. Never used at run time.</summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<HouseTodoListDbContext>
{
    public HouseTodoListDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<HouseTodoListDbContext>().UseSqlite("Data Source=design-time.db").Options);
}
