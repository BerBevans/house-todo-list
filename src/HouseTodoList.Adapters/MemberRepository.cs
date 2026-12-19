using HouseTodoList.Core;
using Microsoft.EntityFrameworkCore;

namespace HouseTodoList.Adapters;

public sealed class MemberRepository(HouseTodoListDbContext db) : IMemberRepository
{
    public async Task AddAsync(Member member, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(member);
        db.Members.Add(member with { Email = Member.NormaliseEmail(member.Email) });
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public Task<Member?> FindByEmailAsync(HouseId houseId, string email, CancellationToken cancellationToken = default)
    {
        var normalised = Member.NormaliseEmail(email);
        return db.Members.AsNoTracking().SingleOrDefaultAsync(m => m.HouseId == houseId && m.Email == normalised, cancellationToken);
    }

    public async Task<IReadOnlyList<Member>> ListAsync(HouseId houseId, CancellationToken cancellationToken = default) =>
        await db.Members.AsNoTracking().Where(m => m.HouseId == houseId).OrderBy(m => m.Email).ToListAsync(cancellationToken).ConfigureAwait(false);
}
