using System.ComponentModel;
using NodaTime;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.MessageTemplate.Models;

/// <summary>A row of the template list.</summary>
[ReadOnly(true)]
public class MessageTemplateListModel : AbstractValidatableModel, IModel
{
    [Required, Sortable(AppendLast = true, MappedField = nameof(DbEntity.MessageTemplate.Id))]
    public Guid MessageTemplateId { get; internal set; }

    [Required, Sortable(IsDefault = true)]
    [MaxLength(DbEntity.MessageTemplate.MaxLengthValues.Name)]
    public string Name { get; internal set; } = string.Empty;

    [Required, EnumDataType(typeof(ChannelConstants)), Sortable]
    public ChannelConstants Channel { get; internal set; }

    [MaxLength(DbEntity.MessageTemplate.MaxLengthValues.Subject)]
    public string? Subject { get; internal set; }

    public Guid? BrandId { get; internal set; }

    [Required]
    public bool IsActive { get; internal set; }

    [Required, LocalDateTimeRange]
    [Sortable(MappedField = nameof(DbEntity.MessageTemplate.CreatedTimestamp))]
    public LocalDateTime CreatedTimestamp { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => Name;
}
