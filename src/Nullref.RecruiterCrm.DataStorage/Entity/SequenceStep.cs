namespace Nullref.RecruiterCrm.DataStorage.Entity;

/// <summary>
/// One step of a <see cref="Sequence"/>: which channel and template, how long after the previous step (or the enrolment, for step 1), and the local-time window in which it may be sent.
/// </summary>
public class SequenceStep : AuditableEntityBase
{
    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed]
    public Guid SequenceId { get; set; }

    /// <summary>
    /// 1-based position in the sequence.
    /// </summary>
    [Required]
    public int StepNumber { get; set; }

    [Required]
    [EnumConstraint(typeof(ChannelConstants))]
    public ChannelConstants Channel { get; set; } = ChannelConstants.Unknown;

    [Required]
    [Indexed]
    public Guid MessageTemplateId { get; set; }

    /// <summary>
    /// Hours after the previous step was sent (after enrolment, for step 1).
    /// </summary>
    [Required]
    public int DelayHours { get; set; }

    /// <summary>
    /// First local hour (0-23, the recipient's time zone) in which the step may be sent.
    /// </summary>
    [Required]
    public int SendWindowStartHour { get; set; } = 9;

    /// <summary>
    /// Hour (0-24, the recipient's time zone) at which the window closes.
    /// </summary>
    [Required]
    public int SendWindowEndHour { get; set; } = 17;

    // Navigation properties
    public virtual Sequence Sequence { get; set; }
    public virtual MessageTemplate MessageTemplate { get; set; }
    public virtual ICollection<Message> MessageList { get; set; } = [];
}
