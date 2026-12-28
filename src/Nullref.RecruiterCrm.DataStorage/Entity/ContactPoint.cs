namespace Nullref.RecruiterCrm.DataStorage.Entity;

/// <summary>
/// An email address or phone number of a prospect. <see cref="Value"/> is stored normalised (lower-case trimmed email, E.164 phone) so it can be matched against a suppression or an inbound message exactly.
/// </summary>
public class ContactPoint : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int Value = 254;
        public const int EnteredValue = 254;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed]
    public Guid ProspectId { get; set; }

    [Required]
    [Indexed(name: "ContactPointTypeValue", columnIndex: 0)]
    [EnumConstraint(typeof(ContactPointTypeConstants))]
    public ContactPointTypeConstants Type { get; set; } = ContactPointTypeConstants.Unknown;

    /// <summary>
    /// Personal or practice. An NPPES practice line is <see cref="ContactPointKindConstants.Practice"/> and is never texted (decision D6).
    /// </summary>
    [Required]
    [EnumConstraint(typeof(ContactPointKindConstants))]
    public ContactPointKindConstants Kind { get; set; } = ContactPointKindConstants.Unknown;

    /// <summary>
    /// The normalised value. Matching, suppression checks and de-duplication all use this column.
    /// </summary>
    [Required]
    [MaxLength(MaxLengthValues.Value)]
    [Indexed(name: "ContactPointTypeValue", columnIndex: 1)]
    public string Value { get; set; } = string.Empty;

    /// <summary>
    /// The value as the recruiter or prospect typed it, for display only.
    /// </summary>
    [MaxLength(MaxLengthValues.EnteredValue)]
    public string? EnteredValue { get; set; }

    [Required]
    [EnumConstraint(typeof(ContactPointSourceConstants))]
    public ContactPointSourceConstants Source { get; set; } = ContactPointSourceConstants.Unknown;

    [Required]
    public bool IsVerified { get; set; }

    public DateTime? VerifiedTimestamp { get; set; }

    [Required]
    public bool IsPrimary { get; set; }

    /// <summary>
    /// False once the point is known bad (hard bounce, wrong number). Distinct from a suppression, which is about permission.
    /// </summary>
    [Required]
    public bool IsActive { get; set; } = true;

    // Navigation properties
    public virtual Prospect Prospect { get; set; }
    public virtual ICollection<ConsentRecord> ConsentRecordList { get; set; } = [];
    public virtual ICollection<Message> MessageList { get; set; } = [];
}
