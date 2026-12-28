using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.FollowUpTask.Models;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.FollowUpTask.Utilities;

public static class Extensions
{
    /// <summary>The one include list for a follow-up read: the prospect and the assignee, for the names.</summary>
    public static IQueryable<DbEntity.FollowUpTask> WithFollowUpTaskIncludes(this IQueryable<DbEntity.FollowUpTask> query)
        => query.Include(x => x.Prospect).Include(x => x.AssignedUser);

    public static FollowUpTaskModel ToModel(this DbEntity.FollowUpTask item)
        => new()
        {
            FollowUpTaskId = item.Id,
            ProspectId = item.ProspectId,
            ProspectName = item.Prospect is { } p ? $"{p.FirstName} {p.LastName}".Trim() : string.Empty,
            AssignedUserId = item.AssignedUserId,
            AssignedUserName = item.AssignedUser is { } u ? $"{u.FirstName} {u.LastName}".Trim() : string.Empty,
            Title = item.Title,
            Notes = item.Notes,
            IsDone = item.IsDone,
            DueTimestamp = item.DueTimestamp.ToLocalDateTime(),
            CompletedTimestamp = item.CompletedTimestamp?.ToLocalDateTime(),
            CompletedByUserId = item.CompletedByUserId,
        };

    /// <summary>Copies the typed fields onto a follow-up. The assignee is resolved by the service and set separately.</summary>
    public static void ApplyTo(this WriteFollowUpTaskModelBase model, DbEntity.FollowUpTask item)
    {
        item.Title = model.Title;
        item.Notes = model.Notes.EmptyIsNull();
        item.DueTimestamp = model.DueTimestamp.ToDateTime();
    }
}
