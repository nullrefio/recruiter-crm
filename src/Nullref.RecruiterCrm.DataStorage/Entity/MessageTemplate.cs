namespace Nullref.RecruiterCrm.DataStorage.Entity;

/// <summary>
/// Subject and body with merge fields for one channel. Unknown merge fields are rejected when saved, so a stored template always renders.
/// </summary>
public class MessageTemplate : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int Name = 150;
        public const int Subject = 300;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [MaxLength(MaxLengthValues.Name)]
    [Indexed]
    public string Name { get; set; } = string.Empty;

    [Required]
    [EnumConstraint(typeof(ChannelConstants))]
    public ChannelConstants Channel { get; set; } = ChannelConstants.Unknown;

    /// <summary>
    /// Email only.
    /// </summary>
    [MaxLength(MaxLengthValues.Subject)]
    public string? Subject { get; set; }

    [Required]
    [MaxLengthUnbounded]
    public string Body { get; set; } = string.Empty;

    [Indexed]
    public Guid? BrandId { get; set; }

    [Required]
    public bool IsActive { get; set; } = true;

    // Navigation properties
    public virtual Brand? Brand { get; set; }
    public virtual ICollection<SequenceStep> SequenceStepList { get; set; } = [];
}
