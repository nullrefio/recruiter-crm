using System.Text.Json;
using System.Text.Json.Serialization;

namespace Nullref.RecruiterCrm.MockData;

/// <summary>
/// The demo dataset: two teams, eight recruiters (plus two team leads, an admin and a viewer), about 1,000 prospects across brands and
/// stages, three sequences, and 90 days of history. <see cref="Build"/> makes the rows in memory (no database, deterministic);
/// <see cref="Persist"/> writes them; <see cref="Seed"/> does both. Never run from API startup: the harness runs it on purpose.
/// </summary>
/// <remarks>
/// <para>
/// <b>Why a simulation.</b> The rows are not made up one table at a time. Each prospect gets a short life (sourced, consent, enrolled,
/// messages dispatched through the same contact check the real pipeline makes, a reply or STOP or bounce, follow-ups, a hand-off) and the
/// rows that life would have left are written. So a Blocked message really was refused for the reason it says, and a withdrawn consent
/// really follows a STOP.
/// </para>
/// <para>
/// <b>Determinism.</b> Everything random comes from <see cref="SeededRandom"/> (one stream per prospect), every id is derived from the
/// row's natural key (<see cref="MockIds"/>), and every date is relative to <see cref="MockDataOptions.UtcNow"/>. Two builds with the
/// same options are identical, byte for byte. Only that "now" moves between runs.
/// </para>
/// </remarks>
public static partial class MockDataSeeder
{
    /// <summary>Random prospects after the 15 showcase ones: 985 + 15 = 1,000.</summary>
    public const int DefaultProspectCount = 985;

    public const int ShowcaseCount = 15;

    public const int RandomSeed = 20260401;

    /// <summary>The user name stamped on every seeded row's CreatedBy and ModifiedBy.</summary>
    public const string AuditUser = "mock-data";

    internal const string LogOnlyProvider = "LogOnly";

    /// <summary>How far back the reference rows (users, brands, templates) are dated.</summary>
    internal const int ReferenceAgeDays = 120;

    // ------------------------------------------------------------------------------------------------ small helpers

    /// <summary>Drops the sub-second part and marks the value UTC. Every seeded date goes through this, so nothing is Unspecified.</summary>
    internal static DateTime Sec(DateTime value)
    {
        var utc = value.Kind == DateTimeKind.Local ? value.ToUniversalTime() : value;
        return new DateTime(utc.Ticks - utc.Ticks % TimeSpan.TicksPerSecond, DateTimeKind.Utc);
    }

    internal static string? Cut(string? text, int maxLength)
        => text is null || text.Length <= maxLength ? text : text[..maxLength];

    /// <summary>The NPI of showcase prospect <paramref name="number"/> (1 to <see cref="ShowcaseCount"/>). Stable across runs.</summary>
    public static string ShowcaseNpi(int number)
        => SyntheticNpi.Create(90_000_000L + number);

    /// <summary>The sign-in email of a seeded user: <c>first.last@example.com</c>, lower case.</summary>
    public static string EmailFor(string first, string last)
        => $"{EmailAllocator.Clean(first)}.{EmailAllocator.Clean(last)}@example.com";

    /// <summary>The seeded sign-ins: email, role, team name (or null) and the one shared password.</summary>
    public static IReadOnlyList<(string Email, UserRoleConstants Role, string? Team)> DemoLogins()
        => UserSpecs.Select(x => (EmailFor(x.First, x.Last), x.Role, x.Team == 0 ? null : TeamNames[x.Team - 1])).ToList();

    // ------------------------------------------------------------------------------------------------ build

    /// <summary>Builds the whole dataset in memory. No database access.</summary>
    public static MockDataSet Build(MockDataOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (options.UnsubscribeSigningKey is null || options.UnsubscribeSigningKey.Length < UnsubscribeToken.MinKeyLength)
            throw new ArgumentException($"The unsubscribe signing key must be at least {UnsubscribeToken.MinKeyLength} characters.", nameof(options));
        if (string.IsNullOrWhiteSpace(options.PublicBaseUrl))
            throw new ArgumentException("The public base URL is required (the unsubscribe links in the email bodies use it).", nameof(options));
        if (options.ProspectCount < 0)
            throw new ArgumentOutOfRangeException(nameof(options), "The prospect count cannot be negative.");

        var now = Sec(options.UtcNow ?? DateTime.UtcNow);
        var set = new MockDataSet { UtcNow = now, UnsubscribeSigningKey = options.UnsubscribeSigningKey };
        var context = new BuildContext { Now = now, Set = set, Options = options };

        BuildReferenceData(context, options.PasswordHash ?? PasswordHasher.Hash(MockDataOptions.DemoPassword));

        foreach (var draft in ShowcaseDrafts(context))
            set.Prospects.Add(ProspectBuilder.Build(context, draft));

        if (!options.SmallTest)
        {
            for (var i = 0; i < options.ProspectCount; i++)
                set.Prospects.Add(ProspectBuilder.Build(context, RandomDraft(context, i)));
        }

        BuildStandaloneSuppressions(context);
        BuildSavedSearches(context);
        return set;
    }

    private static void BuildReferenceData(BuildContext ctx, string passwordHash)
    {
        var set = ctx.Set;
        var created = ctx.Now.AddDays(-ReferenceAgeDays);
        var offset = 0;

        DateTime Next() => Sec(created.AddSeconds(++offset));

        foreach (var spec in BrandSpecs)
        {
            var brand = new Brand
            {
                Code = spec.Code,
                Name = spec.Name,
                WebsiteUrl = spec.Website,
                PostalAddress = spec.PostalAddress,
                SortOrder = spec.SortOrder,
                IsActive = true,
            }.WithId("brand", spec.Code);
            set.Brands.Add(brand);
            ctx.BrandsByCode[spec.Code] = brand;
            set.CreatedAt[brand] = Next();
        }

        foreach (var name in TeamNames)
        {
            var team = new Team { Name = name, IsActive = true }.WithId("team", name);
            set.Teams.Add(team);
            set.CreatedAt[team] = Next();
        }

        foreach (var spec in UserSpecs)
        {
            var email = EmailFor(spec.First, spec.Last);
            ctx.Emails.Reserve(email);

            var user = new AppUser
            {
                FirstName = spec.First,
                LastName = spec.Last,
                Email = email,
                PasswordHash = passwordHash,
                Role = spec.Role,
                TeamId = spec.Team == 0 ? null : set.Teams[spec.Team - 1].Id,
                IsActive = true,
                TimeZoneId = spec.TimeZone,
            }.WithId("user", email);
            set.Users.Add(user);
            ctx.UsersById[user.Id] = user;
            set.CreatedAt[user] = Next();

            if (spec.Role == UserRoleConstants.TeamLead)
                set.Teams[spec.Team - 1].LeadUserId = user.Id;

            if (spec.Role is UserRoleConstants.TeamLead or UserRoleConstants.Recruiter)
                (spec.Team == 1 ? ctx.Team1Owners : ctx.Team2Owners).Add(user);
        }

        ctx.Phones.Reserve(ProspectBuilder.InboundSmsTo);

        var templates = new Dictionary<string, MessageTemplate>(StringComparer.Ordinal);
        foreach (var spec in TemplateSpecs)
        {
            var template = new MessageTemplate
            {
                Name = spec.Name,
                Channel = spec.Channel,
                Subject = spec.Subject,
                Body = spec.Body,
                BrandId = null,
                IsActive = true,
            }.WithId("template", spec.Key);
            set.Templates.Add(template);
            templates[spec.Key] = template;
            set.CreatedAt[template] = Next();
        }

        foreach (var spec in SequenceSpecs)
        {
            var lead = set.Users.First(x => x.Role == UserRoleConstants.TeamLead && x.TeamId == set.Teams[spec.OwnerTeam - 1].Id);
            var sequence = new Sequence
            {
                Name = spec.Name,
                Description = spec.Description,
                OwnerUserId = lead.Id,
                IsActive = true,
            }.WithId("sequence", spec.Name);
            set.Sequences.Add(sequence);
            set.CreatedAt[sequence] = Next();

            var info = new SequenceInfo { Sequence = sequence };
            for (var i = 0; i < spec.Steps.Length; i++)
            {
                var (templateKey, delay, start, end) = spec.Steps[i];
                var template = templates[templateKey];
                var step = new SequenceStep
                {
                    SequenceId = sequence.Id,
                    StepNumber = i + 1,
                    Channel = template.Channel,
                    MessageTemplateId = template.Id,
                    DelayHours = delay,
                    SendWindowStartHour = start,
                    SendWindowEndHour = end,
                }.WithId("step", $"{spec.Name}|{i + 1}");
                set.Steps.Add(step);
                set.CreatedAt[step] = Next();
                info.Steps.Add(new StepInfo { Step = step, Template = template });
            }

            ctx.Sequences.Add(info);
        }
    }

    /// <summary>A few numbers and addresses on the suppression list that belong to no prospect (people who wrote to the compliance inbox).</summary>
    private static void BuildStandaloneSuppressions(BuildContext ctx)
    {
        var rng = new SeededRandom(SeededRandom.Mix(RandomSeed, -1));
        var admin = ctx.Set.Users.First(x => x.Role == UserRoleConstants.Admin);

        void Add(ContactPointTypeConstants type, string value)
        {
            var at = Sec(ctx.Now.AddDays(-rng.Between(10.0, 60.0)));
            var suppression = new Suppression
            {
                Type = type,
                NormalizedValue = value,
                Reason = SuppressionReasonConstants.Manual,
                Detail = "Removal requested through the compliance inbox.",
                ProspectId = null,
                AddedByUserId = admin.Id,
            }.WithId("suppression", $"{type}|{value}");
            ctx.Set.Suppressions.Add(suppression);
            ctx.Set.SuppressedAt[(type, value)] = at;
            ctx.Set.CreatedAt[suppression] = at;
        }

        for (var i = 0; i < 3; i++)
            Add(ContactPointTypeConstants.Phone, ctx.Phones.Allocate(Cities[i * 7].AreaCodes));
        for (var i = 1; i <= 2; i++)
            Add(ContactPointTypeConstants.Email, ctx.Emails.Personal("removal", $"request{i}"));
    }

    private static readonly JsonSerializerOptions CriteriaJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private static readonly (string[] States, string[] Credentials, string? Specialty)[] SavedSearchCriteria =
    [
        (["GA", "FL", "AL", "SC", "NC", "TN"], ["MD", "DO"], "Family Medicine"),
        (["NC", "SC"], ["MD", "DO"], "Hospital Medicine"),
        (["IL", "OH", "IN", "MI", "WI", "MN"], ["NP"], "Psychiatric and Mental Health"),
        (["CO", "UT", "AZ", "NM"], ["CRNA"], null),
        (["TX"], ["RN"], "Critical Care"),
        (["FL"], ["PT"], null),
        (["TX", "LA", "MS", "AL", "FL"], ["MD", "DO"], "Emergency Medicine"),
        (["WA", "OR"], ["OT"], null),
        (["OH", "KY", "IN", "WV"], ["MD", "DO"], "Anesthesiology"),
        (["PA", "MD", "VA", "DE", "NJ"], ["PA"], "Orthopedic Surgery"),
        (["GA"], ["SLP"], null),
        (["TX"], ["MD", "DO"], "Pediatrics"),
    ];

    private static void BuildSavedSearches(BuildContext ctx)
    {
        var rng = new SeededRandom(SeededRandom.Mix(RandomSeed, -2));
        var owners = ctx.Owners.ToList();

        for (var i = 0; i < SavedSearchNames.Length; i++)
        {
            var owner = owners[i % owners.Count];
            var (states, credentials, specialty) = SavedSearchCriteria[i];
            var ranRecently = rng.Chance(0.7);

            var search = new SavedSearch
            {
                OwnerUserId = owner.Id,
                Name = SavedSearchNames[i],
                CriteriaJson = JsonSerializer.Serialize(
                    new { credentialFilter = credentials, stateFilter = states, specialty, primaryTaxonomyOnly = false },
                    CriteriaJsonOptions),
                LastRunTimestamp = ranRecently ? Sec(ctx.Now.AddDays(-rng.Between(0.1, 30.0))) : null,
                LastResultCount = ranRecently ? rng.Between(20, 400) : null,
            }.WithId("savedsearch", $"{owner.Id}|{SavedSearchNames[i]}");

            ctx.Set.SavedSearches.Add(search);
            ctx.Set.CreatedAt[search] = Sec(ctx.Now.AddDays(-rng.Between(5.0, 60.0)));
        }
    }

    // ------------------------------------------------------------------------------------------------ summary

    public static MockDataSummary Summarize(MockDataSet set)
        => new(
            set.Brands.Count, set.Teams.Count, set.Users.Count, set.Templates.Count, set.Sequences.Count, set.Steps.Count,
            set.Prospects.Count, set.AllContactPoints.Count(), set.AllConsents.Count(), set.AllSuppressions.Count(),
            set.AllEnrollments.Count(), set.AllMessages.Count(), set.AllActivities.Count(), set.AllFollowUps.Count(),
            set.Prospects.Count(x => x.Handoff is not null), set.SavedSearches.Count);
}

/// <summary>Row counts of a built or seeded dataset, for the harness to print.</summary>
public sealed record MockDataSummary(
    int Brands,
    int Teams,
    int Users,
    int Templates,
    int Sequences,
    int Steps,
    int Prospects,
    int ContactPoints,
    int Consents,
    int Suppressions,
    int Enrollments,
    int Messages,
    int Activities,
    int FollowUps,
    int Handoffs,
    int SavedSearches);
