namespace Nullref.RecruiterCrm.DataStorage.Entity;

/// <summary>
/// Permission to contact one <see cref="ContactPoint"/> on one <see cref="ChannelConstants"/> (decision D4). A grant and its later withdrawal are the same row: <see cref="WithdrawnTimestamp"/> is stamped, nothing is deleted, so "who agreed to what wording, and when" survives. No SMS is sent without a Granted, un-withdrawn row.
/// </summary>
public class ConsentRecord : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int EvidenceReference = 500;
        public const int WithdrawnReason = 200;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed]
    public Guid ProspectId { get; set; }

    [Required]
    [Indexed(name: "ConsentRecordContactPointId", columnIndex: 0)]
    [Indexed(name: "ConsentRecordContactPointIdChannel", columnIndex: 0)]
    public Guid ContactPointId { get; set; }

    [Required]
    [Indexed(name: "ConsentRecordContactPointIdChannel", columnIndex: 1)]
    [EnumConstraint(typeof(ChannelConstants))]
    public ChannelConstants Channel { get; set; } = ChannelConstants.Unknown;

    [Required]
    [EnumConstraint(typeof(ConsentStatusConstants))]
    public ConsentStatusConstants Status { get; set; } = ConsentStatusConstants.Unknown;

    /// <summary>
    /// How the consent was obtained.
    /// </summary>
    [Required]
    [EnumConstraint(typeof(ConsentMethodConstants))]
    public ConsentMethodConstants Method { get; set; } = ConsentMethodConstants.Unknown;

    /// <summary>
    /// The exact consent wording the prospect saw or was read. Required evidence; legal review of the wording has not happened (see messaging.md).
    /// </summary>
    [Required]
    [MaxLengthUnbounded]
    public string WordingShown { get; set; } = string.Empty;

    /// <summary>
    /// Pointer to evidence: a form submission id, a recording id, the inbound message id of a START reply.
    /// </summary>
    [MaxLength(MaxLengthValues.EvidenceReference)]
    public string? EvidenceReference { get; set; }

    /// <summary>
    /// When the consent event happened (UTC).
    /// </summary>
    [Required]
    public DateTime ConsentTimestamp { get; set; }

    public DateTime? WithdrawnTimestamp { get; set; }

    [MaxLength(MaxLengthValues.WithdrawnReason)]
    public string? WithdrawnReason { get; set; }

    /// <summary>
    /// The recruiter who recorded it. A bare id (no foreign key).
    /// </summary>
    public Guid? CapturedByUserId { get; set; }

    // Navigation properties
    public virtual Prospect Prospect { get; set; }
    public virtual ContactPoint ContactPoint { get; set; }
}
