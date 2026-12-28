namespace Nullref.RecruiterCrm.DataStorage.Entity;

/// <summary>
/// A recruiter's to-do against a prospect, with a due date.
/// </summary>
public class FollowUpTask : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int Title = 200;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed]
    public Guid ProspectId { get; set; }

    [Required]
    [Indexed(name: "FollowUpTaskAssignedUserId", columnIndex: 0)]
    [Indexed(name: "FollowUpTaskAssignedUserIdIsDoneDueTimestamp", columnIndex: 0)]
    public Guid AssignedUserId { get; set; }

    [Required]
    [MaxLength(MaxLengthValues.Title)]
    public string Title { get; set; } = string.Empty;

    [MaxLengthUnbounded]
    public string? Notes { get; set; }

    [Required]
    [Indexed(name: "FollowUpTaskAssignedUserIdIsDoneDueTimestamp", columnIndex: 1)]
    public bool IsDone { get; set; }

    /// <summary>
    /// When it is due (UTC). "Due today" and "overdue" are computed against this, never stored.
    /// </summary>
    [Required]
    [Indexed(name: "FollowUpTaskAssignedUserIdIsDoneDueTimestamp", columnIndex: 2)]
    public DateTime DueTimestamp { get; set; }

    public DateTime? CompletedTimestamp { get; set; }

    /// <summary>
    /// A bare id (no foreign key).
    /// </summary>
    public Guid? CompletedByUserId { get; set; }

    // Navigation properties
    public virtual Prospect Prospect { get; set; }
    public virtual AppUser AssignedUser { get; set; }
}
