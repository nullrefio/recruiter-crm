namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.MessageTemplate.Models;

/// <summary>Renders unsaved template text for the editor, with a prospect's real values or sample ones.</summary>
public class PreviewMessageTemplateModel : WriteMessageTemplateModelBase
{
    /// <summary>A prospect the caller may see, to preview with their values. Null previews with sample values.</summary>
    public Guid? ProspectId { get; set; }
}
