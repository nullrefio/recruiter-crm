namespace Nullref.RecruiterCrm.DataStorage.Entity;

/// <summary>
/// A prospect in a <see cref="Sequence"/>. <see cref="CurrentStepNumber"/> is the last step sent (0 before the first); <see cref="NextSendTimestamp"/> is when the dispatcher should next consider it.
/// </summary>
public class Enrollment : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int StoppedReason = 200;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed]
    public Guid ProspectId { get; set; }

    [Required]
    [Indexed]
    public Guid SequenceId { get; set; }

    [Required]
    [Indexed(name: "EnrollmentStatusNextSendTimestamp", columnIndex: 0)]
    [EnumConstraint(typeof(EnrollmentStatusConstants))]
    public EnrollmentStatusConstants Status { get; set; } = EnrollmentStatusConstants.Unknown;

    [Required]
    public int CurrentStepNumber { get; set; }

    /// <summary>
    /// Null once the enrolment is no longer Active. The dispatcher selects Active rows with this at or before now.
    /// </summary>
    [Indexed(name: "EnrollmentStatusNextSendTimestamp", columnIndex: 1)]
    public DateTime? NextSendTimestamp { get; set; }

    [Required]
    public DateTime EnrolledTimestamp { get; set; }

    /// <summary>
    /// A bare id (no foreign key); null when enrolment was automatic.
    /// </summary>
    public Guid? EnrolledByUserId { get; set; }

    public DateTime? CompletedTimestamp { get; set; }

    [MaxLength(MaxLengthValues.StoppedReason)]
    public string? StoppedReason { get; set; }

    // Navigation properties
    public virtual Prospect Prospect { get; set; }
    public virtual Sequence Sequence { get; set; }
    public virtual ICollection<Message> MessageList { get; set; } = [];
}
