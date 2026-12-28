using NodaTime;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.FollowUpTask.Models;

/// <summary>The fields a follow-up's creator and editor share.</summary>
public abstract class WriteFollowUpTaskModelBase : AbstractValidatableModel, IModel
{
    [Required, AutoTrim]
    [MaxLength(DbEntity.FollowUpTask.MaxLengthValues.Title)]
    public string Title { get; set; } = string.Empty;

    [AutoTrim]
    [MaxLength(ModelMaxLengthValues.UnboundedText)]
    public string? Notes { get; set; }

    /// <summary>When it is due (UTC).</summary>
    [Required, LocalDateTimeRange]
    public LocalDateTime DueTimestamp { get; set; }

    /// <summary>
    /// Who does it. Null means the caller when creating and no change when updating. Giving a task to someone else needs the
    /// team or all view permission.
    /// </summary>
    public Guid? AssignedUserId { get; set; }
}
