namespace Nullref.RecruiterCrm.DataStorage.Entity;

/// <summary>
/// A named series of steps run against enrolled prospects. Owned by a team lead (decision D2).
/// </summary>
public class Sequence : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int Name = 150;
        public const int Description = 1000;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [MaxLength(MaxLengthValues.Name)]
    [Indexed(isUnique: true)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(MaxLengthValues.Description)]
    public string? Description { get; set; }

    [Required]
    [Indexed]
    public Guid OwnerUserId { get; set; }

    [Required]
    public bool IsActive { get; set; } = true;

    // Navigation properties
    public virtual AppUser OwnerUser { get; set; }
    public virtual ICollection<Enrollment> EnrollmentList { get; set; } = [];
    public virtual ICollection<SequenceStep> StepList { get; set; } = [];
}
