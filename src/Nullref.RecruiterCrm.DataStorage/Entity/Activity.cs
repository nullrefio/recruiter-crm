namespace Nullref.RecruiterCrm.DataStorage.Entity;

/// <summary>
/// Every call, email, text, note and meeting against a <see cref="Prospect"/>, inbound or outbound. Append-only fact: never updated after the fact except to correct a note. A message the system sends also writes an activity.
/// </summary>
public class Activity : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int Subject = 300;
        public const int Outcome = 100;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed(name: "ActivityProspectId", columnIndex: 0)]
    [Indexed(name: "ActivityProspectIdOccurredTimestamp", columnIndex: 0)]
    public Guid ProspectId { get; set; }

    [Required]
    [EnumConstraint(typeof(ActivityTypeConstants))]
    public ActivityTypeConstants Type { get; set; } = ActivityTypeConstants.Unknown;

    /// <summary>
    /// <see cref="DirectionConstants.Unknown"/> for a note or meeting, which has no direction.
    /// </summary>
    [Required]
    [EnumConstraint(typeof(DirectionConstants))]
    public DirectionConstants Direction { get; set; } = DirectionConstants.Unknown;

    [MaxLength(MaxLengthValues.Subject)]
    public string? Subject { get; set; }

    [MaxLengthUnbounded]
    public string? Body { get; set; }

    /// <summary>
    /// Free-text result such as "Left voicemail".
    /// </summary>
    [MaxLength(MaxLengthValues.Outcome)]
    public string? Outcome { get; set; }

    public int? DurationSeconds { get; set; }

    /// <summary>
    /// When it happened (UTC). The timeline orders by this, not by CreatedTimestamp, so a call logged afterwards sorts where it belongs.
    /// </summary>
    [Required]
    [Indexed(name: "ActivityProspectIdOccurredTimestamp", columnIndex: 1)]
    public DateTime OccurredTimestamp { get; set; }

    /// <summary>
    /// The user who logged it. Null for system-written activities. A bare id (no foreign key).
    /// </summary>
    [Indexed]
    public Guid? LoggedByUserId { get; set; }

    /// <summary>
    /// The <see cref="Message"/> this activity records, when it came from the messaging pipeline.
    /// </summary>
    [Indexed]
    public Guid? MessageId { get; set; }

    // Navigation properties
    public virtual Prospect Prospect { get; set; }
    public virtual Message? Message { get; set; }
}
