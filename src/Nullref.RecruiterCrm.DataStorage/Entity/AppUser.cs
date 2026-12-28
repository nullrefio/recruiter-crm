namespace Nullref.RecruiterCrm.DataStorage.Entity;

/// <summary>
/// A recruiter seat: someone who logs in. Roles and permissions are read from this row, not from the token (standards section 21). Deactivated (<see cref="IsActive"/>) rather than deleted, so prospects, activities and messages stay attributed.
/// </summary>
public class AppUser : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int FirstName = 100;
        public const int LastName = 100;
        public const int Email = 254;
        public const int PasswordHash = 500;
        public const int TimeZoneId = 60;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [MaxLength(MaxLengthValues.FirstName)]
    public string FirstName { get; set; } = string.Empty;

    [Required]
    [MaxLength(MaxLengthValues.LastName)]
    public string LastName { get; set; } = string.Empty;

    /// <summary>
    /// Login name. Stored trimmed; the case-insensitive collation makes the unique index mean what a user assumes.
    /// </summary>
    [Required]
    [MaxLength(MaxLengthValues.Email)]
    [Indexed(isUnique: true)]
    public string Email { get; set; } = string.Empty;

    /// <summary>
    /// PBKDF2 hash in the <c>iterations.salt.hash</c> format. Never the password.
    /// </summary>
    [Required]
    [MaxLength(MaxLengthValues.PasswordHash)]
    public string PasswordHash { get; set; } = string.Empty;

    [Required]
    [Indexed]
    [EnumConstraint(typeof(UserRoleConstants))]
    public UserRoleConstants Role { get; set; } = UserRoleConstants.Unknown;

    [Indexed]
    public Guid? TeamId { get; set; }

    [Required]
    public bool IsActive { get; set; } = true;

    /// <summary>
    /// IANA time zone of the recruiter, for showing times. Not the recipient's zone: quiet hours use <see cref="Prospect.TimeZoneId"/>.
    /// </summary>
    [Required]
    [MaxLength(MaxLengthValues.TimeZoneId)]
    public string TimeZoneId { get; set; } = "America/New_York";

    public DateTime? LastLoginTimestamp { get; set; }

    // Navigation properties
    public virtual Team? Team { get; set; }
    public virtual ICollection<FollowUpTask> AssignedFollowUpTaskList { get; set; } = [];
    public virtual ICollection<Prospect> OwnedProspectList { get; set; } = [];
    public virtual ICollection<Sequence> OwnedSequenceList { get; set; } = [];
    public virtual ICollection<SavedSearch> SavedSearchList { get; set; } = [];
}
