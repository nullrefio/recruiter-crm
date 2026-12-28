namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Sequence.Models;

/// <summary>The sequence list filters. <c>Search</c> matches the sequence name.</summary>
public class SequenceListQueryModel : PagingCriteriaModel, IModel, IValidatableObject
{
    public List<Guid>? OwnerFilter { get; set; }

    /// <summary>True for active sequences only, false for inactive only, null for both.</summary>
    public bool? IsActive { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext ctx) => [];
}
