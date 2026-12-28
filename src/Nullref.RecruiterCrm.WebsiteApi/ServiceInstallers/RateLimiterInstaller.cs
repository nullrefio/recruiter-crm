using System.Reflection;
using System.Threading.RateLimiting;
using Nullref.Common.DependencyInjection;

namespace Nullref.RecruiterCrm.WebsiteApi.ServiceInstallers;

/// <summary>
/// The rate limits (standards.md section 21): one global fixed-window limiter per caller address, plus a named policy for each
/// anonymous endpoint. Named policies run <b>in addition to</b> the global limiter, not instead of it. Over a limit the answer is 429.
/// </summary>
/// <remarks>
/// <para>
/// <b>The caller address.</b> The partition key is <c>HttpContext.Connection.RemoteIpAddress</c>. Behind a reverse proxy that is the
/// proxy's address unless forwarded headers are applied first; <c>Startup.Configure</c> does that (<c>UseForwardedHeaders</c>, before
/// <c>UseRateLimiter</c>), trusting only the proxies listed in <c>ForwardedHeaders</c> configuration. If the proxies are not
/// configured, every caller shares one partition (the proxy) and the limit becomes a limit on everybody together; that fails safe.
/// </para>
/// <para>
/// <b>The policies.</b> <see cref="WebhooksPolicy"/> (the three provider webhooks) is sized by
/// <see cref="MessagingSettings.WebhookRateLimitPerMinute"/> and <see cref="UnsubscribePolicy"/> (the unsubscribe page and one-click
/// post) by <see cref="MessagingSettings.UnsubscribeRateLimitPerMinute"/>; both are read through
/// <see cref="MessagingSettings.FromConfiguration"/>, the same reader the messaging installer uses, so the two never disagree.
/// <see cref="LoginPolicy"/> slows password guessing on the one anonymous API route.
/// </para>
/// </remarks>
public class RateLimiterInstaller : IServiceInstaller
{
    /// <summary>The provider webhooks (<c>POST /api/v1/webhook/...</c>). Per address, per minute.</summary>
    public const string WebhooksPolicy = "webhooks";

    /// <summary>The unsubscribe page and one-click post (<c>/unsubscribe/{token}</c>). Per address, per minute.</summary>
    public const string UnsubscribePolicy = "unsubscribe";

    /// <summary>Login (<c>POST /api/v1/auth/login</c>). Per address, per minute.</summary>
    public const string LoginPolicy = "login";

    public void InstallServices(IServiceCollection services, IConfiguration configuration, Dictionary<string, string> bag, params Assembly[] assemblies)
        => InstallServices(services, configuration, assemblies);

    public void InstallServices(IServiceCollection services, IConfiguration configuration, params Assembly[] assemblies)
    {
        var settings = configuration.GetSection("RateLimiting").Get<RateLimiterSettings>() ?? new RateLimiterSettings();
        var messaging = MessagingSettings.FromConfiguration(configuration);

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: Partition(httpContext),
                    factory: _ => Window(settings.PermitLimit, settings.WindowSeconds, settings.QueueLimit)));

            options.AddPolicy(WebhooksPolicy, httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: Partition(httpContext),
                    factory: _ => Window(messaging.WebhookRateLimitPerMinute, 60, 0)));

            options.AddPolicy(UnsubscribePolicy, httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: Partition(httpContext),
                    factory: _ => Window(messaging.UnsubscribeRateLimitPerMinute, 60, 0)));

            options.AddPolicy(LoginPolicy, httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: Partition(httpContext),
                    factory: _ => Window(settings.LoginPermitLimit, settings.WindowSeconds, 0)));
        });
    }

    private static string Partition(HttpContext httpContext)
        => httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";

    private static FixedWindowRateLimiterOptions Window(int permitLimit, int windowSeconds, int queueLimit)
        => new()
        {
            PermitLimit = permitLimit,
            Window = TimeSpan.FromSeconds(windowSeconds),
            QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
            QueueLimit = queueLimit,
        };
}

public class RateLimiterSettings
{
    /// <summary>Requests per address per window, over the whole API.</summary>
    public int PermitLimit { get; set; } = 300;

    public int WindowSeconds { get; set; } = 60;

    public int QueueLimit { get; set; } = 0;

    /// <summary>Login attempts per address per window (the <c>login</c> policy).</summary>
    public int LoginPermitLimit { get; set; } = 10;
}
