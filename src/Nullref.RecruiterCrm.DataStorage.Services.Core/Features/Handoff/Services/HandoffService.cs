using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Authorization.Services;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Handoff.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Handoff.Utilities;
using Nullref.RecruiterCrm.Integrations.Hirehub.Utilities;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Handoff.Services;

public interface IHandoffService
{
    /// <summary>The prospect's hand-off, or a 404 when it has none (or the prospect is outside the caller's scope).</summary>
    [QueryMethod]
    Task<HandoffModel> Get(Guid prospectId);

    /// <summary>
    /// Hands the prospect to HireHub: moves it to the HandedOff stage, ends its running sequences and queues the push. Sends nothing
    /// to the prospect and does not wait for HireHub. Repeating it on a prospect already handed off changes nothing.
    /// </summary>
    [CommandMethod]
    Task<HandoffModel> HandOff(Guid prospectId);

    /// <summary>Queues a failed hand-off again (resets the attempt count). A hand-off that is not Failed is returned as it is.</summary>
    [CommandMethod]
    Task<HandoffModel> Retry(Guid prospectId);
}

/// <summary>
/// The hand-off of an interested prospect to HireHub (decision D10).
/// </summary>
/// <remarks>
/// <para>
/// <b>Who:</b> a seat with <c>HandOffProspects</c>, on a prospect it can see and edit (<c>IAccessService.LoadProspect</c>, so a recruiter
/// cannot hand off another recruiter's prospect: it is a 404, not a 403, and nothing says the prospect exists).
/// </para>
/// <para>
/// <b>Refused, with a plain message:</b> a prospect in the Do not contact stage; a prospect with no active <b>personal</b> email
/// address (HireHub's candidate requires an email, and an address is never invented; a practice address is a desk's, not the person's).
/// </para>
/// <para>
/// <b>In one save:</b> stage to HandedOff (and its timestamp), every Active or Paused enrolment ended (Completed, reason "Handed off to
/// HireHub", so no further step is sent: the contact gate has no HandedOff rule), a <c>handoff</c> row in Queued, and a Note activity.
/// <b>No message of any kind is sent</b> by this method or by the sync that follows: HireHub's own system contacts the candidate.
/// </para>
/// <para>
/// <b>The push itself is not here.</b> <c>IHirehubHandoffSyncService</c> (run by <c>HandoffSyncJob</c>) reads the Queued rows, so a
/// HireHub outage never fails a hand-off and a restart loses nothing. Consent is not copied to HireHub and the hand-off does not
/// withdraw or alter it.
/// </para>
/// </remarks>
[ScopedLifetime]
public class HandoffService : ServiceBase, IHandoffService
{
    private readonly IAccessService _accessService;

    public HandoffService(IServiceConfiguration serviceConfiguration, IAccessService accessService)
        : base(serviceConfiguration)
    {
        _accessService = accessService.ThrowIfArgumentNull();
    }

    public async Task<HandoffModel> Get(Guid prospectId)
    {
        var caller = await _accessService.GetCaller();
        await _accessService.ReadProspect(caller, prospectId);

        var handoff = await Latest(prospectId).ThrowIfNotFoundAsync(nameof(_context.Handoff));
        return handoff.ToModel();
    }

    public async Task<HandoffModel> HandOff(Guid prospectId)
    {
        var caller = await _accessService.Require(PermissionConstants.HandOffProspects);
        var prospect = await _accessService.LoadProspect(caller, prospectId);

        var existing = await Latest(prospectId);
        if (prospect.Stage == ProspectStageConstants.HandedOff && existing is not null)
            return existing.ToModel();

        if (prospect.Stage == ProspectStageConstants.DoNotContact)
            throw ModelErrorCollection.ThrowError(HandoffExtensions.DoNotContactMessage);

        var points = await _context.ContactPoint.Where(x => x.ProspectId == prospectId).ToListAsync();
        if (points.HandoffEmail() is null)
            throw ModelErrorCollection.ThrowError(HandoffExtensions.NoEmailMessage);

        var now = _dateService.CurrentDate;

        prospect.Stage = ProspectStageConstants.HandedOff;
        prospect.StageChangedTimestamp = now;

        var running = await _context.Enrollment
            .Where(x => x.ProspectId == prospectId
                        && (x.Status == EnrollmentStatusConstants.Active || x.Status == EnrollmentStatusConstants.Paused))
            .ToListAsync();
        foreach (var enrollment in running)
        {
            enrollment.Status = EnrollmentStatusConstants.Completed;
            enrollment.NextSendTimestamp = null;
            enrollment.CompletedTimestamp = now;
            enrollment.StoppedReason = HandoffExtensions.StoppedReason;
        }

        // A prospect that is not HandedOff but has an old row (the stage was moved away by an admin path) is queued again on its row.
        var handoff = existing ?? new DbEntity.Handoff { ProspectId = prospectId };
        handoff.HandedOffByUserId = caller.UserId;
        handoff.HandedOffTimestamp = now;
        handoff.SyncStatus = HandoffSyncStatusConstants.Queued;
        handoff.SyncAttemptCount = 0;
        handoff.LastSyncAttemptTimestamp = null;
        handoff.LastError = null;
        if (existing is null) _context.Handoff.Add(handoff);

        _context.Activity.Add(new DbEntity.Activity
        {
            ProspectId = prospectId,
            Type = ActivityTypeConstants.Note,
            Direction = DirectionConstants.Unknown,
            Subject = "Handed off to HireHub",
            Body = "The prospect was handed off to HireHub as a candidate. Running sequences were ended.",
            Outcome = "Handed off",
            OccurredTimestamp = now,
            LoggedByUserId = caller.UserId,
        });

        await _context.SaveChangesAsync();
        return handoff.ToModel();
    }

    public async Task<HandoffModel> Retry(Guid prospectId)
    {
        var caller = await _accessService.Require(PermissionConstants.HandOffProspects);
        await _accessService.LoadProspect(caller, prospectId);

        var handoff = await Latest(prospectId).ThrowIfNotFoundAsync(nameof(_context.Handoff));
        if (handoff.SyncStatus != HandoffSyncStatusConstants.Failed)
            return handoff.ToModel();

        handoff.SyncStatus = HandoffSyncStatusConstants.Queued;
        handoff.SyncAttemptCount = 0;
        handoff.LastSyncAttemptTimestamp = null;
        await _context.SaveChangesAsync();

        return handoff.ToModel();
    }

    private Task<DbEntity.Handoff?> Latest(Guid prospectId)
        => _context.Handoff
            .Where(x => x.ProspectId == prospectId)
            .OrderByDescending(x => x.HandedOffTimestamp)
            .FirstOrDefaultAsync();
}
