using System.ComponentModel;
using NodaTime;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Activity.Models;

/// <summary>One line of a prospect's contact history: a call, email, text, note or meeting.</summary>
[ReadOnly(true)]
public class ActivityModel : AbstractValidatableModel, IModel
{
    /// <summary>The longest <see cref="LoggedByName"/>: a first and last name (100 each) and a space.</summary>
    public const int MaxLoggedByNameLength = 201;

    [Required, Sortable(AppendLast = true, MappedField = nameof(DbEntity.Activity.Id))]
    public Guid ActivityId { get; internal set; }

    [Required]
    public Guid ProspectId { get; internal set; }

    [Required, EnumDataType(typeof(ActivityTypeConstants)), Sortable]
    public ActivityTypeConstants Type { get; internal set; }

    /// <summary>Not applicable (<see cref="DirectionConstants.Unknown"/>) for a note or a meeting.</summary>
    [Required, EnumDataType(typeof(DirectionConstants))]
    public DirectionConstants Direction { get; internal set; }

    [MaxLength(DbEntity.Activity.MaxLengthValues.Subject)]
    public string? Subject { get; internal set; }

    [MaxLength(ModelMaxLengthValues.UnboundedText)]
    public string? Body { get; internal set; }

    [MaxLength(DbEntity.Activity.MaxLengthValues.Outcome)]
    public string? Outcome { get; internal set; }

    public int? DurationSeconds { get; internal set; }

    /// <summary>When it happened (UTC). The timeline sorts by this, newest first.</summary>
    [Required, LocalDateTimeRange]
    [Sortable(IsDefault = true, IsDefaultAsc = false, MappedField = nameof(DbEntity.Activity.OccurredTimestamp))]
    public LocalDateTime OccurredTimestamp { get; internal set; }

    /// <summary>Null when the system wrote it (a message sent or received).</summary>
    public Guid? LoggedByUserId { get; internal set; }

    [MaxLength(MaxLoggedByNameLength)]
    public string? LoggedByName { get; internal set; }

    /// <summary>The message this activity records, when it came from the messaging pipeline.</summary>
    public Guid? MessageId { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"{Type} {Direction}";
}
