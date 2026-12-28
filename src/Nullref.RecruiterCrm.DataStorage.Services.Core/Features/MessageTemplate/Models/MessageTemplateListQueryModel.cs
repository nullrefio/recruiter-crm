namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.MessageTemplate.Models;

/// <summary>The template list filters. <c>Search</c> matches the template name.</summary>
public class MessageTemplateListQueryModel : PagingCriteriaModel, IModel, IValidatableObject
{
    public List<ChannelConstants>? ChannelFilter { get; set; }

    public List<Guid>? BrandFilter { get; set; }

    /// <summary>True for active templates only, false for inactive only, null for both.</summary>
    public bool? IsActive { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext ctx) => [];
}
