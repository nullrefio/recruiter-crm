namespace Nullref.RecruiterCrm.DataStorage.Entity;

/// <summary>
/// A clinician being recruited, before they apply. Contact details live in <see cref="ContactPoint"/> and consent in <see cref="ConsentRecord"/>, never on this row.
/// </summary>
public class Prospect : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int FirstName = 100;
        public const int LastName = 100;
        public const int Npi = 10;
        public const int TaxonomyCode = 20;
        public const int Profession = 150;
        public const int Specialty = 150;
        public const int City = 100;
        public const int StateCode = 2;
        public const int PostalCode = 20;
        public const int TimeZoneId = 60;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [MaxLength(MaxLengthValues.FirstName)]
    [Indexed(name: "ProspectLastNameFirstName", columnIndex: 1)]
    [Nullref.Common.EFFunctional.Attributes.IncludeFullTextSearch]
    public string FirstName { get; set; } = string.Empty;

    [Required]
    [MaxLength(MaxLengthValues.LastName)]
    [Indexed(name: "ProspectLastNameFirstName", columnIndex: 0)]
    [Nullref.Common.EFFunctional.Attributes.IncludeFullTextSearch]
    public string LastName { get; set; } = string.Empty;

    /// <summary>
    /// National Provider Identifier from NpiData. Unique when present, which is what de-duplicates sourcing; PostgreSQL treats nulls as distinct, so prospects without one are unaffected.
    /// </summary>
    [MaxLength(MaxLengthValues.Npi)]
    [Indexed(isUnique: true)]
    public string? Npi { get; set; }

    [MaxLength(MaxLengthValues.TaxonomyCode)]
    public string? TaxonomyCode { get; set; }

    [MaxLength(MaxLengthValues.Profession)]
    public string? Profession { get; set; }

    [MaxLength(MaxLengthValues.Specialty)]
    public string? Specialty { get; set; }

    [MaxLength(MaxLengthValues.City)]
    public string? City { get; set; }

    /// <summary>
    /// Two-letter USPS state code.
    /// </summary>
    [MaxLength(MaxLengthValues.StateCode)]
    public string? StateCode { get; set; }

    [MaxLength(MaxLengthValues.PostalCode)]
    public string? PostalCode { get; set; }

    /// <summary>
    /// IANA time zone of the prospect, derived from their location. Quiet hours are evaluated in this zone, never the recruiter's (decision D4).
    /// </summary>
    [MaxLength(MaxLengthValues.TimeZoneId)]
    public string? TimeZoneId { get; set; }

    [Indexed]
    public Guid? BrandId { get; set; }

    /// <summary>
    /// The recruiter who owns the prospect. A recruiter sees only own prospects; a team lead sees the team's (resource check in the service).
    /// </summary>
    [Required]
    [Indexed(name: "ProspectOwnerUserId", columnIndex: 0)]
    [Indexed(name: "ProspectOwnerUserIdStage", columnIndex: 0)]
    public Guid OwnerUserId { get; set; }

    /// <summary>
    /// Where the prospect is in the funnel. Indexed with the owner because the default view is "my prospects by stage".
    /// </summary>
    [Required]
    [Indexed(name: "ProspectOwnerUserIdStage", columnIndex: 1)]
    [EnumConstraint(typeof(ProspectStageConstants))]
    public ProspectStageConstants Stage { get; set; } = ProspectStageConstants.Unknown;

    public DateTime? StageChangedTimestamp { get; set; }

    [MaxLengthUnbounded]
    public string? Notes { get; set; }

    // Navigation properties
    public virtual Brand? Brand { get; set; }
    public virtual AppUser OwnerUser { get; set; }
    public virtual ICollection<Activity> ActivityList { get; set; } = [];
    public virtual ICollection<ConsentRecord> ConsentRecordList { get; set; } = [];
    public virtual ICollection<ContactPoint> ContactPointList { get; set; } = [];
    public virtual ICollection<Enrollment> EnrollmentList { get; set; } = [];
    public virtual ICollection<FollowUpTask> FollowUpTaskList { get; set; } = [];
    public virtual ICollection<Handoff> HandoffList { get; set; } = [];
    public virtual ICollection<Message> MessageList { get; set; } = [];
}
