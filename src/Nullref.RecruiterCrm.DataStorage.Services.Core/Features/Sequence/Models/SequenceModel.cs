using System.ComponentModel;
using NodaTime;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Sequence.Models;

/// <summary>A sequence with its steps. A strict superset of <see cref="SequenceListModel"/>.</summary>
[ReadOnly(true)]
public class SequenceModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid SequenceId { get; internal set; }

    [Required]
    [MaxLength(DbEntity.Sequence.MaxLengthValues.Name)]
    public string Name { get; internal set; } = string.Empty;

    [MaxLength(DbEntity.Sequence.MaxLengthValues.Description)]
    public string? Description { get; internal set; }

    [Required]
    public Guid OwnerUserId { get; internal set; }

    [Required]
    [MaxLength(ModelMaxLengthValues.PersonName)]
    public string OwnerName { get; internal set; } = string.Empty;

    [Required]
    public bool IsActive { get; internal set; }

    [Required]
    public int StepCount { get; internal set; }

    [Required]
    public int LiveEnrollmentCount { get; internal set; }

    [Required, LocalDateTimeRange]
    public LocalDateTime CreatedTimestamp { get; internal set; }

    /// <summary>In step order.</summary>
    public List<SequenceStepModel> Steps { get; internal set; } = [];

    /// <summary>
    /// True while the steps can still be replaced: no enrolment is running and no message has been sent from it. Otherwise
    /// deactivate the sequence and make a new one.
    /// </summary>
    [Required]
    public bool CanEditSteps { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => Name;
}
