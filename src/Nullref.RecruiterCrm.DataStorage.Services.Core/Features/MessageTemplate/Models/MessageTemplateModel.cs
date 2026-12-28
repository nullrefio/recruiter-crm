using System.ComponentModel;
using NodaTime;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.MessageTemplate.Models;

/// <summary>A template with its body. A strict superset of <see cref="MessageTemplateListModel"/>.</summary>
[ReadOnly(true)]
public class MessageTemplateModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid MessageTemplateId { get; internal set; }

    [Required]
    [MaxLength(DbEntity.MessageTemplate.MaxLengthValues.Name)]
    public string Name { get; internal set; } = string.Empty;

    [Required, EnumDataType(typeof(ChannelConstants))]
    public ChannelConstants Channel { get; internal set; }

    [MaxLength(DbEntity.MessageTemplate.MaxLengthValues.Subject)]
    public string? Subject { get; internal set; }

    [Required]
    [MaxLength(ModelMaxLengthValues.UnboundedText)]
    public string Body { get; internal set; } = string.Empty;

    public Guid? BrandId { get; internal set; }

    [Required]
    public bool IsActive { get; internal set; }

    [Required, LocalDateTimeRange]
    public LocalDateTime CreatedTimestamp { get; internal set; }

    /// <summary>The merge fields the subject and body use, in the order they first appear.</summary>
    public List<string> MergeFieldNames { get; internal set; } = [];

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => Name;
}
