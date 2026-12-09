using HouseTodoList.Core;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Routing;

namespace HouseTodoList.Web;

/// <summary>
/// Lets only the house's members past the sign-in (ADR 0007). Access lets any Google account through, so this
/// is the only thing between a stranger and the house's data. It sits after authorization and refuses a
/// non-member before any endpoint runs, by showing the holding page with a 403.
/// </summary>
internal sealed class MembershipGate(RequestDelegate next, MembershipGate.PipelineStart pipeline)
{
    /// <summary>The holding page's route, the one path a non-member may reach. Matched whole, never as a prefix.</summary>
    internal const string HoldingPagePath = "/not-invited";

    /// <summary>The first middleware's next delegate, so the gate can send a request through routing again.</summary>
    internal sealed class PipelineStart
    {
        internal RequestDelegate? Run { get; set; }
    }

    public async Task InvokeAsync(HttpContext context, HouseMembership membership)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(membership);

        if (context.GetEndpoint()?.Metadata.GetMetadata<IAllowAnonymous>() is not null
            || context.Request.Path.Equals(HoldingPagePath, StringComparison.OrdinalIgnoreCase))
        {
            await next(context).ConfigureAwait(false);
            return;
        }

        var email = AccessAuthentication.EmailOf(context.User);
        if (email is not null && await membership.FindMemberAsync(email, context.RequestAborted).ConfigureAwait(false) is not null)
        {
            await next(context).ConfigureAwait(false);
            return;
        }

        await ShowHoldingPageAsync(context).ConfigureAwait(false);
    }

    /// <summary>Runs the whole pipeline again for the holding page, which sets the 403 itself, and puts the request back.</summary>
    private async Task ShowHoldingPageAsync(HttpContext context)
    {
        var path = context.Request.Path;
        var method = context.Request.Method;
        var endpoint = context.GetEndpoint();
        context.SetEndpoint(null);
        context.Features.Get<IRouteValuesFeature>()?.RouteValues.Clear();
        context.Request.Path = HoldingPagePath;
        context.Request.Method = HttpMethods.Get;
        try
        {
            await pipeline.Run!(context).ConfigureAwait(false);
        }
        finally
        {
            context.Request.Path = path;
            context.Request.Method = method;
            context.SetEndpoint(endpoint);
        }
    }
}
