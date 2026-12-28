using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Nullref.RecruiterCrm.Infrastructure;

namespace Nullref.RecruiterCrm.WebsiteApi.Tests;

/// <summary>
/// Boots the real <see cref="Startup"/>/<see cref="Program"/> pipeline (routing, JWT, the permission filter, the exception handler, model
/// validation, the rate limiter) against an isolated in-memory <see cref="DataContext"/>, unique per factory instance. One factory per test
/// class through <c>IClassFixture</c>, so classes cannot see each other's writes.
/// </summary>
/// <remarks>
/// <para>
/// <b>Why the whole pipeline.</b> The service tests prove the services. What is left is everything between the socket and the service: that
/// the action is gated, that <c>UserContextMiddleware</c> puts the token's subject on <c>IUserContextService</c>, that a domain exception
/// becomes the right status code, and that an anonymous provider endpoint is reachable and answers what the provider expects.
/// </para>
/// <para>
/// <b>Signing in is real.</b> There is no fake authentication handler: tests sign in through <c>POST /api/v1/auth/login</c> as one of the
/// <see cref="TestCast"/>. A test handler would prove the actions are gated; the real login proves the token the API issues is the token it
/// accepts, which is where the audience/issuer/key mistakes live. (The design mentions a test auth handler; this is the stricter
/// alternative and is recorded in AGENTS.md.)
/// </para>
/// <para>
/// <b>Configuration.</b> <see cref="Startup"/> refuses to start without a signing key, so the factory supplies a test-only one. The recurring
/// job timers are off (they would run against the in-memory database while a test is looking at it), the kill switches stay off, the rate
/// limits are lifted except where a subclass lowers one on purpose (<see cref="ExtraSettings"/>), and the Twilio and unsubscribe settings are
/// set so a signed webhook and a real unsubscribe token can be built in the test.
/// </para>
/// </remarks>
public class CustomWebApplicationFactory : WebApplicationFactory<Program>
{
    /// <summary>Test-only signing key, at least 32 characters. Never a deployed one.</summary>
    public const string TestSigningKey = "recruitercrm-integration-test-signing-key-not-a-secret-0123456789";

    public const string TestIssuer = "recruitercrm-tests";
    public const string TestAudience = "recruitercrm-tests";

    /// <summary>Meets the password policy. Every cast member has it.</summary>
    public const string TestPassword = "Test-password-1";

    public const string TwilioAuthToken = "twilio-it-auth-token";
    public const string TwilioInboundUrl = "https://crm.example.com/api/v1/webhook/twilio/inbound";
    public const string TwilioStatusUrl = "https://crm.example.com/api/v1/webhook/twilio/status";
    public const string UnsubscribeSigningKey = "it-unsubscribe-signing-key-0123456789abcdef";
    public const string SnsTopicArn = "arn:aws:sns:us-east-1:123456789012:crm-email";

    /// <summary>Hashing is deliberately slow, so it is done once for the whole run.</summary>
    private static readonly string PasswordHash = PasswordHasher.Hash(TestPassword);

    private readonly string _databaseName = Guid.NewGuid().ToString();

    /// <summary>Who is in the database. Set when the host is first built, which <c>CreateClient()</c> does.</summary>
    public TestCast Cast { get; private set; } = null!;

    /// <summary>Settings a subclass adds on top of the defaults (for example a very low rate limit). Later values win.</summary>
    protected virtual IReadOnlyDictionary<string, string?> ExtraSettings { get; } = new Dictionary<string, string?>();

    protected override IHost CreateHost(IHostBuilder builder)
    {
        var host = base.CreateHost(builder);

        using (var scope = host.Services.CreateScope())
        {
            // Startup neither migrates nor seeds, so this is what puts anything in front of the endpoints under test.
            Cast = Seed(scope.ServiceProvider.GetRequiredService<DataContext>());
        }

        return host;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Swagger is only wired up in Development, and SwaggerSpecTests reads it.
        builder.UseEnvironment("Development");

        {
            var settings = new Dictionary<string, string?>
            {
                // An empty string, not null: a null in-memory value falls through to a lower-priority provider, and a developer's
                // appsettings.Development.json may point at a real database.
                ["ConnectionStrings:Default"] = "",
                ["Jwt:Issuer"] = TestIssuer,
                ["Jwt:Audience"] = TestAudience,
                ["Jwt:SigningKey"] = TestSigningKey,
                ["Jwt:ExpirationDays"] = "1",
                ["RecurringJobs:Enabled"] = "false",
                ["NpiData:BaseUrl"] = "",
                // The limiters would otherwise start rejecting midway through a class that makes a few dozen calls, and the failure
                // looks like a broken endpoint. A class that tests a limit lowers exactly one of these in ExtraSettings.
                ["RateLimiting:PermitLimit"] = "100000",
                ["RateLimiting:LoginPermitLimit"] = "100000",
                ["Messaging:WebhookRateLimitPerMinute"] = "100000",
                ["Messaging:UnsubscribeRateLimitPerMinute"] = "100000",
                ["Messaging:PublicBaseUrl"] = "https://crm.example.com",
                ["Messaging:UnsubscribeSigningKey"] = UnsubscribeSigningKey,
                ["Messaging:PostalAddress"] = "100 Main Street, Atlanta, GA 30301",
                ["Messaging:Twilio:AccountSid"] = "AC1",
                ["Messaging:Twilio:AuthToken"] = TwilioAuthToken,
                ["Messaging:Twilio:InboundUrl"] = TwilioInboundUrl,
                ["Messaging:Twilio:StatusCallbackUrl"] = TwilioStatusUrl,
                ["Messaging:Email:SnsTopicArn"] = SnsTopicArn,
            };

            foreach (var (key, value) in ExtraSettings)
                settings[key] = value;

            // Program reads configuration eagerly in Main, before a ConfigureAppConfiguration callback runs under minimal hosting,
            // so the settings are exported as environment variables, which WebApplication.CreateBuilder reads straight away.
            foreach (var (key, value) in settings)
                Environment.SetEnvironmentVariable(key.Replace(":", "__"), value);

            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(settings));
        }

        builder.ConfigureTestServices(services =>
        {
            // Startup's AddDbContext registers an IDbContextOptionsConfiguration<DataContext> lambda. Removing only
            // DbContextOptions<DataContext> leaves it in place, so both shapes go and the in-memory provider below is the only one.
            services.RemoveAll<IDbContextOptionsConfiguration<DataContext>>();
            services.RemoveAll<DbContextOptions<DataContext>>();
            services.AddDbContext<DataContext>(options => options.UseInMemoryDatabase(_databaseName));
        });
    }

    private static TestCast Seed(DataContext context)
    {
        var teamA = new DbEntity.Team { Name = "Team A", IsActive = true };
        var teamB = new DbEntity.Team { Name = "Team B", IsActive = true };
        context.Team.AddRange(teamA, teamB);
        context.SaveChanges();

        DbEntity.AppUser User(UserRoleConstants role, Guid? teamId, string email) => new()
        {
            FirstName = "Test",
            LastName = role.ToString(),
            Email = email,
            PasswordHash = PasswordHash,
            Role = role,
            TeamId = teamId,
            IsActive = true,
        };

        var admin = User(UserRoleConstants.Admin, null, TestCast.AdminEmail);
        var lead = User(UserRoleConstants.TeamLead, teamA.Id, TestCast.TeamLeadEmail);
        var recruiterA = User(UserRoleConstants.Recruiter, teamA.Id, TestCast.RecruiterAEmail);
        var recruiterB = User(UserRoleConstants.Recruiter, teamB.Id, TestCast.RecruiterBEmail);
        var viewer = User(UserRoleConstants.Viewer, teamA.Id, TestCast.ViewerEmail);
        context.AppUser.AddRange(admin, lead, recruiterA, recruiterB, viewer);
        context.SaveChanges();

        DbEntity.Prospect Prospect(string lastName, Guid ownerId) => new()
        {
            FirstName = "Pat",
            LastName = lastName,
            StateCode = "GA",
            TimeZoneId = "America/New_York",
            OwnerUserId = ownerId,
            Stage = ProspectStageConstants.New,
            StageChangedTimestamp = DateTime.UtcNow,
        };

        var prospectA = Prospect("ProspectA", recruiterA.Id);
        var prospectB = Prospect("ProspectB", recruiterB.Id);
        context.Prospect.AddRange(prospectA, prospectB);
        context.SaveChanges();

        DbEntity.ContactPoint Point(ContactPointTypeConstants type, string value) => new()
        {
            ProspectId = prospectA.Id,
            Type = type,
            Kind = ContactPointKindConstants.Personal,
            Value = value,
            Source = ContactPointSourceConstants.Entered,
            IsPrimary = true,
            IsActive = true,
        };

        var phone = Point(ContactPointTypeConstants.Phone, TestCast.ProspectAPhone);
        var email = Point(ContactPointTypeConstants.Email, TestCast.ProspectAEmail);
        var secondEmail = Point(ContactPointTypeConstants.Email, TestCast.ProspectASecondEmail);
        secondEmail.IsPrimary = false;
        context.ContactPoint.AddRange(phone, email, secondEmail);
        context.SaveChanges();

        DbEntity.ConsentRecord Consent(DbEntity.ContactPoint point, ChannelConstants channel) => new()
        {
            ProspectId = prospectA.Id,
            ContactPointId = point.Id,
            Channel = channel,
            Status = ConsentStatusConstants.Granted,
            Method = ConsentMethodConstants.WebForm,
            WordingShown = "I agree to be contacted.",
            ConsentTimestamp = DateTime.UtcNow,
        };

        context.ConsentRecord.AddRange(Consent(phone, ChannelConstants.Sms), Consent(email, ChannelConstants.Email), Consent(secondEmail, ChannelConstants.Email));
        context.SaveChanges();
        context.ChangeTracker.Clear();

        return new TestCast
        {
            TeamAId = teamA.Id,
            TeamBId = teamB.Id,
            AdminId = admin.Id,
            TeamLeadId = lead.Id,
            RecruiterAId = recruiterA.Id,
            RecruiterBId = recruiterB.Id,
            ViewerId = viewer.Id,
            ProspectAId = prospectA.Id,
            ProspectBId = prospectB.Id,
            PhoneContactPointAId = phone.Id,
            EmailContactPointAId = email.Id,
            SecondEmailContactPointAId = secondEmail.Id,
        };
    }
}
