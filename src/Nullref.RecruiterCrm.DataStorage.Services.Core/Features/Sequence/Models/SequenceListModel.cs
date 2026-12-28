using System.ComponentModel;
using NodaTime;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Sequence.Models;

/// <summary>A row of the sequence list.</summary>
[ReadOnly(true)]
public class SequenceListModel : AbstractValidatableModel, IModel
{
    [Required, Sortable(AppendLast = true, MappedField = nameof(DbEntity.Sequence.Id))]
    public Guid SequenceId { get; internal set; }

    [Required, Sortable(IsDefault = true)]
    [MaxLength(DbEntity.Sequence.MaxLengthValues.Name)]
    public string Name { get; internal set; } = string.Empty;

    [MaxLength(DbEntity.Sequence.MaxLengthValues.Description)]
    public string? Description { get; internal set; }

    [Required]
    public Guid OwnerUserId { get; internal set; }

    [Required]
    [MaxLength(ModelMaxLengthValues.PersonName)]
    public string OwnerName { get; internal set; } = string.Empty;

    [Required, Sortable]
    public bool IsActive { get; internal set; }

    [Required]
    public int StepCount { get; internal set; }

    /// <summary>Enrolments that are still running: active or paused.</summary>
    [Required]
    public int LiveEnrollmentCount { get; internal set; }

    [Required, LocalDateTimeRange]
    [Sortable(MappedField = nameof(DbEntity.Sequence.CreatedTimestamp))]
    public LocalDateTime CreatedTimestamp { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => Name;
}
