namespace Nullref.RecruiterCrm.DataStorage.Entity;

/// <summary>
/// One outbound or inbound message with its provider id, delivery status and error. With the log-only sender the "provider" is the outbox and nothing leaves the system.
/// </summary>
public class Message : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int FromAddress = 254;
        public const int ToAddress = 254;
        public const int Subject = 300;
        public const int ProviderName = 50;
        public const int ProviderMessageId = 200;
        public const int ErrorCode = 50;
        public const int ErrorMessage = 1000;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed]
    public Guid ProspectId { get; set; }

    /// <summary>
    /// Null when an inbound message came from a number or address not on file.
    /// </summary>
    [Indexed]
    public Guid? ContactPointId { get; set; }

    [Indexed]
    public Guid? EnrollmentId { get; set; }

    [Indexed]
    public Guid? SequenceStepId { get; set; }

    [Required]
    [EnumConstraint(typeof(ChannelConstants))]
    public ChannelConstants Channel { get; set; } = ChannelConstants.Unknown;

    [Required]
    [EnumConstraint(typeof(DirectionConstants))]
    public DirectionConstants Direction { get; set; } = DirectionConstants.Unknown;

    [Required]
    [Indexed]
    [EnumConstraint(typeof(MessageStatusConstants))]
    public MessageStatusConstants Status { get; set; } = MessageStatusConstants.Unknown;

    /// <summary>
    /// Normalised sender address or number.
    /// </summary>
    [Required]
    [MaxLength(MaxLengthValues.FromAddress)]
    public string FromAddress { get; set; } = string.Empty;

    /// <summary>
    /// Normalised recipient address or number.
    /// </summary>
    [Required]
    [MaxLength(MaxLengthValues.ToAddress)]
    public string ToAddress { get; set; } = string.Empty;

    [MaxLength(MaxLengthValues.Subject)]
    public string? Subject { get; set; }

    [Required]
    [MaxLengthUnbounded]
    public string Body { get; set; } = string.Empty;

    /// <summary>
    /// Which sender handled it, such as "LogOnly".
    /// </summary>
    [MaxLength(MaxLengthValues.ProviderName)]
    public string? ProviderName { get; set; }

    /// <summary>
    /// The provider's id, the key a delivery webhook looks the message up by.
    /// </summary>
    [MaxLength(MaxLengthValues.ProviderMessageId)]
    public string? ProviderMessageId { get; set; }

    [MaxLength(MaxLengthValues.ErrorCode)]
    public string? ErrorCode { get; set; }

    [MaxLength(MaxLengthValues.ErrorMessage)]
    public string? ErrorMessage { get; set; }

    public DateTime? SentTimestamp { get; set; }

    public DateTime? DeliveredTimestamp { get; set; }

    public DateTime? ReceivedTimestamp { get; set; }

    // Navigation properties
    public virtual Prospect Prospect { get; set; }
    public virtual ContactPoint? ContactPoint { get; set; }
    public virtual Enrollment? Enrollment { get; set; }
    public virtual SequenceStep? SequenceStep { get; set; }
    public virtual ICollection<Activity> ActivityList { get; set; } = [];
}
