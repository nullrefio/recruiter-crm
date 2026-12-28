namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Activity.Models;

/// <summary>Corrects the text of a note someone logged (the only thing on the timeline that can be edited).</summary>
public class CorrectNoteModel : AbstractValidatableModel, IModel
{
    [AutoTrim]
    [MaxLength(DbEntity.Activity.MaxLengthValues.Subject)]
    public string? Subject { get; set; }

    [Required, AutoTrim]
    [MaxLength(ModelMaxLengthValues.UnboundedText)]
    public string Body { get; set; } = string.Empty;
}
