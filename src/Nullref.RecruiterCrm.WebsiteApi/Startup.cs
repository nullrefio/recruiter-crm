using System.Net;
using System.Reflection;
using System.Text;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using NodaTime;
using NodaTime.Serialization.SystemTextJson;
using Nullref.Common.Caching;
using Nullref.Common.DependencyInjection;
using Nullref.EFCore.Extensions;
using Nullref.NpiData.ApiClient;
using Nullref.RecruiterCrm.DataStorage.Services.Core;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Auth.Services;
using Nullref.RecruiterCrm.Integrations.Hirehub.ServiceInstallers;
using Nullref.RecruiterCrm.Integrations.Messaging;
using Nullref.RecruiterCrm.WebsiteApi.Controllers;
using Nullref.RecruiterCrm.WebsiteApi.ServiceInstallers;
using Nullref.RecruiterCrm.WebsiteApi.Exceptions;
using Nullref.RecruiterCrm.WebsiteApi.Middleware;
using Serilog;
using Serilog.Events;

[assembly: ApiConventionType(typeof(DefaultApiResponses))]

namespace Nullref.RecruiterCrm.WebsiteApi;

public sealed class Startup
{
    /// <summary>The shortest Jwt:SigningKey accepted. HMAC-SHA256 wants 256 bits; a shorter key makes the JWT library throw on first use.</summary>
    internal const int MinimumSigningKeyLength = 32;

    private readonly IWebHostEnvironment _environment;

    public Startup(IConfiguration configuration, IWebHostEnvironment environment)
    {
        Configuration = configuration;
        _environment = environment;
    }

    private IConfiguration Configuration { get; }

    public void ConfigureServices(IServiceCollection services)
    {
        services.AddControllers()
            .AddJsonOptions(x =>
            {
                // Enums go on the wire as names ("Engaged", "Sms"), not integers (standards.md section 18). The numeric values are
                // contractual in the database; the JSON contract is the name.
                x.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
                x.JsonSerializerOptions.ConfigureForNodaTime(DateTimeZoneProviders.Tzdb);
            });

        // Only the listed origins (the website) may call from a browser. Empty means no cross-origin caller at all, which is
        // right when the website is served from the same origin as the API.
        var allowedOrigins = Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
        services.AddCors(options =>
        {
            options.AddDefaultPolicy(policy =>
            {
                if (allowedOrigins.Length > 0)
                    policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod();
            });
        });

        // Behind a reverse proxy the caller's address is in X-Forwarded-For, and the rate limiters partition by it. Only the
        // proxies listed in ForwardedHeaders:KnownProxies are believed (plus loopback, the framework default): trusting any sender
        // would let a caller pick its own address and walk around every limit. Not listing the proxy fails safe (everyone shares
        // the proxy's address and so one partition). See WebsiteApi/AGENTS.md.
        var knownProxies = Configuration.GetSection("ForwardedHeaders:KnownProxies").Get<string[]>() ?? [];
        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            options.ForwardLimit = 1;
            foreach (var proxy in knownProxies)
            {
                if (IPAddress.TryParse(proxy, out var address))
                    options.KnownProxies.Add(address);
            }
        });

        // PostgreSQL when a connection string is configured. With none, Development gets an empty in-memory database so the
        // API boots for browsing Swagger; any other environment refuses to start rather than quietly run on a database that
        // forgets everything. Startup neither migrates nor seeds: schema comes from the migration runner, demo data from the
        // MockData.TestHarness console app, and the first administrator from the explicit "seed-first-admin" command (Program).
        services.AddScoped<IContextStartup>(_ => new ContextStartup(null));
        var connectionString = Configuration.GetConnectionString("Default");
        if (string.IsNullOrWhiteSpace(connectionString) && !_environment.IsDevelopment())
        {
            throw new InvalidOperationException(
                "ConnectionStrings:Default is not configured. Set the ConnectionStrings__Default environment variable.");
        }

        services.AddDbContext<DataContext>((sp, options) =>
        {
            if (!string.IsNullOrWhiteSpace(connectionString))
                options.UseRecruiterCrmNpgsql(connectionString);
            else
                options.UseInMemoryDatabase("recruitercrm");
        });

        services.AddScoped<ICacheProvider, MemoryCacheProvider>();

        // The one clock every service reads through IServiceConfiguration.DateService.
        services.AddSingleton<IDateService, DateService>();

        // One caller context per request, reachable under both of its shapes. Registering the concrete type once and forwarding
        // the interface to it is what guarantees the instance UserContextMiddleware writes UserId on is the instance every service
        // in that request reads it back from. Two separate AddScoped registrations would hand out two objects and the id would
        // silently always be empty (standards.md section 13).
        services.AddScoped<UserContextModel>();
        services.AddScoped<IUserContextService>(sp => sp.GetRequiredService<UserContextModel>());

        // Local JWT auth: tokens are minted by TokenService using this same signing key, issuer and audience, never obtained from
        // a third-party provider. Roles and permissions are not in the token; they are read from the database on every request.
        var jwtSettings = Configuration.GetSection("Jwt").Get<JwtSettings>() ?? new JwtSettings();
        if (string.IsNullOrWhiteSpace(jwtSettings.SigningKey) || jwtSettings.SigningKey.Length < MinimumSigningKeyLength)
        {
            throw new InvalidOperationException(
                $"Jwt:SigningKey is not configured or is shorter than {MinimumSigningKeyLength} characters. The API refuses to start " +
                "rather than sign tokens with a weak key. Set the Jwt__SigningKey environment variable.");
        }
        if (string.IsNullOrWhiteSpace(jwtSettings.Audience) || string.IsNullOrWhiteSpace(jwtSettings.Issuer))
        {
            // ValidateAudience is on below, and an empty Audience makes the JWT library omit the aud claim entirely: login
            // succeeds and every authenticated call after it 401s immediately. Failing at startup is far cheaper to diagnose.
            throw new InvalidOperationException(
                "Jwt:Issuer and Jwt:Audience must both be configured. With ValidateAudience on, an empty audience 401s " +
                "every authenticated request immediately after a successful login.");
        }
        services.AddSingleton(jwtSettings);

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwtSettings.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwtSettings.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings.SigningKey)),
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromMinutes(1),
                };
            });
        services.AddAuthorization();

        services.AddHttpClient();

        // NpiData is optional: without NpiData:BaseUrl the gateway answers every search with "NpiData is not configured" and the
        // API still starts. (AddNpiDataClient throws on an empty base URL, so it is only called when there is one.)
        var npiDataBaseUrl = Configuration["NpiData:BaseUrl"];
        if (!string.IsNullOrWhiteSpace(npiDataBaseUrl))
            services.AddNpiDataClient(options => options.BaseUrl = npiDataBaseUrl);

        // Every assembly with registrations has to be Include<>d, or its types are silently missing at runtime:
        //   this assembly           MediatR, Swagger, rate limiter and recurring-job installers
        //   Services.Core           the [ScopedLifetime] services, the generated MediatR handlers, SequenceDispatchJob, HandoffSyncJob
        //   Integrations.Messaging  MessagingInstaller (settings, senders, SNS verification)
        //   Integrations.Hirehub    HirehubInstaller (settings, the generated client, the gateway and the sync service)
        services.InstallServicesAllAssemblies(Configuration, Assembly.GetExecutingAssembly()
            .ToAssemblies()
            .Include<AuthService>()
            .Include<MessagingInstaller>()
            .Include<HirehubInstaller>());

        // The package registers every lifetime-attributed class twice; without this each recurring job runs twice.
        services.RemoveDuplicateRegistrations();
    }

    public void Configure(WebApplication app)
    {
        // First, so everything after it (the rate limiters in particular) sees the caller's real address.
        app.UseForwardedHeaders();

        app.UseSerilogRequestLogging(options =>
        {
            // The unsubscribe link carries its token in the path. The path is the one thing the request log would write down, so
            // that request is not logged at Information at all (an unhandled error on it is still logged by the exception handler).
            options.GetLevel = (httpContext, _, exception) =>
                httpContext.Request.Path.StartsWithSegments("/unsubscribe", StringComparison.OrdinalIgnoreCase)
                    ? LogEventLevel.Verbose
                    : exception is not null || httpContext.Response.StatusCode >= 500 ? LogEventLevel.Error : LogEventLevel.Information;
        });

        app.UseSecurityHeaders();

        // UseDeveloperExceptionPage must be registered before ConfigureExceptionHandler: middleware registered later runs closer
        // to the endpoint, so registering the developer page after our handler would let it swallow ForbiddenException and
        // friends into a generic 500 before ExceptionHandlerMiddleware ever sees them.
        if (_environment.IsDevelopment())
        {
            app.UseSwagger(c =>
            {
                c.RouteTemplate = "api/swagger/{documentName}/swagger.json";
            });

            app.UseSwaggerUI(c =>
            {
                c.RoutePrefix = "api/swagger";
                c.SwaggerEndpoint("v1/swagger.json", "Recruiter CRM API");
            });

            app.UseDeveloperExceptionPage();
        }
        else
        {
            app.UseHsts();
        }

        app.ConfigureExceptionHandler();

        app.UseCors();

        app.UseRateLimiter();

        app.UseAuthentication();

        // After UseAuthentication, or HttpContext.User carries no claims yet and every request would reach the service layer
        // looking anonymous; before UseAuthorization, so the caller is already on IUserContextService when any policy or endpoint
        // runs (standards.md section 7).
        app.UseUserContext();

        app.UseAuthorization();

        app.MapControllers();
    }
}
