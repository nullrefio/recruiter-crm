namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Sourcing.Models;

/// <summary>Create or rename a saved search. The criteria are a real query model, validated like a live search, so a saved search can always be run.</summary>
public class WriteSavedSearchModel : AbstractValidatableModel, IModel
{
    [Required, AutoTrim]
    [MaxLength(DbEntity.SavedSearch.MaxLengthValues.Name)]
    public string Name { get; set; } = string.Empty;

    [Required]
    public SourcingSearchQueryModel Query { get; set; } = new();
}
