using System.Security.Claims;

namespace Nullref.RecruiterCrm.WebsiteApi.Middleware;

/// <summary>
/// Copies the caller's id off the validated bearer token onto the request's
/// <see cref="IUserContextService"/>, so the service layer can read who is calling without every
/// controller passing it down.
/// </summary>
/// <remarks>
/// <para>
/// Must be registered <b>after</b> <c>UseAuthentication()</c>: before it, <c>HttpContext.User</c> carries no claims
/// and every request would look anonymous.
/// </para>
/// <para>
/// An anonymous or malformed token leaves <c>UserId</c> at <see cref="Guid.Empty"/> rather than throwing. Rejecting
/// here would 401 the anonymous routes (login), which is not this middleware's decision to make. <c>[Authorize]</c>
/// gates the routes, and <see cref="Guid.Empty"/> matches no account row for anything that slips past.
/// </para>
/// </remarks>
public sealed class UserContextMiddleware
{
    private readonly RequestDelegate _next;

    public UserContextMiddleware(RequestDelegate next)
    {
        _next = next.ThrowIfArgumentNull();
    }

    public async Task Invoke(HttpContext context, IUserContextService userContext)
    {
        // Resolved as a parameter rather than from context.RequestServices so it is the same
        // scoped instance the services in this request will be handed.
        var value = context.User?.FindFirstValue(ClaimTypes.NameIdentifier);
        if (Guid.TryParse(value, out var userId))
            userContext.UserId = userId;

        await _next(context);
    }
}

public static class UserContextMiddlewareExtensions
{
    public static IApplicationBuilder UseUserContext(this IApplicationBuilder app)
        => app.UseMiddleware<UserContextMiddleware>();
}
