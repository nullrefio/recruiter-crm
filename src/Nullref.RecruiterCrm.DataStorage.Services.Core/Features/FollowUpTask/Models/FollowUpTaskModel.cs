using System.ComponentModel;
using NodaTime;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.FollowUpTask.Models;

/// <summary>A recruiter's to-do against a prospect.</summary>
[ReadOnly(true)]
public class FollowUpTaskModel : AbstractValidatableModel, IModel
{
    /// <summary>The longest person name: first and last (100 each) and a space.</summary>
    public const int MaxNameLength = 201;

    [Required, Sortable(AppendLast = true, MappedField = nameof(DbEntity.FollowUpTask.Id))]
    public Guid FollowUpTaskId { get; internal set; }

    [Required]
    public Guid ProspectId { get; internal set; }

    [Required]
    [MaxLength(MaxNameLength)]
    public string ProspectName { get; internal set; } = string.Empty;

    [Required]
    public Guid AssignedUserId { get; internal set; }

    [Required]
    [MaxLength(MaxNameLength)]
    public string AssignedUserName { get; internal set; } = string.Empty;

    [Required, Sortable]
    [MaxLength(DbEntity.FollowUpTask.MaxLengthValues.Title)]
    public string Title { get; internal set; } = string.Empty;

    [MaxLength(ModelMaxLengthValues.UnboundedText)]
    public string? Notes { get; internal set; }

    [Required]
    public bool IsDone { get; internal set; }

    /// <summary>When it is due (UTC). "Due today" and "overdue" are worked out against this in the caller's time zone, never stored.</summary>
    [Required, LocalDateTimeRange]
    [Sortable(IsDefault = true, MappedField = nameof(DbEntity.FollowUpTask.DueTimestamp))]
    public LocalDateTime DueTimestamp { get; internal set; }

    [LocalDateTimeRange]
    public LocalDateTime? CompletedTimestamp { get; internal set; }

    public Guid? CompletedByUserId { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => Title;
}
