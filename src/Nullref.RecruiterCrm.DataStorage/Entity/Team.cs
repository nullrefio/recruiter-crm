namespace Nullref.RecruiterCrm.DataStorage.Entity;

/// <summary>
/// A group of recruiters led by a team lead. A team lead sees the prospects of every recruiter on the team (decision D2).
/// </summary>
public class Team : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int Name = 100;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [MaxLength(MaxLengthValues.Name)]
    [Indexed(isUnique: true)]
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// The team lead's <see cref="AppUser.Id"/>. A bare id with no foreign key (standards section 3: actor columns carry no constraint), so a team can exist before its lead does and a lead can move teams.
    /// </summary>
    [Indexed]
    public Guid? LeadUserId { get; set; }

    [Required]
    public bool IsActive { get; set; } = true;

    // Navigation properties
    public virtual ICollection<AppUser> AppUserList { get; set; } = [];
}
