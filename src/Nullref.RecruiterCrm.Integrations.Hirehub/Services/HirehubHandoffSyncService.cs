namespace Nullref.RecruiterCrm.Integrations.Hirehub.Services;

public interface IHirehubHandoffSyncService
{
    /// <summary>
    /// Pushes every hand-off that is waiting (Queued, or Failed and due a retry) to HireHub in batches and records the outcome on each
    /// hand-off row. Never throws for a HireHub problem. Does nothing, and leaves every row as it was, while the integration is off.
    /// </summary>
    Task<HirehubSyncResult> SyncQueued(DateTime now);
}

/// <summary>
/// The queue worker's logic. The queue is the <c>handoff</c> table: <c>HandoffService.HandOff</c> in Services.Core
/// inserts a Queued row in the same save that moves the prospect to HandedOff, and this reads those rows. A database row survives a
/// restart where an in-memory queue would not.
/// </summary>
/// <remarks>
/// <para><b>Row outcomes.</b> Created, Updated and Unchanged all mean HireHub holds the candidate: Synced, with HireHub's id, error cleared.
/// Unchanged is what a repeat push gets (same <c>SourceUpdatedAt</c>), so pushing twice is safe. Failed: status Failed, attempt count up,
/// reason stored (HireHub's code and message, or a fixed sentence; never an exception's text). Skipped (integration off): the row is not
/// touched. A <b>fatal</b> failure (bad token, rate limit) records the reason but does not count an attempt, and stops the run, so a bad
/// token cannot use up the attempts of every waiting hand-off.</para>
/// <para><b>A prospect that lost its personal email</b> since the hand-off is not sent: that row fails with a clear reason, and counts an attempt.</para>
/// <para>Written for one API instance, like the dispatcher: two instances could push the same row (harmless, HireHub ignores the repeat).</para>
/// </remarks>
[ScopedLifetime]
public sealed class HirehubHandoffSyncService : LoggerContainer, IHirehubHandoffSyncService
{
    public const string NoEmailMessage = "The prospect has no active personal email address, so it cannot be sent to HireHub.";

    private readonly DataContext _context;
    private readonly HirehubSettings _settings;
    private readonly IHirehubGateway _gateway;

    public HirehubHandoffSyncService(ILoggerFactory loggerFactory, DataContext context, HirehubSettings settings, IHirehubGateway gateway)
        : base(loggerFactory)
    {
        _context = context.ThrowIfArgumentNull();
        _settings = settings.ThrowIfArgumentNull();
        _gateway = gateway.ThrowIfArgumentNull();
    }

    public async Task<HirehubSyncResult> SyncQueued(DateTime now)
    {
        var result = new HirehubSyncResult();
        if (!_settings.IsConfigured)
        {
            result.Abort("The HireHub integration is disabled or not configured.");
            return result;
        }

        var maxAttempts = _settings.EffectiveMaxAttempts;
        var retryBefore = now.AddMinutes(-_settings.EffectiveRetryDelayMinutes);

        var ids = await _context.Handoff
            .AsNoTracking()
            .Where(x => x.SyncStatus == HandoffSyncStatusConstants.Queued
                        || (x.SyncStatus == HandoffSyncStatusConstants.Failed
                            && x.SyncAttemptCount < maxAttempts
                            && (x.LastSyncAttemptTimestamp == null || x.LastSyncAttemptTimestamp <= retryBefore)))
            .OrderBy(x => x.HandedOffTimestamp)
            .Select(x => x.Id)
            .ToListAsync();
        result.Planned = ids.Count;

        foreach (var chunk in ids.Chunk(_settings.EffectiveBatchSize))
        {
            var handoffs = await _context.Handoff
                .Where(x => chunk.Contains(x.Id))
                .Include(x => x.Prospect).ThenInclude(x => x.ContactPointList)
                .OrderBy(x => x.HandedOffTimestamp)
                .ToListAsync();

            var toSend = new List<HirehubCandidate>();
            foreach (var handoff in handoffs)
            {
                var candidate = handoff.Prospect.ToHirehubCandidate(handoff.Id);
                if (candidate is null)
                {
                    Apply(handoff, HirehubPushResult.Failed(handoff.Id, HirehubExternalId.For(handoff.ProspectId), NoEmailMessage, "no_email"), now);
                    result.Add(HirehubPushResult.Failed(handoff.Id, HirehubExternalId.For(handoff.ProspectId), NoEmailMessage, "no_email"));
                }
                else
                {
                    toSend.Add(candidate);
                }
            }

            var fatal = false;
            if (toSend.Count > 0)
            {
                var byId = handoffs.ToDictionary(x => x.Id);
                var answers = await _gateway.PushCandidates(toSend);
                foreach (var answer in answers)
                {
                    result.Add(answer);
                    if (byId.TryGetValue(answer.EntityId, out var handoff)) Apply(handoff, answer, now);
                    fatal |= answer.IsFatal;
                }
            }

            // One save per batch: the rows of a batch are recorded together or, if the save fails, retried together next run.
            await _context.SaveChangesAsync();

            if (fatal)
            {
                result.Abort("HireHub refused the request in a way that will fail every hand-off; the run stopped.");
                break;
            }
        }

        return result;
    }

    private static void Apply(DbEntity.Handoff handoff, HirehubPushResult answer, DateTime now)
    {
        switch (answer.Outcome)
        {
            case HirehubPushOutcome.Skipped:
                return;

            case HirehubPushOutcome.Failed:
                handoff.SyncStatus = HandoffSyncStatusConstants.Failed;
                handoff.LastSyncAttemptTimestamp = now;
                if (!answer.IsFatal) handoff.SyncAttemptCount++;
                handoff.LastError = HirehubText.Clip(answer.Message, DbEntity.Handoff.MaxLengthValues.LastError) ?? "The hand-off failed.";
                return;

            default:
                handoff.SyncStatus = HandoffSyncStatusConstants.Synced;
                handoff.LastSyncAttemptTimestamp = now;
                handoff.SyncAttemptCount++;
                handoff.SyncedTimestamp = now;
                handoff.LastError = null;
                if (answer.HirehubId is { } id) handoff.HirehubCandidateId = HirehubText.Clip(id.ToString("D"), DbEntity.Handoff.MaxLengthValues.HirehubCandidateId);
                return;
        }
    }
}
