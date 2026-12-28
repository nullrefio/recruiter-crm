namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Sourcing.Models;

/// <summary>
/// The sourcing search form: a subset of NpiData's provider filters (individuals only, active, not excluded are fixed by
/// the gateway). <see cref="PagingCriteriaModel.Search"/> is passed to NpiData as its free-text search; <c>Order</c> is
/// ignored (NpiData orders by name, or by distance for a radius search).
/// </summary>
public class SourcingSearchQueryModel : PagingCriteriaModel, IModel, IValidatableObject
{
    public const int DefaultPageSize = 25;
    public const int MaxPageSize = 100;
    public const int MaxFilterItems = 50;
    public const int MaxRadiusMiles = 100;

    /// <summary>NpiData will not page past this many rows (<c>PageNumber * PageSize</c>).</summary>
    public const int MaxResultWindow = 10_000;

    public SourcingSearchQueryModel()
    {
        PageSize = DefaultPageSize;
    }

    /// <summary>Starts with, case-insensitive.</summary>
    [AutoTrim, MaxLength(DbEntity.Prospect.MaxLengthValues.LastName)]
    public string? LastName { get; set; }

    /// <summary>Starts with, case-insensitive.</summary>
    [AutoTrim, MaxLength(DbEntity.Prospect.MaxLengthValues.FirstName)]
    public string? FirstName { get; set; }

    /// <summary>Credentials as people write them (<c>MD</c>, <c>M.D.</c>, <c>NP</c>).</summary>
    public List<string>? CredentialFilter { get; set; }

    /// <summary>Two-letter state codes of the practice address.</summary>
    public List<string>? StateFilter { get; set; }

    [AutoTrim, MaxLength(DbEntity.Prospect.MaxLengthValues.City)]
    public string? City { get; set; }

    [AutoTrim, MaxLength(DbEntity.Prospect.MaxLengthValues.PostalCode)]
    public string? PostalCode { get; set; }

    /// <summary>A ZIP code to measure distance from; needs no <see cref="PostalCode"/>. <see cref="RadiusMiles"/> defaults to NpiData's default when omitted.</summary>
    [AutoTrim, MaxLength(DbEntity.Prospect.MaxLengthValues.PostalCode)]
    public string? NearPostalCode { get; set; }

    public int? RadiusMiles { get; set; }

    /// <summary>NUCC taxonomy codes.</summary>
    public List<string>? TaxonomyFilter { get; set; }

    /// <summary>Only the primary taxonomy counts for <see cref="TaxonomyFilter"/> and <see cref="Specialty"/>.</summary>
    [Required]
    public bool PrimaryTaxonomyOnly { get; set; }

    /// <summary>Specialty text such as <c>cardio</c>; NpiData resolves it to taxonomy codes.</summary>
    [AutoTrim, MaxLength(DbEntity.Prospect.MaxLengthValues.Specialty)]
    public string? Specialty { get; set; }

    /// <summary>True when at least one criterion narrows the search. NpiData would otherwise list every provider.</summary>
    public bool HasCriteria()
        => !string.IsNullOrWhiteSpace(LastName)
        || !string.IsNullOrWhiteSpace(FirstName)
        || (CredentialFilter?.Count ?? 0) > 0
        || (StateFilter?.Count ?? 0) > 0
        || !string.IsNullOrWhiteSpace(City)
        || !string.IsNullOrWhiteSpace(PostalCode)
        || !string.IsNullOrWhiteSpace(NearPostalCode)
        || (TaxonomyFilter?.Count ?? 0) > 0
        || !string.IsNullOrWhiteSpace(Specialty)
        || !string.IsNullOrWhiteSpace(Search);

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!HasCriteria())
            yield return new ValidationResult("Give at least one search criterion; an empty search would list every provider.", [nameof(LastName)]);

        if (PageSize > MaxPageSize)
            yield return new ValidationResult($"The page size can be at most {MaxPageSize}.", [nameof(PageSize)]);

        if ((long)PageNumber * PageSize > MaxResultWindow)
            yield return new ValidationResult($"Only the first {MaxResultWindow:N0} results can be paged through. Narrow the search.", [nameof(PageNumber)]);

        if (RadiusMiles is { } radius && (radius < 1 || radius > MaxRadiusMiles))
            yield return new ValidationResult($"The radius must be between 1 and {MaxRadiusMiles} miles.", [nameof(RadiusMiles)]);

        if (RadiusMiles is not null && string.IsNullOrWhiteSpace(NearPostalCode))
            yield return new ValidationResult("A radius needs a ZIP code to measure from.", [nameof(RadiusMiles)]);

        foreach (var (list, name) in new[] { (CredentialFilter, nameof(CredentialFilter)), (StateFilter, nameof(StateFilter)), (TaxonomyFilter, nameof(TaxonomyFilter)) })
        {
            if (list is null) continue;
            if (list.Count > MaxFilterItems)
                yield return new ValidationResult($"At most {MaxFilterItems} values can be given.", [name]);
            if (list.Any(x => string.IsNullOrWhiteSpace(x) || x.Length > 50))
                yield return new ValidationResult("Values must be non-empty and at most 50 characters.", [name]);
        }

        if (StateFilter is not null && StateFilter.Any(x => x is null || x.Trim().Length != 2 || !x.Trim().All(char.IsLetter)))
            yield return new ValidationResult("State codes are two letters, for example GA.", [nameof(StateFilter)]);
    }
}
