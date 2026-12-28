namespace Nullref.RecruiterCrm.DataStorage.Entity;

/// <summary>
/// Lookup of the brand a prospect belongs to (decision D1: single-tenant, brand is data, not a tenant). Also carries the postal address every marketing email must show (D5).
/// </summary>
public class Brand : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int Code = 20;
        public const int Name = 100;
        public const int WebsiteUrl = 300;
        public const int PostalAddress = 500;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [MaxLength(MaxLengthValues.Code)]
    [Indexed(isUnique: true)]
    public string Code { get; set; } = string.Empty;

    [Required]
    [MaxLength(MaxLengthValues.Name)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(MaxLengthValues.WebsiteUrl)]
    public string? WebsiteUrl { get; set; }

    /// <summary>
    /// The sender's postal address printed in the footer of every marketing email for this brand (decision D5).
    /// </summary>
    [MaxLength(MaxLengthValues.PostalAddress)]
    public string? PostalAddress { get; set; }

    [Required]
    public int SortOrder { get; set; }

    [Required]
    public bool IsActive { get; set; } = true;

    // Navigation properties
    public virtual ICollection<MessageTemplate> MessageTemplateList { get; set; } = [];
    public virtual ICollection<Prospect> ProspectList { get; set; } = [];
}
