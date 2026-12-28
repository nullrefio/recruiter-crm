namespace Nullref.RecruiterCrm.WebsiteApi.Middleware;

/// <summary>
/// The one place global response headers are set (standards.md section 21). Nearly everything this API returns is JSON, so the
/// policy is the strict one: never sniffed, never framed, no referrer leaking ids to another origin.
/// </summary>
/// <remarks>
/// The one HTML response is the unsubscribe page under <c>/unsubscribe</c>; it gets a Content-Security-Policy that allows no script,
/// no style and no sub-resource at all (the page is deliberately unstyled), only the form post back to itself. Swagger UI
/// (Development only) is left alone because that policy would break it.
/// </remarks>
public sealed class SecurityHeadersMiddleware
{
    private const string UnsubscribePathPrefix = "/unsubscribe";
    private const string UnsubscribePolicy = "default-src 'none'; form-action 'self'; frame-ancestors 'none'; base-uri 'none'";

    private readonly RequestDelegate _next;

    public SecurityHeadersMiddleware(RequestDelegate next)
    {
        _next = next.ThrowIfArgumentNull();
    }

    public Task Invoke(HttpContext context)
    {
        var isUnsubscribePage = context.Request.Path.StartsWithSegments(UnsubscribePathPrefix, StringComparison.OrdinalIgnoreCase);

        context.Response.OnStarting(() =>
        {
            var headers = context.Response.Headers;
            headers["X-Content-Type-Options"] = "nosniff";
            headers["X-Frame-Options"] = "DENY";
            headers["Referrer-Policy"] = "no-referrer";
            headers["Cross-Origin-Resource-Policy"] = "same-site";
            if (isUnsubscribePage)
                headers["Content-Security-Policy"] = UnsubscribePolicy;
            return Task.CompletedTask;
        });

        return _next(context);
    }
}

public static class SecurityHeadersMiddlewareExtensions
{
    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app)
        => app.UseMiddleware<SecurityHeadersMiddleware>();
}
