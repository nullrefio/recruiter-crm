namespace Nullref.RecruiterCrm.MockData;

/// <summary>
/// Everything the seeder will write, built in memory and not yet saved. Building has no database access, so it is deterministic and
/// testable without one; <see cref="MockDataSeeder.Persist"/> writes it.
/// </summary>
public sealed class MockDataSet
{
    public DateTime UtcNow { get; init; }

    public List<Brand> Brands { get; } = [];
    public List<Team> Teams { get; } = [];
    public List<AppUser> Users { get; } = [];
    public List<MessageTemplate> Templates { get; } = [];
    public List<Sequence> Sequences { get; } = [];
    public List<SequenceStep> Steps { get; } = [];
    public List<SavedSearch> SavedSearches { get; } = [];

    /// <summary>Suppressions that belong to no prospect (a number a compliance contact asked to block).</summary>
    public List<Suppression> Suppressions { get; } = [];

    public List<ProspectBundle> Prospects { get; } = [];

    /// <summary>
    /// When each suppressed (type, value) was suppressed. A message sent to that value must predate it; the tests check this against the
    /// rows, because the suppression's own timestamp is the context's audit stamp until the seeder rebases it.
    /// </summary>
    public Dictionary<(ContactPointTypeConstants Type, string Value), DateTime> SuppressedAt { get; } = new();

    /// <summary>
    /// The time each row should read as created (reference-compared). <c>ContextBase</c> stamps <c>CreatedTimestamp</c> with the real clock
    /// on insert, so without a second pass every seeded row would read "created just now"; the outbox sorts by it.
    /// </summary>
    public Dictionary<object, DateTime> CreatedAt { get; } = new(ReferenceEqualityComparer.Instance);

    /// <summary>The unsubscribe signing key the bodies' links were signed with.</summary>
    public string UnsubscribeSigningKey { get; init; } = string.Empty;

    public IEnumerable<ContactPoint> AllContactPoints => Prospects.SelectMany(x => x.ContactPoints);
    public IEnumerable<ConsentRecord> AllConsents => Prospects.SelectMany(x => x.Consents);
    public IEnumerable<Enrollment> AllEnrollments => Prospects.SelectMany(x => x.Enrollments);
    public IEnumerable<Message> AllMessages => Prospects.SelectMany(x => x.Messages);
    public IEnumerable<Activity> AllActivities => Prospects.SelectMany(x => x.Activities);
    public IEnumerable<FollowUpTask> AllFollowUps => Prospects.SelectMany(x => x.FollowUps);
    public IEnumerable<Suppression> AllSuppressions => Suppressions.Concat(Prospects.SelectMany(x => x.Suppressions));
}

/// <summary>One prospect and everything that hangs off it, so that a prospect already in the database is skipped as a unit.</summary>
public sealed class ProspectBundle
{
    public Prospect Prospect { get; init; } = null!;
    public List<ContactPoint> ContactPoints { get; } = [];
    public List<ConsentRecord> Consents { get; } = [];
    public List<Enrollment> Enrollments { get; } = [];
    public List<Message> Messages { get; } = [];
    public List<Activity> Activities { get; } = [];
    public List<FollowUpTask> FollowUps { get; } = [];
    public List<Suppression> Suppressions { get; } = [];
    public Handoff? Handoff { get; set; }

    /// <summary>Set for the hand-built showcase prospects: what each one is there to demonstrate.</summary>
    public string? Showcase { get; init; }
}
