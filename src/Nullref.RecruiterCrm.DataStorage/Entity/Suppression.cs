namespace Nullref.RecruiterCrm.DataStorage.Entity;

/// <summary>
/// The global do-not-contact list, checked before every send (decisions D4, D5). Keyed by the normalised value and its <see cref="ContactPointTypeConstants"/>, not by prospect, so it holds even when the same person is re-sourced under a new prospect row. A suppressed phone blocks every phone-based channel (SMS and calls); a suppressed email blocks email.
/// </summary>
public class Suppression : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int NormalizedValue = 254;
        public const int Detail = 500;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [EnumConstraint(typeof(ContactPointTypeConstants))]
    public ContactPointTypeConstants Type { get; set; } = ContactPointTypeConstants.Unknown;

    /// <summary>
    /// Lower-case trimmed email or E.164 phone, the same normalisation as <see cref="ContactPoint.Value"/>.
    /// </summary>
    [Required]
    [MaxLength(MaxLengthValues.NormalizedValue)]
    [Nullref.Common.EFFunctional.Attributes.IncludeFullTextSearch]
    public string NormalizedValue { get; set; } = string.Empty;

    [Required]
    [EnumConstraint(typeof(SuppressionReasonConstants))]
    public SuppressionReasonConstants Reason { get; set; } = SuppressionReasonConstants.Unknown;

    [MaxLength(MaxLengthValues.Detail)]
    public string? Detail { get; set; }

    /// <summary>
    /// The prospect it was raised against, if any. A bare id with no foreign key: the suppression must outlive and not depend on the prospect row.
    /// </summary>
    [Indexed]
    public Guid? ProspectId { get; set; }

    /// <summary>
    /// Null when the system added it (STOP reply, unsubscribe link, bounce).
    /// </summary>
    public Guid? AddedByUserId { get; set; }
}
