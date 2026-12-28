namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.MessageTemplate.Models;

/// <summary>
/// Changes a template. The channel must stay as it is (a sequence step is for one channel); to change the channel create a
/// new template.
/// </summary>
public class UpdateMessageTemplateModel : WriteMessageTemplateModelBase
{
    [Required, AutoTrim]
    [MaxLength(DbEntity.MessageTemplate.MaxLengthValues.Name)]
    public string Name { get; set; } = string.Empty;

    public Guid? BrandId { get; set; }

    /// <summary>
    /// False hides the template from new steps. Refused while a step of an active sequence still uses it.
    /// </summary>
    [Required]
    public bool IsActive { get; set; } = true;
}
