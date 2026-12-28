using Nullref.Common.ModelBases.Exceptions;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Authorization.Services;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Authorization.Utilities;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.FollowUpTask.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.FollowUpTask.Utilities;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.FollowUpTask.Services;

public interface IFollowUpTaskService
{
    [QueryMethod]
    Task<PaginatedResponseModel<FollowUpTaskModel>> Get(FollowUpTaskListQueryModel query);

    [QueryMethod("Find")]
    Task<FollowUpTaskModel> Get(Guid followUpTaskId);

    /// <summary>The caller's own open, due-today and overdue counts, for the "today" page.</summary>
    [QueryMethod]
    Task<FollowUpSummaryModel> GetSummary();

    [CommandMethod]
    Task<FollowUpTaskModel> Create(Guid prospectId, CreateFollowUpTaskModel model);

    [CommandMethod]
    Task<FollowUpTaskModel> Update(Guid followUpTaskId, UpdateFollowUpTaskModel model);

    [CommandMethod]
    Task<FollowUpTaskModel> Complete(Guid followUpTaskId);

    [CommandMethod]
    Task<FollowUpTaskModel> Reopen(Guid followUpTaskId);
}

/// <summary>
/// A recruiter's to-do list against prospects: due today, overdue, done.
/// </summary>
/// <remarks>
/// <para>
/// <b>Scope is the prospect's.</b> A task is visible to whoever can see its prospect (<c>IAccessService.VisibleProspects</c>);
/// there is no second rule about assignees, so a team lead sees the team's tasks and a recruiter sees tasks on their own
/// prospects. A task on a prospect the caller cannot see is a 404. The list defaults to the caller's own assignments.
/// </para>
/// <para>
/// <b>"Today" is the caller's day.</b> Due today is from the start of today to the start of tomorrow in the caller's own
/// time zone (<c>app_user.time_zone_id</c>), and overdue is anything open that was due before today began. The two never
/// overlap, so a task due at 09:00 is "due today" all day and becomes "overdue" tomorrow.
/// </para>
/// <para>
/// <b>Giving a task to someone else</b> follows the prospect rules (<c>ProspectService.ResolveOwner</c>, duplicated here
/// on purpose until a third call site exists): it needs the team or all view permission, the assignee must be active and not
/// a viewer, and a team lead may only assign within their own team. Creating, editing, completing and reopening need
/// <see cref="PermissionConstants.ManageFollowUps"/>; reading needs only visibility.
/// </para>
/// <para>
/// A follow-up the system creates (a reply stops a sequence) is written directly with no caller.
/// </para>
/// </remarks>
[ScopedLifetime]
public class FollowUpTaskService : ServiceBase, IFollowUpTaskService
{
    private readonly IAccessService _accessService;

    public FollowUpTaskService(IServiceConfiguration serviceConfiguration, IAccessService accessService)
        : base(serviceConfiguration)
    {
        _accessService = accessService.ThrowIfArgumentNull();
    }

    public async Task<PaginatedResponseModel<FollowUpTaskModel>> Get(FollowUpTaskListQueryModel query)
    {
        query.Validate();

        var caller = await _accessService.GetCaller();
        var (startOfToday, startOfTomorrow) = LocalDay.BoundsUtc(caller.TimeZoneId, _dateService.CurrentDate);

        Guid? assignee = query.AssignedUserId ?? (query.ProspectId is null ? caller.UserId : (Guid?)null);

        return await Visible(caller)
            .AsNoTracking()
            .WithFollowUpTaskIncludes()
            .ApplyView(query.View, startOfToday, startOfTomorrow)
            .WhereNotNull(query.ProspectId, v => x => x.ProspectId == v)
            .WhereNotNull(assignee, v => x => x.AssignedUserId == v)
            .Mapper(query, x => x.ToModel())
            .ApplySort()
            .ToPagedModel();
    }

    public async Task<FollowUpTaskModel> Get(Guid followUpTaskId)
    {
        var caller = await _accessService.GetCaller();
        return await Read(caller, followUpTaskId);
    }

    public async Task<FollowUpSummaryModel> GetSummary()
    {
        var caller = await _accessService.GetCaller();
        var (startOfToday, startOfTomorrow) = LocalDay.BoundsUtc(caller.TimeZoneId, _dateService.CurrentDate);

        var open = Visible(caller)
            .AsNoTracking()
            .Where(x => x.AssignedUserId == caller.UserId && !x.IsDone);

        return new FollowUpSummaryModel
        {
            Open = await open.CountAsync(),
            DueToday = await open.CountAsync(x => x.DueTimestamp >= startOfToday && x.DueTimestamp < startOfTomorrow),
            Overdue = await open.CountAsync(x => x.DueTimestamp < startOfToday),
        };
    }

    public async Task<FollowUpTaskModel> Create(Guid prospectId, CreateFollowUpTaskModel model)
    {
        model.Validate();

        var caller = await _accessService.Require(PermissionConstants.ManageFollowUps);
        var prospect = await _accessService.ReadProspect(caller, prospectId);

        var assigneeId = await ResolveAssignee(caller, model.AssignedUserId);

        var entity = new DbEntity.FollowUpTask
        {
            ProspectId = prospect.Id,
            AssignedUserId = assigneeId,
        };
        model.ApplyTo(entity);
        _context.FollowUpTask.Add(entity);
        await _context.SaveChangesAsync();

        return await Read(caller, entity.Id);
    }

    public async Task<FollowUpTaskModel> Update(Guid followUpTaskId, UpdateFollowUpTaskModel model)
    {
        model.Validate();

        var caller = await _accessService.Require(PermissionConstants.ManageFollowUps);
        var entity = await Load(caller, followUpTaskId);

        if (entity.IsDone)
            throw ModelErrorCollection.ThrowError("This follow-up is done. Reopen it to change it.");

        if (model.AssignedUserId is { } requested && requested != entity.AssignedUserId)
            entity.AssignedUserId = await ResolveAssignee(caller, requested);

        model.ApplyTo(entity);
        await _context.SaveChangesAsync();

        return await Read(caller, followUpTaskId);
    }

    public async Task<FollowUpTaskModel> Complete(Guid followUpTaskId)
    {
        var caller = await _accessService.Require(PermissionConstants.ManageFollowUps);
        var entity = await Load(caller, followUpTaskId);

        if (entity.IsDone)
            return await Read(caller, followUpTaskId);

        entity.IsDone = true;
        entity.CompletedTimestamp = _dateService.CurrentDate;
        entity.CompletedByUserId = caller.UserId;
        await _context.SaveChangesAsync();

        return await Read(caller, followUpTaskId);
    }

    public async Task<FollowUpTaskModel> Reopen(Guid followUpTaskId)
    {
        var caller = await _accessService.Require(PermissionConstants.ManageFollowUps);
        var entity = await Load(caller, followUpTaskId);

        if (!entity.IsDone)
            return await Read(caller, followUpTaskId);

        entity.IsDone = false;
        entity.CompletedTimestamp = null;
        entity.CompletedByUserId = null;
        await _context.SaveChangesAsync();

        return await Read(caller, followUpTaskId);
    }

    /// <summary>Every follow-up on a prospect the caller may see. Reads and writes both start here.</summary>
    private IQueryable<DbEntity.FollowUpTask> Visible(CallerSeat caller)
    {
        var visibleProspectIds = _accessService.VisibleProspects(caller).Select(p => p.Id);
        return _context.FollowUpTask.Where(x => visibleProspectIds.Contains(x.ProspectId));
    }

    private async Task<DbEntity.FollowUpTask> Load(CallerSeat caller, Guid followUpTaskId)
        => await Visible(caller)
            .FirstOrDefaultAsync(x => x.Id == followUpTaskId)
            .ThrowIfNotFoundAsync(nameof(_context.FollowUpTask));

    private async Task<FollowUpTaskModel> Read(CallerSeat caller, Guid followUpTaskId)
    {
        var entity = await Visible(caller)
            .AsNoTracking()
            .WithFollowUpTaskIncludes()
            .FirstOrDefaultAsync(x => x.Id == followUpTaskId)
            .ThrowIfNotFoundAsync(nameof(_context.FollowUpTask));

        return entity.ToModel();
    }

    /// <summary>
    /// The user a task goes to. The caller themself always works; anyone else needs the team or all view permission, and a
    /// team lead is limited to their own team.
    /// </summary>
    private async Task<Guid> ResolveAssignee(CallerSeat caller, Guid? assignedUserId)
    {
        if (assignedUserId is null || assignedUserId == caller.UserId)
            return caller.UserId;

        var canAssign = caller.Has(PermissionConstants.ViewTeamProspects) || caller.Has(PermissionConstants.ViewAllProspects);
        if (!canAssign)
            throw new ForbiddenException();

        var target = await _context.AppUser
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == assignedUserId)
            .ThrowIfNotFoundAsync(nameof(_context.AppUser));

        if (!target.IsActive || target.Role is UserRoleConstants.Viewer or UserRoleConstants.Unknown)
            throw ModelErrorCollection.ThrowError("That user cannot be given follow-ups.");

        if (!caller.Has(PermissionConstants.ViewAllProspects) && (caller.TeamId is null || target.TeamId != caller.TeamId))
            throw ModelErrorCollection.ThrowError("Follow-ups can only be given to someone on your team.");

        return target.Id;
    }
}

internal static class FollowUpTaskQueryExtensions
{
    /// <summary>Narrows to the requested slice. Today's bounds are UTC instants worked out in the caller's time zone.</summary>
    internal static IQueryable<DbEntity.FollowUpTask> ApplyView(
        this IQueryable<DbEntity.FollowUpTask> source,
        FollowUpTaskViewConstants view,
        DateTime startOfToday,
        DateTime startOfTomorrow)
        => view switch
        {
            FollowUpTaskViewConstants.DueToday => source.Where(x => !x.IsDone && x.DueTimestamp >= startOfToday && x.DueTimestamp < startOfTomorrow),
            FollowUpTaskViewConstants.Overdue => source.Where(x => !x.IsDone && x.DueTimestamp < startOfToday),
            FollowUpTaskViewConstants.Done => source.Where(x => x.IsDone),
            FollowUpTaskViewConstants.All => source,
            _ => source.Where(x => !x.IsDone),
        };
}
