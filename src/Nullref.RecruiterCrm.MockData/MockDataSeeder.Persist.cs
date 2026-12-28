using Nullref.EFCore.Extensions;

namespace Nullref.RecruiterCrm.MockData;

public static partial class MockDataSeeder
{
    private const int ProspectsPerSave = 40;

    /// <summary>Builds the dataset and writes it. <paramref name="options"/>.<see cref="MockDataOptions.PurgeData"/> decides whether the database is emptied first.</summary>
    public static async Task<MockDataSet> Seed(DataContext context, MockDataOptions options, ILogger? logger = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(options);

        var set = Build(options);
        await Persist(context, set, options.PurgeData, logger, cancellationToken);
        return set;
    }

    /// <summary>
    /// Writes a built dataset. Rows that already exist (same deterministic id) are skipped, so running it again over a seeded database
    /// adds nothing and breaks nothing; a foreign row that collides with a unique key (an email, a brand code, an NPI) makes the save fail.
    /// </summary>
    public static async Task Persist(DataContext context, MockDataSet set, bool purge, ILogger? logger = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(set);

        if (purge)
            await Purge(context, logger, cancellationToken);

        // The context stamps CreatedTimestamp with the real clock on insert, which would make 90 days of history read "created just now"
        // (and the outbox sorts by it). So the stamps are switched off and each row gets its own through IAuditableEntity.Reset.
        var stampAudit = context.SetAuditFieldsOnSaveEnabled;
        context.SetAuditFieldsOnSaveEnabled = false;
        try
        {
            await PersistReferenceData(context, set, logger, cancellationToken);
            await PersistProspects(context, set, logger, cancellationToken);
        }
        finally
        {
            context.SetAuditFieldsOnSaveEnabled = stampAudit;
            context.ChangeTracker.Clear();
        }
    }

    private static async Task PersistReferenceData(DataContext context, MockDataSet set, ILogger? logger, CancellationToken ct)
    {
        var brands = await ExistingIds(context.Brand.Select(x => x.Id), ct);
        var teams = await ExistingIds(context.Team.Select(x => x.Id), ct);
        var users = await ExistingIds(context.AppUser.Select(x => x.Id), ct);
        var templates = await ExistingIds(context.MessageTemplate.Select(x => x.Id), ct);
        var sequences = await ExistingIds(context.Sequence.Select(x => x.Id), ct);
        var steps = await ExistingIds(context.SequenceStep.Select(x => x.Id), ct);
        var suppressions = await ExistingIds(context.Suppression.Select(x => x.Id), ct);
        var searches = await ExistingIds(context.SavedSearch.Select(x => x.Id), ct);

        context.Brand.AddRange(set.Brands.Where(x => !brands.Contains(x.Id)).Select(x => Stamp(set, x)));
        context.Team.AddRange(set.Teams.Where(x => !teams.Contains(x.Id)).Select(x => Stamp(set, x)));
        context.AppUser.AddRange(set.Users.Where(x => !users.Contains(x.Id)).Select(x => Stamp(set, x)));
        context.MessageTemplate.AddRange(set.Templates.Where(x => !templates.Contains(x.Id)).Select(x => Stamp(set, x)));
        context.Sequence.AddRange(set.Sequences.Where(x => !sequences.Contains(x.Id)).Select(x => Stamp(set, x)));
        context.SequenceStep.AddRange(set.Steps.Where(x => !steps.Contains(x.Id)).Select(x => Stamp(set, x)));
        context.Suppression.AddRange(set.Suppressions.Where(x => !suppressions.Contains(x.Id)).Select(x => Stamp(set, x)));
        context.SavedSearch.AddRange(set.SavedSearches.Where(x => !searches.Contains(x.Id)).Select(x => Stamp(set, x)));

        await context.SaveChangesAsync(ct);
        context.ChangeTracker.Clear();
        logger?.LogInformation("Reference data written: {Users} users, {Teams} teams, {Brands} brands, {Sequences} sequences", set.Users.Count, set.Teams.Count, set.Brands.Count, set.Sequences.Count);
    }

    private static async Task PersistProspects(DataContext context, MockDataSet set, ILogger? logger, CancellationToken ct)
    {
        var existing = await ExistingIds(context.Prospect.Select(x => x.Id), ct);
        var pending = set.Prospects.Where(x => !existing.Contains(x.Prospect.Id)).ToList();
        var written = 0;

        foreach (var chunk in pending.Chunk(ProspectsPerSave))
        {
            foreach (var bundle in chunk)
                AddBundle(context, set, bundle);

            await context.SaveChangesAsync(ct);
            context.ChangeTracker.Clear();

            written += chunk.Length;
            logger?.LogInformation("Prospects written: {Written} of {Total}", written, pending.Count);
        }
    }

    private static void AddBundle(DataContext context, MockDataSet set, ProspectBundle bundle)
    {
        context.Prospect.Add(Stamp(set, bundle.Prospect));
        context.ContactPoint.AddRange(bundle.ContactPoints.Select(x => Stamp(set, x)));
        context.ConsentRecord.AddRange(bundle.Consents.Select(x => Stamp(set, x)));
        context.Suppression.AddRange(bundle.Suppressions.Select(x => Stamp(set, x)));
        context.Enrollment.AddRange(bundle.Enrollments.Select(x => Stamp(set, x)));
        context.Message.AddRange(bundle.Messages.Select(x => Stamp(set, x)));
        context.Activity.AddRange(bundle.Activities.Select(x => Stamp(set, x)));
        context.FollowUpTask.AddRange(bundle.FollowUps.Select(x => Stamp(set, x)));
        if (bundle.Handoff is { } handoff)
            context.Handoff.Add(Stamp(set, handoff));
    }

    private static T Stamp<T>(MockDataSet set, T entity)
        where T : class, IAuditableEntity
    {
        var at = set.CreatedAt.TryGetValue(entity, out var created) ? created : set.UtcNow.AddDays(-ReferenceAgeDays);
        entity.Reset(AuditUser, at, AuditUser, at);
        return entity;
    }

    private static async Task<HashSet<Guid>> ExistingIds(IQueryable<Guid> query, CancellationToken ct)
        => (await query.ToListAsync(ct)).ToHashSet();

    // ------------------------------------------------------------------------------------------------ purge

    /// <summary>
    /// Deletes every row of every table, children first. <b>Destructive and not undoable.</b> On PostgreSQL it uses bulk deletes; on a
    /// non-relational provider (the in-memory one the tests use) it removes the tracked rows instead.
    /// </summary>
    public static async Task Purge(DataContext context, ILogger? logger = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (context.Database.IsRelational())
        {
            await context.Activity.ExecuteDeleteAsync(cancellationToken);
            await context.Message.ExecuteDeleteAsync(cancellationToken);
            await context.ConsentRecord.ExecuteDeleteAsync(cancellationToken);
            await context.FollowUpTask.ExecuteDeleteAsync(cancellationToken);
            await context.Handoff.ExecuteDeleteAsync(cancellationToken);
            await context.Enrollment.ExecuteDeleteAsync(cancellationToken);
            await context.ContactPoint.ExecuteDeleteAsync(cancellationToken);
            await context.Suppression.ExecuteDeleteAsync(cancellationToken);
            await context.SavedSearch.ExecuteDeleteAsync(cancellationToken);
            await context.Prospect.ExecuteDeleteAsync(cancellationToken);
            await context.SequenceStep.ExecuteDeleteAsync(cancellationToken);
            await context.Sequence.ExecuteDeleteAsync(cancellationToken);
            await context.MessageTemplate.ExecuteDeleteAsync(cancellationToken);
            await context.Brand.ExecuteDeleteAsync(cancellationToken);
            await context.AppUser.ExecuteDeleteAsync(cancellationToken);
            await context.Team.ExecuteDeleteAsync(cancellationToken);
        }
        else
        {
            context.Activity.RemoveRange(await context.Activity.ToListAsync(cancellationToken));
            context.Message.RemoveRange(await context.Message.ToListAsync(cancellationToken));
            context.ConsentRecord.RemoveRange(await context.ConsentRecord.ToListAsync(cancellationToken));
            context.FollowUpTask.RemoveRange(await context.FollowUpTask.ToListAsync(cancellationToken));
            context.Handoff.RemoveRange(await context.Handoff.ToListAsync(cancellationToken));
            context.Enrollment.RemoveRange(await context.Enrollment.ToListAsync(cancellationToken));
            context.ContactPoint.RemoveRange(await context.ContactPoint.ToListAsync(cancellationToken));
            context.Suppression.RemoveRange(await context.Suppression.ToListAsync(cancellationToken));
            context.SavedSearch.RemoveRange(await context.SavedSearch.ToListAsync(cancellationToken));
            context.Prospect.RemoveRange(await context.Prospect.ToListAsync(cancellationToken));
            context.SequenceStep.RemoveRange(await context.SequenceStep.ToListAsync(cancellationToken));
            context.Sequence.RemoveRange(await context.Sequence.ToListAsync(cancellationToken));
            context.MessageTemplate.RemoveRange(await context.MessageTemplate.ToListAsync(cancellationToken));
            context.Brand.RemoveRange(await context.Brand.ToListAsync(cancellationToken));
            context.AppUser.RemoveRange(await context.AppUser.ToListAsync(cancellationToken));
            context.Team.RemoveRange(await context.Team.ToListAsync(cancellationToken));
            await context.SaveChangesAsync(cancellationToken);
        }

        context.ChangeTracker.Clear();
        logger?.LogWarning("All rows were deleted from the database before seeding");
    }
}
