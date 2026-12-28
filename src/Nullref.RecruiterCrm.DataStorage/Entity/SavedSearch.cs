namespace Nullref.RecruiterCrm.DataStorage.Entity;

/// <summary>
/// NpiData search criteria saved for re-running.
/// </summary>
public class SavedSearch : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int Name = 100;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed]
    public Guid OwnerUserId { get; set; }

    [Required]
    [MaxLength(MaxLengthValues.Name)]
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// The serialised search criteria. Plain text rather than jsonb: nothing queries inside it, and the criteria shape follows NpiData's filter surface, which changes without a migration here.
    /// </summary>
    [Required]
    [MaxLengthUnbounded]
    public string CriteriaJson { get; set; } = string.Empty;

    public DateTime? LastRunTimestamp { get; set; }

    public int? LastResultCount { get; set; }

    // Navigation properties
    public virtual AppUser OwnerUser { get; set; }
}
