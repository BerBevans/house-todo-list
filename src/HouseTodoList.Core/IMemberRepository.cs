namespace HouseTodoList.Core;

/// <summary>Reads and writes a house's members. Every query is scoped to one house (ADR 0005).</summary>
public interface IMemberRepository
{
    /// <summary>Stores a member.</summary>
    Task AddAsync(Member member, CancellationToken cancellationToken = default);

    /// <summary>Finds the member of the house with this email, ignoring case, or null.</summary>
    Task<Member?> FindByEmailAsync(HouseId houseId, string email, CancellationToken cancellationToken = default);

    /// <summary>Lists the house's members.</summary>
    Task<IReadOnlyList<Member>> ListAsync(HouseId houseId, CancellationToken cancellationToken = default);
}
