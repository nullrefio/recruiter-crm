using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Auth.Services;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Authorization.Services;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Tests;

/// <summary>
/// Base class for every Services.Core test: a fresh in-memory <see cref="DataContext"/> per test, a real
/// <see cref="ServiceConfiguration"/> (null logger, no cache, a clock the test controls) and, unless a test opts out,
/// a small cast of users to sign in as.
/// </summary>
/// <remarks>
/// <para>
/// <b>The cast.</b> Two teams. Team A has a team lead, two recruiters and a viewer; team B has one recruiter; and
/// there is one admin with no team. Every "can this caller see that row" test is built from these, because the
/// interesting cases are all about who owns what. A test that needs more builds it with the <c>Add*</c> helpers
/// below rather than relying on a big dataset seeded for every test.
/// </para>
/// <para>
/// <b>Signing in.</b> The services never take a caller id as an argument; they read
/// <c>IUserContextService.UserId</c>, which <c>UserContextMiddleware</c> fills from the bearer token in a real
/// request. <see cref="SignInAs"/> is the test-side equivalent and <see cref="SignOut"/> leaves the context anonymous.
/// </para>
/// <para>
/// <b>The clock.</b> <see cref="Now"/> is what <c>IDateService.CurrentDate</c> returns; assign it to move time.
/// </para>
/// <para>
/// <b>InMemory caveats</b> (standards.md section 24): it is case-sensitive, does not enforce foreign keys, and cannot
/// prove SQL translation. Behaviour that depends on PostgreSQL is recorded as unverified in the service tests' AGENTS.md.
/// </para>
/// </remarks>
public abstract class TestBase : IDisposable
{
    /// <summary>Meets <see cref="PasswordPolicy"/>. Every seeded user has it.</summary>
    protected const string TestPassword = "Test-password-1";

    /// <summary>Hashing is deliberately slow (210,000 iterations), so it is done once for the whole run.</summary>
    private static readonly string TestPasswordHash = PasswordHasher.Hash(TestPassword);

    protected readonly ITestOutputHelper _outputHelper;
    protected readonly DataContext context;
    protected readonly IServiceConfiguration serviceConfiguration;

    /// <summary>The caller context the services under test share. Set it with <see cref="SignInAs"/>.</summary>
    protected readonly UserContextModel userContext = new();

    /// <summary>The services' clock. Move it by assigning <see cref="Now"/>.</summary>
    protected readonly DateService dateService;

    protected readonly IBrandResolver brandResolver;

    /// <summary>The instant <see cref="dateService"/> reports. Defaults to the real UTC time when the test started.</summary>
    protected DateTime Now { get; set; } = DateTime.UtcNow;

    protected DbEntity.Team TeamA { get; private set; } = null!;
    protected DbEntity.Team TeamB { get; private set; } = null!;
    protected DbEntity.AppUser Admin { get; private set; } = null!;
    protected DbEntity.AppUser TeamLead { get; private set; } = null!;
    protected DbEntity.AppUser RecruiterA1 { get; private set; } = null!;
    protected DbEntity.AppUser RecruiterA2 { get; private set; } = null!;
    protected DbEntity.AppUser RecruiterB1 { get; private set; } = null!;
    protected DbEntity.AppUser Viewer { get; private set; } = null!;

    private int _sequence;
    private bool _disposed;

    /// <param name="outputHelper">xUnit output.</param>
    /// <param name="seedCast">False gives a completely empty database (for first-run seeding tests).</param>
    protected TestBase(ITestOutputHelper outputHelper, bool seedCast = true)
    {
        _outputHelper = outputHelper;

        var options = new DbContextOptionsBuilder<DataContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .EnableSensitiveDataLogging()
            .ConfigureWarnings(warnings =>
                warnings.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        context = new DataContext(new ContextStartup("test-user"), options);
        context.Database.EnsureCreated();

        dateService = new DateService(() => Now);
        brandResolver = new BrandResolver(context);

        serviceConfiguration = new ServiceConfiguration(
            context,
            NullLoggerFactory.Instance,
            userContext,
            new NoCacheProvider(),
            dateService,
            brandResolver);

        if (seedCast)
        {
            TeamA = AddTeam("Team A");
            TeamB = AddTeam("Team B");
            Admin = AddUser(UserRoleConstants.Admin, null, "admin@example.com");
            TeamLead = AddUser(UserRoleConstants.TeamLead, TeamA.Id, "lead.a@example.com");
            RecruiterA1 = AddUser(UserRoleConstants.Recruiter, TeamA.Id, "recruiter.a1@example.com");
            RecruiterA2 = AddUser(UserRoleConstants.Recruiter, TeamA.Id, "recruiter.a2@example.com");
            RecruiterB1 = AddUser(UserRoleConstants.Recruiter, TeamB.Id, "recruiter.b1@example.com");
            Viewer = AddUser(UserRoleConstants.Viewer, TeamA.Id, "viewer.a@example.com");
        }

        // Building the fixture tracks every row it creates. Leaving them tracked would let a test read a stale
        // in-memory graph instead of what the query actually returns, the most misleading way for an EF test to pass.
        context.ChangeTracker.Clear();
    }

    /// <summary>
    /// Creates the service under test, passing <see cref="serviceConfiguration"/> as the first constructor argument
    /// (which every <c>ServiceBase</c>-derived service takes) followed by any further dependencies it needs.
    /// </summary>
    protected T GetService<T>(params object[] ctorArgs) where T : ServiceBase
        => (T)Activator.CreateInstance(typeof(T), new object[] { serviceConfiguration }.Concat(ctorArgs).ToArray())!;

    /// <summary>The real access service, for services that take an <see cref="IAccessService"/>.</summary>
    protected IAccessService access => GetService<AccessService>();

    /// <summary>The settings the token service signs with. Test-only key, never a deployed one (HMAC-SHA256 needs 256 bits).</summary>
    protected JwtSettings jwtSettings { get; } = new()
    {
        Issuer = "recruitercrm-tests",
        Audience = "recruitercrm-tests",
        SigningKey = "recruitercrm-unit-test-signing-key-not-a-secret-0123456789",
        ExpirationDays = 1,
    };

    /// <summary>
    /// The real <see cref="TokenService"/> rather than a mock: a mock proves the call happened, the real one proves
    /// the token it returns actually validates.
    /// </summary>
    protected ITokenService tokenService => new TokenService(jwtSettings, dateService);

    /// <summary>Says who the services under test should think is calling: the test equivalent of a request with that user's bearer token.</summary>
    protected void SignInAs(Guid userId) => userContext.UserId = userId;

    /// <summary>Leaves the context anonymous, as an unauthenticated request would.</summary>
    protected void SignOut() => userContext.UserId = Guid.Empty;

    // ------------------------------------------------------------------------------- fixture growth

    protected DbEntity.Team AddTeam(string? name = null)
    {
        var n = ++_sequence;
        var team = new DbEntity.Team { Name = name ?? $"Test Team {n}", IsActive = true };
        context.Team.Add(team);
        context.SaveChanges();
        return team;
    }

    protected DbEntity.AppUser AddUser(UserRoleConstants role, Guid? teamId, string? email = null, bool isActive = true)
    {
        var n = ++_sequence;
        var user = new DbEntity.AppUser
        {
            FirstName = "Test",
            LastName = $"{role}{n}",
            Email = email ?? $"user-{n}@example.com",
            PasswordHash = TestPasswordHash,
            Role = role,
            TeamId = teamId,
            IsActive = isActive,
        };
        context.AppUser.Add(user);
        context.SaveChanges();
        return user;
    }

    protected DbEntity.Brand AddBrand(string? code = null)
    {
        var n = ++_sequence;
        var brand = new DbEntity.Brand
        {
            Code = code ?? $"B{n}",
            Name = $"Test Brand {n}",
            SortOrder = n,
            IsActive = true,
        };
        context.Brand.Add(brand);
        context.SaveChanges();
        return brand;
    }

    protected DbEntity.Prospect AddProspect(
        Guid ownerUserId,
        string? lastName = null,
        ProspectStageConstants stage = ProspectStageConstants.New,
        string? npi = null,
        string? timeZoneId = "America/New_York",
        string? stateCode = "GA")
    {
        var n = ++_sequence;
        var prospect = new DbEntity.Prospect
        {
            FirstName = "Pat",
            LastName = lastName ?? $"Prospect{n}",
            Npi = npi,
            StateCode = stateCode,
            TimeZoneId = timeZoneId,
            OwnerUserId = ownerUserId,
            Stage = stage,
            StageChangedTimestamp = Now,
        };
        context.Prospect.Add(prospect);
        context.SaveChanges();
        return prospect;
    }

    /// <summary>
    /// A contact point on a prospect. The default value is a fresh, valid, already-normalised phone number or email address.
    /// Pass a value to share one between prospects (the suppression list is global).
    /// </summary>
    protected DbEntity.ContactPoint AddContactPoint(
        Guid prospectId,
        ContactPointTypeConstants type = ContactPointTypeConstants.Phone,
        string? value = null,
        ContactPointKindConstants kind = ContactPointKindConstants.Personal,
        bool isPrimary = false,
        bool isActive = true)
    {
        var n = ++_sequence;
        var point = new DbEntity.ContactPoint
        {
            ProspectId = prospectId,
            Type = type,
            Kind = kind,
            Value = value ?? (type == ContactPointTypeConstants.Phone ? $"+1404555{n % 10000:0000}" : $"contact{n}@example.com"),
            Source = ContactPointSourceConstants.Entered,
            IsPrimary = isPrimary,
            IsActive = isActive,
        };
        context.ContactPoint.Add(point);
        context.SaveChanges();
        return point;
    }

    /// <summary>A consent record. The default is a granted, un-withdrawn one.</summary>
    protected DbEntity.ConsentRecord AddConsent(
        DbEntity.ContactPoint point,
        ChannelConstants channel,
        ConsentStatusConstants status = ConsentStatusConstants.Granted,
        bool withdrawn = false)
    {
        var consent = new DbEntity.ConsentRecord
        {
            ProspectId = point.ProspectId,
            ContactPointId = point.Id,
            Channel = channel,
            Status = withdrawn ? ConsentStatusConstants.Withdrawn : status,
            Method = ConsentMethodConstants.WebForm,
            WordingShown = "I agree to be contacted.",
            ConsentTimestamp = Now,
            WithdrawnTimestamp = withdrawn ? Now : null,
        };
        context.ConsentRecord.Add(consent);
        context.SaveChanges();
        return consent;
    }

    protected DbEntity.Suppression AddSuppression(
        ContactPointTypeConstants type,
        string value,
        SuppressionReasonConstants reason = SuppressionReasonConstants.Manual,
        Guid? prospectId = null)
    {
        var suppression = new DbEntity.Suppression
        {
            Type = type,
            NormalizedValue = value,
            Reason = reason,
            ProspectId = prospectId,
        };
        context.Suppression.Add(suppression);
        context.SaveChanges();
        return suppression;
    }

    /// <summary>A message template. The default is an active text message with a valid body, or an email with a subject.</summary>
    protected DbEntity.MessageTemplate AddTemplate(
        ChannelConstants channel = ChannelConstants.Sms,
        string? name = null,
        bool isActive = true,
        string? body = null,
        string? subject = null)
    {
        var n = ++_sequence;
        var template = new DbEntity.MessageTemplate
        {
            Name = name ?? $"Template {n}",
            Channel = channel,
            Subject = channel == ChannelConstants.Email ? subject ?? "New roles for {{first_name}}" : null,
            Body = body ?? (channel == ChannelConstants.Sms
                ? "Hi {{first_name}}, {{recruiter_name}} here with new roles in {{state}}."
                : "Hi {{first_name}},\n\nI have roles in {{city}} that may suit a {{profession}}.\n\n{{recruiter_name}}"),
            IsActive = isActive,
        };
        context.MessageTemplate.Add(template);
        context.SaveChanges();
        return template;
    }

    protected DbEntity.Sequence AddSequence(Guid ownerUserId, bool isActive = true, string? name = null)
    {
        var n = ++_sequence;
        var sequence = new DbEntity.Sequence { Name = name ?? $"Sequence {n}", OwnerUserId = ownerUserId, IsActive = isActive };
        context.Sequence.Add(sequence);
        context.SaveChanges();
        return sequence;
    }

    /// <summary>A step of a sequence; its channel is the template's.</summary>
    protected DbEntity.SequenceStep AddStep(
        DbEntity.Sequence sequence,
        DbEntity.MessageTemplate template,
        int stepNumber,
        int delayHours = 0,
        int startHour = 9,
        int endHour = 17)
    {
        var step = new DbEntity.SequenceStep
        {
            SequenceId = sequence.Id,
            StepNumber = stepNumber,
            Channel = template.Channel,
            MessageTemplateId = template.Id,
            DelayHours = delayHours,
            SendWindowStartHour = startHour,
            SendWindowEndHour = endHour,
        };
        context.SequenceStep.Add(step);
        context.SaveChanges();
        return step;
    }

    protected DbEntity.Enrollment AddEnrollment(
        Guid prospectId,
        Guid sequenceId,
        EnrollmentStatusConstants status = EnrollmentStatusConstants.Active,
        int currentStepNumber = 0,
        DateTime? nextSendTimestamp = null)
    {
        var enrollment = new DbEntity.Enrollment
        {
            ProspectId = prospectId,
            SequenceId = sequenceId,
            Status = status,
            CurrentStepNumber = currentStepNumber,
            NextSendTimestamp = status is EnrollmentStatusConstants.Active or EnrollmentStatusConstants.Paused ? nextSendTimestamp ?? Now : null,
            EnrolledTimestamp = Now,
        };
        context.Enrollment.Add(enrollment);
        context.SaveChanges();
        return enrollment;
    }

    protected virtual void Dispose(bool disposing)
    {
        if (_disposed) return;
        if (disposing)
        {
            context.Database.EnsureDeleted();
            context.Dispose();
        }
        _disposed = true;
    }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }
}
