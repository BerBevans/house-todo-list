namespace HouseTodoList.Core;

/// <summary>Decides whether a verified email belongs to a member of the house (ADR 0007).</summary>
public sealed class HouseMembership(IHouseRepository houses, IMemberRepository members)
{
    /// <summary>
    /// Finds the house's member with this email, ignoring case and padding, or null if there is none.
    /// Throws <see cref="ArgumentNullException"/> if the email is null.
    /// </summary>
    public async Task<Member?> FindMemberAsync(string email, CancellationToken cancellationToken = default)
    {
        var normalised = Member.NormaliseEmail(email);
        if (normalised.Length == 0)
        {
            return null;
        }

        var house = await houses.GetHouseAsync(cancellationToken).ConfigureAwait(false);
        return await members.FindByEmailAsync(house.Id, normalised, cancellationToken).ConfigureAwait(false);
    }
}
