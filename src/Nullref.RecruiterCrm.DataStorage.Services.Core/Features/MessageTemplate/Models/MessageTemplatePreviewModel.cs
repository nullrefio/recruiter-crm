using System.ComponentModel;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.MessageTemplate.Models;

/// <summary>
/// A template as it would read for one prospect. It shows the template's own text only: an email also gets its
/// unsubscribe link and postal address added when it is sent.
/// </summary>
[ReadOnly(true)]
public class MessageTemplatePreviewModel : AbstractValidatableModel, IModel
{
    [MaxLength(DbEntity.MessageTemplate.MaxLengthValues.Subject)]
    public string? Subject { get; internal set; }

    [Required]
    [MaxLength(ModelMaxLengthValues.UnboundedText)]
    public string Body { get; internal set; } = string.Empty;

    /// <summary>True when the values were a real prospect's, false for the sample values.</summary>
    [Required]
    public bool UsedProspect { get; internal set; }
}
