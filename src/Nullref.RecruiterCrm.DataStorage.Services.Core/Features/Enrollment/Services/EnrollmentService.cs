using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Authorization.Services;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Authorization.Utilities;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Enrollment.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Enrollment.Utilities;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Enrollment.Services;

public interface IEnrollmentService
{
    [QueryMethod]
    Task<PaginatedResponseModel<EnrollmentModel>> Get(EnrollmentListQueryModel query);

    [QueryMethod("Find")]
    Task<EnrollmentModel> Get(Guid enrollmentId);

    /// <summary>Enrols prospects in a sequence. A prospect that cannot be enrolled is reported and the others still are.</summary>
    [CommandMethod]
    Task<ListItemsModel<EnrollmentResultModel>> Enroll(Guid sequenceId, EnrollProspectsModel model);

    [CommandMethod]
    Task<EnrollmentModel> Pause(Guid enrollmentId);

    [CommandMethod]
    Task<EnrollmentModel> Resume(Guid enrollmentId);

    /// <summary>Takes a prospect out of a sequence. Messages already sent stay on the record.</summary>
    [CommandMethod]
    Task<EnrollmentModel> Remove(Guid enrollmentId);
}

/// <summary>
/// Putting prospects into sequences, and pausing and removing them. Sending is the dispatcher's job
/// (<c>ISequenceDispatchService</c>, step 9); this service only moves enrolments between states.
/// </summary>
/// <remarks>
/// <para>
/// <b>Who can be enrolled.</b> A prospect the caller may see, in stage New, Contacted, Engaged or Interested; not Do not contact,
/// Not interested or Handed off. The sequence must be switched on and have steps. A prospect already running in the same sequence
/// (active or paused) is refused; one whose earlier enrolment ended may be enrolled again. Enrolment does not check consent: the
/// contact gate is asked when a step is about to be sent, and a step that fails it is recorded as skipped, so consent obtained
/// later still helps the steps that come after.
/// </para>
/// <para>
/// <b>Timing.</b> The first step becomes due <c>DelayHours</c> after enrolment; the dispatcher then also waits for the step's
/// send window in the recipient's time zone.
/// </para>
/// <para>
/// <b>Removing is recorded as Completed with a reason</b> ("Removed by ..."): the status list has no value for it and adding one
/// would change a stored enum and its database constraint. Anywhere that means "ran all steps" must read the stopped reason
/// too. Pause keeps the enrolment's place; Resume makes an overdue step due now.
/// </para>
/// <para>
/// All of it is scoped to the prospects the caller may see (a prospect outside the scope is a 404 and, in an enrol call,
/// "Prospect not found") and needs <see cref="PermissionConstants.EnrollProspects"/> to change anything.
/// </para>
/// </remarks>
[ScopedLifetime]
public class EnrollmentService : ServiceBase, IEnrollmentService
{
    private readonly IAccessService _accessService;

    public EnrollmentService(IServiceConfiguration serviceConfiguration, IAccessService accessService)
        : base(serviceConfiguration)
    {
        _accessService = accessService.ThrowIfArgumentNull();
    }

    public async Task<PaginatedResponseModel<EnrollmentModel>> Get(EnrollmentListQueryModel query)
    {
        query.Validate();

        var caller = await _accessService.Require(PermissionConstants.ViewSequences);

        var stepCounts = new Dictionary<Guid, int>();

        return await Visible(caller)
            .AsNoTracking()
            .WithEnrollmentIncludes()
            .WhereNotNull(query.SequenceId, v => x => x.SequenceId == v)
            .WhereNotNull(query.ProspectId, v => x => x.ProspectId == v)
            .WhereAnyMatch(query.StatusFilter, x => x.Status)
            .Mapper(
                query,
                async (DbEntity.Enrollment[] rows) => await LoadStepCounts(rows.Select(x => x.SequenceId), stepCounts),
                x => x.ToModel(stepCounts.GetValueOrDefault(x.SequenceId)))
            .ApplySort()
            .ToPagedModel();
    }

    public async Task<EnrollmentModel> Get(Guid enrollmentId)
    {
        var caller = await _accessService.Require(PermissionConstants.ViewSequences);
        return await Read(caller, enrollmentId);
    }

    public async Task<ListItemsModel<EnrollmentResultModel>> Enroll(Guid sequenceId, EnrollProspectsModel model)
    {
        model.Validate();

        var caller = await _accessService.Require(PermissionConstants.EnrollProspects);

        var sequence = await _context.Sequence
            .AsNoTracking()
            .Include(x => x.StepList)
            .FirstOrDefaultAsync(x => x.Id == sequenceId)
            .ThrowIfNotFoundAsync(nameof(_context.Sequence));

        if (!sequence.IsActive)
            throw ModelErrorCollection.ThrowError($"The sequence \"{sequence.Name}\" is switched off.");

        var firstStep = sequence.StepList.OrderBy(x => x.StepNumber).FirstOrDefault()
            ?? throw ModelErrorCollection.ThrowError($"The sequence \"{sequence.Name}\" has no steps.");

        var ids = model.ProspectIds.Distinct().ToList();

        var stages = (await _accessService.VisibleProspects(caller)
                .AsNoTracking()
                .Where(x => ids.Contains(x.Id))
                .Select(x => new { x.Id, x.Stage })
                .ToListAsync())
            .ToDictionary(x => x.Id, x => x.Stage);

        var alreadyRunning = (await _context.Enrollment
                .AsNoTracking()
                .Where(x => x.SequenceId == sequenceId
                    && ids.Contains(x.ProspectId)
                    && (x.Status == EnrollmentStatusConstants.Active || x.Status == EnrollmentStatusConstants.Paused))
                .Select(x => x.ProspectId)
                .ToListAsync())
            .ToHashSet();

        var now = _dateService.CurrentDate;
        var results = new List<EnrollmentResultModel>();

        foreach (var prospectId in ids)
        {
            if (!stages.TryGetValue(prospectId, out var stage))
            {
                results.Add(Refused(prospectId, "Prospect not found."));
            }
            else if (stage is ProspectStageConstants.DoNotContact or ProspectStageConstants.NotInterested or ProspectStageConstants.HandedOff)
            {
                results.Add(Refused(prospectId, $"A prospect in the stage \"{StageName(stage)}\" cannot be enrolled."));
            }
            else if (alreadyRunning.Contains(prospectId))
            {
                results.Add(Refused(prospectId, "Already enrolled in this sequence."));
            }
            else
            {
                var enrollment = new DbEntity.Enrollment
                {
                    ProspectId = prospectId,
                    SequenceId = sequenceId,
                    Status = EnrollmentStatusConstants.Active,
                    CurrentStepNumber = 0,
                    NextSendTimestamp = now.AddHours(firstStep.DelayHours),
                    EnrolledTimestamp = now,
                    EnrolledByUserId = caller.UserId,
                };
                _context.Enrollment.Add(enrollment);
                results.Add(new EnrollmentResultModel
                {
                    ProspectId = prospectId,
                    Enrolled = true,
                    EnrollmentId = enrollment.Id,
                    Message = "Enrolled.",
                });
            }
        }

        await _context.SaveChangesAsync();

        return results.ToListModel();
    }

    public async Task<EnrollmentModel> Pause(Guid enrollmentId)
    {
        var caller = await _accessService.Require(PermissionConstants.EnrollProspects);
        var entity = await Load(caller, enrollmentId);

        if (entity.Status == EnrollmentStatusConstants.Paused)
            return await Read(caller, enrollmentId);

        if (entity.Status != EnrollmentStatusConstants.Active)
            throw ModelErrorCollection.ThrowError("Only a running enrolment can be paused.");

        entity.Status = EnrollmentStatusConstants.Paused;
        await _context.SaveChangesAsync();

        return await Read(caller, enrollmentId);
    }

    public async Task<EnrollmentModel> Resume(Guid enrollmentId)
    {
        var caller = await _accessService.Require(PermissionConstants.EnrollProspects);
        var entity = await Load(caller, enrollmentId);

        if (entity.Status == EnrollmentStatusConstants.Active)
            return await Read(caller, enrollmentId);

        if (entity.Status != EnrollmentStatusConstants.Paused)
            throw ModelErrorCollection.ThrowError("Only a paused enrolment can be resumed.");

        entity.Status = EnrollmentStatusConstants.Active;

        // A pause by the dispatcher (too many failures, an interrupted send) left its reason here; resuming means it is dealt with.
        entity.StoppedReason = null;

        // A step that fell due while it was paused is sent when the window next allows, not on a stale clock.
        var now = _dateService.CurrentDate;
        if (entity.NextSendTimestamp is null || entity.NextSendTimestamp < now)
            entity.NextSendTimestamp = now;

        await _context.SaveChangesAsync();

        return await Read(caller, enrollmentId);
    }

    public async Task<EnrollmentModel> Remove(Guid enrollmentId)
    {
        var caller = await _accessService.Require(PermissionConstants.EnrollProspects);
        var entity = await Load(caller, enrollmentId);

        if (!entity.IsLive())
            throw ModelErrorCollection.ThrowError("This enrolment has already ended.");

        var user = await _context.AppUser
            .AsNoTracking()
            .Where(x => x.Id == caller.UserId)
            .Select(x => new { x.FirstName, x.LastName })
            .FirstOrDefaultAsync();
        var name = user is null ? "a recruiter" : $"{user.FirstName} {user.LastName}".Trim();

        entity.Status = EnrollmentStatusConstants.Completed;
        entity.NextSendTimestamp = null;
        entity.CompletedTimestamp = _dateService.CurrentDate;
        entity.StoppedReason = $"Removed by {name}";
        await _context.SaveChangesAsync();

        return await Read(caller, enrollmentId);
    }

    /// <summary>Every enrolment of a prospect the caller may see. Reads and writes both start here.</summary>
    private IQueryable<DbEntity.Enrollment> Visible(CallerSeat caller)
    {
        var visibleProspectIds = _accessService.VisibleProspects(caller).Select(p => p.Id);
        return _context.Enrollment.Where(x => visibleProspectIds.Contains(x.ProspectId));
    }

    private async Task<DbEntity.Enrollment> Load(CallerSeat caller, Guid enrollmentId)
        => await Visible(caller)
            .FirstOrDefaultAsync(x => x.Id == enrollmentId)
            .ThrowIfNotFoundAsync(nameof(_context.Enrollment));

    private async Task<EnrollmentModel> Read(CallerSeat caller, Guid enrollmentId)
    {
        var entity = await Visible(caller)
            .AsNoTracking()
            .WithEnrollmentIncludes()
            .FirstOrDefaultAsync(x => x.Id == enrollmentId)
            .ThrowIfNotFoundAsync(nameof(_context.Enrollment));

        var stepCounts = new Dictionary<Guid, int>();
        await LoadStepCounts([entity.SequenceId], stepCounts);

        return entity.ToModel(stepCounts.GetValueOrDefault(entity.SequenceId));
    }

    private async Task LoadStepCounts(IEnumerable<Guid> sequenceIds, Dictionary<Guid, int> stepCounts)
    {
        var ids = sequenceIds.Distinct().ToList();
        if (ids.Count == 0) return;

        var counts = await _context.SequenceStep
            .AsNoTracking()
            .Where(x => ids.Contains(x.SequenceId))
            .GroupBy(x => x.SequenceId)
            .Select(g => new { SequenceId = g.Key, Count = g.Count() })
            .ToListAsync();

        foreach (var row in counts)
            stepCounts[row.SequenceId] = row.Count;
    }

    private static EnrollmentResultModel Refused(Guid prospectId, string message)
        => new() { ProspectId = prospectId, Enrolled = false, Message = message };

    private static string StageName(ProspectStageConstants stage)
        => stage switch
        {
            ProspectStageConstants.DoNotContact => "Do not contact",
            ProspectStageConstants.NotInterested => "Not interested",
            ProspectStageConstants.HandedOff => "Handed off",
            _ => stage.ToString(),
        };
}
