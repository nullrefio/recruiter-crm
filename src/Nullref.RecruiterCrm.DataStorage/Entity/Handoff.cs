namespace Nullref.RecruiterCrm.DataStorage.Entity;

/// <summary>
/// A prospect handed to HireHub as a candidate: when, by whom, the HireHub id and the sync status. The row is the hand-off to the background push, like the reference app's HirehubSyncRun.
/// </summary>
public class Handoff : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int HirehubCandidateId = 100;
        public const int LastError = 1000;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed]
    public Guid ProspectId { get; set; }

    /// <summary>
    /// The recruiter who handed off. A bare id (no foreign key).
    /// </summary>
    [Required]
    public Guid HandedOffByUserId { get; set; }

    [Required]
    public DateTime HandedOffTimestamp { get; set; }

    /// <summary>
    /// HireHub's id for the candidate once known. A string because the generated client's id type has not been confirmed; the push uses the prospect's own id as the ExternalId.
    /// </summary>
    [MaxLength(MaxLengthValues.HirehubCandidateId)]
    public string? HirehubCandidateId { get; set; }

    [Required]
    [Indexed]
    [EnumConstraint(typeof(HandoffSyncStatusConstants))]
    public HandoffSyncStatusConstants SyncStatus { get; set; } = HandoffSyncStatusConstants.Unknown;

    [Required]
    public int SyncAttemptCount { get; set; }

    public DateTime? LastSyncAttemptTimestamp { get; set; }

    public DateTime? SyncedTimestamp { get; set; }

    [MaxLength(MaxLengthValues.LastError)]
    public string? LastError { get; set; }

    // Navigation properties
    public virtual Prospect Prospect { get; set; }
}
