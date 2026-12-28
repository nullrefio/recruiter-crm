using Nullref.Common.ModelBases.Exceptions;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Authorization.Services;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Authorization.Utilities;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Sequence.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Sequence.Utilities;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Sequence.Services;

public interface ISequenceService
{
    [QueryMethod]
    Task<PaginatedResponseModel<SequenceListModel>> Get(SequenceListQueryModel query);

    [QueryMethod("Find")]
    Task<SequenceModel> Get(Guid sequenceId);

    [CommandMethod]
    Task<SequenceModel> Create(CreateSequenceModel model);

    [CommandMethod]
    Task<SequenceModel> Update(Guid sequenceId, UpdateSequenceModel model);

    /// <summary>Replaces every step of a sequence that no one is enrolled in and that has never sent a message.</summary>
    [CommandMethod]
    Task<SequenceModel> ReplaceSteps(Guid sequenceId, ReplaceSequenceStepsModel model);
}

/// <summary>
/// Sequences and their steps: a named series of messages, each with a channel, a template, a delay and a
/// local-time send window.
/// </summary>
/// <remarks>
/// <para>
/// <b>Steps are numbered by position</b> (1, 2, 3, with no gaps), written as a whole list, and each is checked against its
/// template: the template must exist, be active and be for the same channel. A text-message step's window must lie inside the
/// hours texting is allowed at all (08:00 to 21:00 local, <see cref="QuietHours"/>), because a step that could never pass the
/// contact check should not be savable.
/// </para>
/// <para>
/// <b>A used sequence is frozen.</b> The steps can be replaced only while no enrolment is running (active or paused) and no
/// message has ever been sent from the sequence (<see cref="SequenceModel.CanEditSteps"/>). Editing the steps under a running
/// enrolment would change what an already-contacted prospect receives next, and messages point at their step as the record of
/// what was sent. To change a used sequence, switch it off and make a new one.
/// </para>
/// <para>
/// <b>Switching off pauses, it does not stop.</b> An inactive sequence is skipped by the dispatcher and its enrolments keep their
/// place. Switching on needs at least one step whose template is active.
/// </para>
/// <para>
/// Sequences are not tied to prospects, so everyone with <see cref="PermissionConstants.ViewSequences"/> sees all of them. Writing needs
/// <see cref="PermissionConstants.ManageSequences"/> and the sequence's owner (or an Admin). Names are unique.
/// </para>
/// </remarks>
[ScopedLifetime]
public class SequenceService : ServiceBase, ISequenceService
{
    private readonly IAccessService _accessService;

    public SequenceService(IServiceConfiguration serviceConfiguration, IAccessService accessService)
        : base(serviceConfiguration)
    {
        _accessService = accessService.ThrowIfArgumentNull();
    }

    public async Task<PaginatedResponseModel<SequenceListModel>> Get(SequenceListQueryModel query)
    {
        query.Validate();

        await _accessService.Require(PermissionConstants.ViewSequences);

        // The counts come in two batches for the page, never a query per row.
        var stepCounts = new Dictionary<Guid, int>();
        var liveCounts = new Dictionary<Guid, int>();

        return await _context.Sequence
            .AsNoTracking()
            .WithSequenceIncludes()
            .WhereAnyMatch(query.OwnerFilter, x => x.OwnerUserId)
            .WhereNotNull(query.IsActive, v => x => x.IsActive == v)
            .WhereContainsCi(query.Search, x => x.Name)
            .Mapper(
                query,
                async (DbEntity.Sequence[] rows) => await LoadCounts(rows, stepCounts, liveCounts),
                x => x.ToListModel(stepCounts.GetValueOrDefault(x.Id), liveCounts.GetValueOrDefault(x.Id)))
            .ApplySort()
            .ToPagedModel();
    }

    public async Task<SequenceModel> Get(Guid sequenceId)
    {
        await _accessService.Require(PermissionConstants.ViewSequences);
        return await Read(sequenceId);
    }

    public async Task<SequenceModel> Create(CreateSequenceModel model)
    {
        model.Validate();

        var caller = await _accessService.Require(PermissionConstants.ManageSequences);

        await _context.Sequence
            .AsNoTracking()
            .AnyAsync(x => x.Name == model.Name)
            .ThrowIfExistsAsync($"A sequence named \"{model.Name}\" already exists.");

        await ThrowIfStepsUnusable(model.Steps);

        var entity = new DbEntity.Sequence
        {
            Name = model.Name,
            Description = model.Description.EmptyIsNull(),
            OwnerUserId = caller.UserId,
            IsActive = true,
        };
        _context.Sequence.Add(entity);
        AddSteps(entity.Id, model.Steps);
        await _context.SaveChangesAsync();

        return await Read(entity.Id);
    }

    public async Task<SequenceModel> Update(Guid sequenceId, UpdateSequenceModel model)
    {
        model.Validate();

        var caller = await _accessService.Require(PermissionConstants.ManageSequences);

        var entity = await _context.Sequence
            .Include(x => x.StepList).ThenInclude(x => x.MessageTemplate)
            .FirstOrDefaultAsync(x => x.Id == sequenceId)
            .ThrowIfNotFoundAsync(nameof(_context.Sequence));
        ThrowIfNotOwnerOrAdmin(caller, entity);

        await _context.Sequence
            .AsNoTracking()
            .AnyAsync(x => x.Name == model.Name && x.Id != sequenceId)
            .ThrowIfExistsAsync($"A sequence named \"{model.Name}\" already exists.");

        if (model.IsActive && !entity.IsActive)
        {
            if (entity.StepList.Count == 0)
                throw ModelErrorCollection.ThrowError("A sequence with no steps cannot be switched on.");

            var inactive = entity.StepList.Where(x => x.MessageTemplate is { IsActive: false }).OrderBy(x => x.StepNumber).FirstOrDefault();
            if (inactive is not null)
                throw ModelErrorCollection.ThrowError(
                    $"Step {inactive.StepNumber} uses the template \"{inactive.MessageTemplate.Name}\", which is switched off.");
        }

        entity.Name = model.Name;
        entity.Description = model.Description.EmptyIsNull();
        entity.IsActive = model.IsActive;
        await _context.SaveChangesAsync();

        return await Read(sequenceId);
    }

    public async Task<SequenceModel> ReplaceSteps(Guid sequenceId, ReplaceSequenceStepsModel model)
    {
        model.Validate();

        var caller = await _accessService.Require(PermissionConstants.ManageSequences);

        var entity = await _context.Sequence
            .Include(x => x.StepList)
            .FirstOrDefaultAsync(x => x.Id == sequenceId)
            .ThrowIfNotFoundAsync(nameof(_context.Sequence));
        ThrowIfNotOwnerOrAdmin(caller, entity);

        var (live, sent) = await Usage(sequenceId);
        if (live > 0)
            throw ModelErrorCollection.ThrowError(
                $"{live} prospect(s) are enrolled in this sequence, so its steps cannot be changed. Switch it off and make a new sequence.");
        if (sent)
            throw ModelErrorCollection.ThrowError("Messages have already been sent from this sequence, so its steps cannot be changed. Switch it off and make a new sequence.");

        await ThrowIfStepsUnusable(model.Steps);

        // Steps are updated in place by number, and only the extras are removed or added, so a number is never deleted and
        // re-inserted in the same save (the unique index on sequence and step number would object).
        var existing = entity.StepList.ToDictionary(x => x.StepNumber);
        for (var i = 0; i < model.Steps.Count; i++)
        {
            var number = i + 1;
            if (existing.TryGetValue(number, out var step))
                model.Steps[i].ApplyTo(step);
            else
                AddStep(entity.Id, number, model.Steps[i]);
        }

        foreach (var extra in entity.StepList.Where(x => x.StepNumber > model.Steps.Count).ToList())
            _context.SequenceStep.Remove(extra);

        await _context.SaveChangesAsync();

        return await Read(sequenceId);
    }

    private void AddSteps(Guid sequenceId, List<WriteSequenceStepModel> steps)
    {
        for (var i = 0; i < steps.Count; i++)
            AddStep(sequenceId, i + 1, steps[i]);
    }

    private void AddStep(Guid sequenceId, int number, WriteSequenceStepModel model)
    {
        var step = new DbEntity.SequenceStep { SequenceId = sequenceId, StepNumber = number };
        model.ApplyTo(step);
        _context.SequenceStep.Add(step);
    }

    private async Task<SequenceModel> Read(Guid sequenceId)
    {
        var entity = await _context.Sequence
            .AsNoTracking()
            .WithSequenceStepIncludes()
            .FirstOrDefaultAsync(x => x.Id == sequenceId)
            .ThrowIfNotFoundAsync(nameof(_context.Sequence));

        var (live, sent) = await Usage(sequenceId);
        return entity.ToModel(live, canEditSteps: live == 0 && !sent);
    }

    /// <summary>How many enrolments are still running, and whether the sequence has ever sent a message.</summary>
    private async Task<(int Live, bool Sent)> Usage(Guid sequenceId)
    {
        var live = await _context.Enrollment
            .AsNoTracking()
            .CountAsync(x => x.SequenceId == sequenceId
                && (x.Status == EnrollmentStatusConstants.Active || x.Status == EnrollmentStatusConstants.Paused));

        var sent = await _context.Message
            .AsNoTracking()
            .AnyAsync(x => x.Enrollment != null && x.Enrollment.SequenceId == sequenceId);

        return (live, sent);
    }

    /// <summary>Each step's template must exist, be active and be for the step's channel. Messages name the step number.</summary>
    private async Task ThrowIfStepsUnusable(List<WriteSequenceStepModel> steps)
    {
        var ids = steps.Select(x => x.MessageTemplateId).Distinct().ToList();
        var templates = (await _context.MessageTemplate
                .AsNoTracking()
                .Where(x => ids.Contains(x.Id))
                .ToListAsync())
            .ToDictionary(x => x.Id);

        for (var i = 0; i < steps.Count; i++)
        {
            var step = steps[i];
            var number = i + 1;

            if (!templates.TryGetValue(step.MessageTemplateId, out var template))
                throw ModelErrorCollection.ThrowError($"Step {number}: that template does not exist.");

            if (!template.IsActive)
                throw ModelErrorCollection.ThrowError($"Step {number}: the template \"{template.Name}\" is switched off.");

            if (template.Channel != step.Channel)
                throw ModelErrorCollection.ThrowError($"Step {number}: the template \"{template.Name}\" is for a different channel than the step.");
        }
    }

    private static void ThrowIfNotOwnerOrAdmin(CallerSeat caller, DbEntity.Sequence sequence)
    {
        if (caller.Role != UserRoleConstants.Admin && sequence.OwnerUserId != caller.UserId)
            throw new ForbiddenException();
    }

    private async Task LoadCounts(DbEntity.Sequence[] rows, Dictionary<Guid, int> stepCounts, Dictionary<Guid, int> liveCounts)
    {
        var ids = rows.Select(x => x.Id).ToList();
        if (ids.Count == 0) return;

        var steps = await _context.SequenceStep
            .AsNoTracking()
            .Where(x => ids.Contains(x.SequenceId))
            .GroupBy(x => x.SequenceId)
            .Select(g => new { SequenceId = g.Key, Count = g.Count() })
            .ToListAsync();
        foreach (var row in steps)
            stepCounts[row.SequenceId] = row.Count;

        var live = await _context.Enrollment
            .AsNoTracking()
            .Where(x => ids.Contains(x.SequenceId)
                && (x.Status == EnrollmentStatusConstants.Active || x.Status == EnrollmentStatusConstants.Paused))
            .GroupBy(x => x.SequenceId)
            .Select(g => new { SequenceId = g.Key, Count = g.Count() })
            .ToListAsync();
        foreach (var row in live)
            liveCounts[row.SequenceId] = row.Count;
    }
}
