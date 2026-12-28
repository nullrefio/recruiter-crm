using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Activity.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Activity.Utilities;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Authorization.Services;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Activity.Services;

public interface IActivityService
{
    /// <summary>A prospect's timeline, newest first.</summary>
    [QueryMethod]
    Task<PaginatedResponseModel<ActivityModel>> Get(Guid prospectId, ActivityListQueryModel query);

    /// <summary>Logs a call, note or meeting.</summary>
    [CommandMethod]
    Task<ActivityModel> Log(Guid prospectId, LogActivityModel model);

    /// <summary>Corrects the text of a note. Only a note a person logged can be corrected; calls, meetings and message activities cannot.</summary>
    [CommandMethod]
    Task<ActivityModel> CorrectNote(Guid prospectId, Guid activityId, CorrectNoteModel model);
}

/// <summary>
/// The contact log: every call, email, text, note and meeting against a prospect.
/// </summary>
/// <remarks>
/// <para>
/// <b>An append-only fact.</b> Nothing is deleted. The one edit is the text of a note a person logged
/// (<see cref="CorrectNote"/>), because that is the only entry whose content is a person's own words and could be mistyped;
/// a call or meeting is what happened, and an email or text is a copy of what was sent.
/// </para>
/// <para>
/// <b>People log calls, notes and meetings; the system logs emails and texts.</b> <see cref="Log"/> refuses an email or
/// text type so the timeline cannot show a message that never went through the contact check. The messaging pipeline writes
/// those with <c>ToActivity</c> in the same save as the message.
/// </para>
/// <para>
/// Reading needs only visibility of the prospect (a viewer can read); writing needs <see cref="PermissionConstants.LogActivity"/>.
/// Logging a call does not change the prospect's stage; moving a prospect from New to Contacted stays a recruiter's decision.
/// </para>
/// </remarks>
[ScopedLifetime]
public class ActivityService : ServiceBase, IActivityService
{
    /// <summary>Clock skew allowed when someone says a call "just happened".</summary>
    public const int MaxFutureMinutes = 5;

    private readonly IAccessService _accessService;

    public ActivityService(IServiceConfiguration serviceConfiguration, IAccessService accessService)
        : base(serviceConfiguration)
    {
        _accessService = accessService.ThrowIfArgumentNull();
    }

    public async Task<PaginatedResponseModel<ActivityModel>> Get(Guid prospectId, ActivityListQueryModel query)
    {
        query.Validate();

        var caller = await _accessService.GetCaller();
        await _accessService.ReadProspect(caller, prospectId);

        // The logged-by column is a bare id, so the names for the page come in one batch before mapping.
        var names = new Dictionary<Guid, string>();

        return await _context.Activity
            .AsNoTracking()
            .Where(x => x.ProspectId == prospectId)
            .WhereAnyMatch(query.TypeFilter, x => x.Type)
            .Mapper(query, async (DbEntity.Activity[] rows) => await LoadNames(rows, names), x => x.ToModel(NameOf(names, x.LoggedByUserId)))
            .ApplySort()
            .ToPagedModel();
    }

    public async Task<ActivityModel> Log(Guid prospectId, LogActivityModel model)
    {
        model.Validate();

        var caller = await _accessService.Require(PermissionConstants.LogActivity);
        await _accessService.ReadProspect(caller, prospectId);

        var now = _dateService.CurrentDate;
        var occurred = model.OccurredTimestamp?.ToDateTime() ?? now;
        if (occurred > now.AddMinutes(MaxFutureMinutes))
            throw ModelErrorCollection.ThrowError("An activity cannot be logged in the future.");

        var entity = new DbEntity.Activity
        {
            ProspectId = prospectId,
            Type = model.Type,
            Direction = model.Direction,
            Subject = model.Subject.EmptyIsNull(),
            Body = model.Body.EmptyIsNull(),
            Outcome = model.Outcome.EmptyIsNull(),
            DurationSeconds = model.DurationSeconds,
            OccurredTimestamp = occurred,
            LoggedByUserId = caller.UserId,
        };
        _context.Activity.Add(entity);
        await _context.SaveChangesAsync();

        return entity.ToModel(await NameOfUser(caller.UserId));
    }

    public async Task<ActivityModel> CorrectNote(Guid prospectId, Guid activityId, CorrectNoteModel model)
    {
        model.Validate();

        var caller = await _accessService.Require(PermissionConstants.LogActivity);
        await _accessService.ReadProspect(caller, prospectId);

        var entity = await _context.Activity
            .FirstOrDefaultAsync(x => x.Id == activityId && x.ProspectId == prospectId)
            .ThrowIfNotFoundAsync(nameof(_context.Activity));

        if (entity.Type != ActivityTypeConstants.Note || entity.LoggedByUserId is null || entity.MessageId is not null)
            throw ModelErrorCollection.ThrowError("Only a note that a person logged can be corrected.");

        entity.Subject = model.Subject.EmptyIsNull();
        entity.Body = model.Body;
        await _context.SaveChangesAsync();

        return entity.ToModel(await NameOfUser(entity.LoggedByUserId.Value));
    }

    private async Task LoadNames(DbEntity.Activity[] rows, Dictionary<Guid, string> names)
    {
        var ids = rows.Where(x => x.LoggedByUserId is not null).Select(x => x.LoggedByUserId!.Value).Distinct().ToList();
        if (ids.Count == 0) return;

        var users = await _context.AppUser
            .AsNoTracking()
            .Where(x => ids.Contains(x.Id))
            .Select(x => new { x.Id, x.FirstName, x.LastName })
            .ToListAsync();

        foreach (var user in users)
            names[user.Id] = $"{user.FirstName} {user.LastName}".Trim();
    }

    private static string? NameOf(Dictionary<Guid, string> names, Guid? userId)
        => userId is { } id && names.TryGetValue(id, out var name) ? name : null;

    private async Task<string?> NameOfUser(Guid userId)
    {
        var user = await _context.AppUser
            .AsNoTracking()
            .Where(x => x.Id == userId)
            .Select(x => new { x.FirstName, x.LastName })
            .FirstOrDefaultAsync();

        return user is null ? null : $"{user.FirstName} {user.LastName}".Trim();
    }
}
