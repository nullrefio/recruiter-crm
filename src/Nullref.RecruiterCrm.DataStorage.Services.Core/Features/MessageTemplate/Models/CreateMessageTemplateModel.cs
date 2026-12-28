namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.MessageTemplate.Models;

public class CreateMessageTemplateModel : WriteMessageTemplateModelBase
{
    [Required, AutoTrim]
    [MaxLength(DbEntity.MessageTemplate.MaxLengthValues.Name)]
    public string Name { get; set; } = string.Empty;

    /// <summary>The brand this template is written for, or null for every brand.</summary>
    public Guid? BrandId { get; set; }
}
