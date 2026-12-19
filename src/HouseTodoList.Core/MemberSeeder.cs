namespace HouseTodoList.Core;

/// <summary>Makes sure the members listed in configuration are stored. It only adds; it never removes or changes one.</summary>
public sealed class MemberSeeder(IMemberRepository members)
{
    /// <summary>
    /// Checks every configured member, then adds those the house does not have yet.
    /// Throws <see cref="InvalidOperationException"/> naming the problem, before storing anything, if any is invalid.
    /// </summary>
    public async Task SeedAsync(HouseId houseId, IReadOnlyList<ConfiguredMember> configured, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(configured);
        var wanted = Validate(configured);

        foreach (var (email, role) in wanted)
        {
            if (await members.FindByEmailAsync(houseId, email, cancellationToken).ConfigureAwait(false) is null)
            {
                await members.AddAsync(new Member(MemberId.New(), houseId, email, role), cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private static List<(string Email, MemberRole Role)> Validate(IReadOnlyList<ConfiguredMember> configured)
    {
        var wanted = new List<(string Email, MemberRole Role)>();
        for (var i = 0; i < configured.Count; i++)
        {
            var email = Member.NormaliseEmail(configured[i].Email ?? string.Empty);
            var at = email.IndexOf('@', StringComparison.Ordinal);
            if (at < 1 || at == email.Length - 1 || email.IndexOf('@', at + 1) >= 0)
            {
                throw new InvalidOperationException(
                    $"Member {i}'s email is not valid: it needs exactly one '@' with something on each side. Messages name members by position, never by address.");
            }

            var roleName = Array.Find(Enum.GetNames<MemberRole>(), n => string.Equals(n, configured[i].Role?.Trim(), StringComparison.OrdinalIgnoreCase));
            if (roleName is null)
            {
                throw new InvalidOperationException(
                    $"Member {i} has the role '{configured[i].Role}', which is unknown. The roles are Owner and Helper.");
            }

            var first = wanted.FindIndex(w => w.Email == email);
            if (first >= 0)
            {
                throw new InvalidOperationException($"Members {first} and {i} have the same email, ignoring case and spaces.");
            }

            wanted.Add((email, Enum.Parse<MemberRole>(roleName)));
        }

        return wanted;
    }
}
