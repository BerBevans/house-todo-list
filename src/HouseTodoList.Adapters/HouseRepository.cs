using HouseTodoList.Core;
using Microsoft.EntityFrameworkCore;

namespace HouseTodoList.Adapters;

public sealed class HouseRepository(HouseTodoListDbContext db) : IHouseRepository
{
    public Task<House> GetHouseAsync(CancellationToken cancellationToken = default) =>
        db.Houses.AsNoTracking().SingleAsync(cancellationToken);
}
