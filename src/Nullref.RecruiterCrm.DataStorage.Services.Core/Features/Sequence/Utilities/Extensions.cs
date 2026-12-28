using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Sequence.Models;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Sequence.Utilities;

public static class Extensions
{
    /// <summary>The include list for a sequence list row: the owner, for the name.</summary>
    public static IQueryable<DbEntity.Sequence> WithSequenceIncludes(this IQueryable<DbEntity.Sequence> query)
        => query.Include(x => x.OwnerUser);

    /// <summary>The include list for one sequence with its steps and their templates.</summary>
    public static IQueryable<DbEntity.Sequence> WithSequenceStepIncludes(this IQueryable<DbEntity.Sequence> query)
        => query.Include(x => x.OwnerUser).Include(x => x.StepList).ThenInclude(x => x.MessageTemplate);

    public static string OwnerName(this DbEntity.Sequence item)
        => item.OwnerUser is { } owner ? $"{owner.FirstName} {owner.LastName}".Trim() : string.Empty;

    public static SequenceListModel ToListModel(this DbEntity.Sequence item, int stepCount, int liveEnrollmentCount)
        => new()
        {
            SequenceId = item.Id,
            Name = item.Name,
            Description = item.Description,
            OwnerUserId = item.OwnerUserId,
            OwnerName = item.OwnerName(),
            IsActive = item.IsActive,
            StepCount = stepCount,
            LiveEnrollmentCount = liveEnrollmentCount,
            CreatedTimestamp = item.CreatedTimestamp.ToLocalDateTime(),
        };

    public static SequenceModel ToModel(this DbEntity.Sequence item, int liveEnrollmentCount, bool canEditSteps)
        => new()
        {
            SequenceId = item.Id,
            Name = item.Name,
            Description = item.Description,
            OwnerUserId = item.OwnerUserId,
            OwnerName = item.OwnerName(),
            IsActive = item.IsActive,
            StepCount = item.StepList.Count,
            LiveEnrollmentCount = liveEnrollmentCount,
            CreatedTimestamp = item.CreatedTimestamp.ToLocalDateTime(),
            Steps = item.StepList.OrderBy(x => x.StepNumber).Select(x => x.ToModel()).ToList(),
            CanEditSteps = canEditSteps,
        };

    public static SequenceStepModel ToModel(this DbEntity.SequenceStep item)
        => new()
        {
            SequenceStepId = item.Id,
            StepNumber = item.StepNumber,
            Channel = item.Channel,
            MessageTemplateId = item.MessageTemplateId,
            MessageTemplateName = item.MessageTemplate?.Name ?? string.Empty,
            DelayHours = item.DelayHours,
            SendWindowStartHour = item.SendWindowStartHour,
            SendWindowEndHour = item.SendWindowEndHour,
        };

    /// <summary>Copies the typed fields of a step onto the entity. The sequence and step number are set by the service.</summary>
    public static void ApplyTo(this WriteSequenceStepModel model, DbEntity.SequenceStep item)
    {
        item.Channel = model.Channel;
        item.MessageTemplateId = model.MessageTemplateId;
        item.DelayHours = model.DelayHours;
        item.SendWindowStartHour = model.SendWindowStartHour;
        item.SendWindowEndHour = model.SendWindowEndHour;
    }
}
