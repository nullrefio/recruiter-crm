using System.ComponentModel;
using NodaTime;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Enrollment.Models;

/// <summary>A prospect's place in a sequence.</summary>
[ReadOnly(true)]
public class EnrollmentModel : AbstractValidatableModel, IModel
{
    [Required, Sortable(AppendLast = true, MappedField = nameof(DbEntity.Enrollment.Id))]
    public Guid EnrollmentId { get; internal set; }

    [Required]
    public Guid ProspectId { get; internal set; }

    [Required]
    [MaxLength(ModelMaxLengthValues.PersonName)]
    public string ProspectName { get; internal set; } = string.Empty;

    [Required]
    public Guid SequenceId { get; internal set; }

    [Required]
    [MaxLength(DbEntity.Sequence.MaxLengthValues.Name)]
    public string SequenceName { get; internal set; } = string.Empty;

    [Required, EnumDataType(typeof(EnrollmentStatusConstants)), Sortable]
    public EnrollmentStatusConstants Status { get; internal set; }

    /// <summary>The last step sent or skipped; 0 before the first.</summary>
    [Required]
    public int CurrentStepNumber { get; internal set; }

    [Required]
    public int StepCount { get; internal set; }

    /// <summary>When the dispatcher will next consider this enrolment (UTC); null once it has ended.</summary>
    [LocalDateTimeRange]
    public LocalDateTime? NextSendTimestamp { get; internal set; }

    [Required, LocalDateTimeRange]
    [Sortable(IsDefault = true, IsDefaultAsc = false, MappedField = nameof(DbEntity.Enrollment.EnrolledTimestamp))]
    public LocalDateTime EnrolledTimestamp { get; internal set; }

    /// <summary>Null when the enrolment was automatic.</summary>
    public Guid? EnrolledByUserId { get; internal set; }

    [LocalDateTimeRange]
    public LocalDateTime? CompletedTimestamp { get; internal set; }

    [MaxLength(DbEntity.Enrollment.MaxLengthValues.StoppedReason)]
    public string? StoppedReason { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"{ProspectName}: {SequenceName}";
}
