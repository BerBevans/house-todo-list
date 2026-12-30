using System.Security.Claims;
using HouseTodoList.Core;

namespace HouseTodoList.Web;

/// <summary>Finds the house a page's signed-in member belongs to.</summary>
internal static class MemberHouse
{
    /// <summary>The signed-in member's house. The membership gate has already refused anyone who isn't a member, so there is always one.</summary>
    internal static async Task<HouseId> HouseOfMemberAsync(this HouseMembership membership, ClaimsPrincipal user, CancellationToken cancellationToken) =>
        (await membership.FindMemberAsync(AccessAuthentication.EmailOf(user)!, cancellationToken).ConfigureAwait(false))!.HouseId;
}
