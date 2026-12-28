namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Sourcing.Gateway;

// Our own shapes for what we ask NpiData and what comes back. They are deliberately not NpiData's generated types
// (standards.md section 22: vendor wire models never leak out of the integration) and not IModel: they never go on the wire
// to our own callers. Services map them to Sourcing models.

/// <summary>What to ask NpiData for. Individuals only, active only, not excluded: those three are fixed by the gateway.</summary>
public sealed class NpiSearchCriteria
{
    public string? LastName { get; init; }
    public string? FirstName { get; init; }
    public IReadOnlyList<string> Credentials { get; init; } = [];
    public IReadOnlyList<string> States { get; init; } = [];
    public string? City { get; init; }
    public string? PostalCode { get; init; }
    public string? NearPostalCode { get; init; }
    public int? RadiusMiles { get; init; }
    public IReadOnlyList<string> Taxonomies { get; init; } = [];
    public bool PrimaryTaxonomyOnly { get; init; }
    public string? Specialty { get; init; }
    public string? Text { get; init; }
    public int PageNumber { get; init; } = 1;
    public int PageSize { get; init; } = 25;
}

/// <summary>One clinician from NpiData, reduced to what this project uses.</summary>
public sealed class NpiProviderSummary
{
    public string Npi { get; init; } = string.Empty;
    public string FirstName { get; init; } = string.Empty;
    public string LastName { get; init; } = string.Empty;
    public string? Credential { get; init; }
    public string? PrimaryTaxonomyCode { get; init; }
    public string? PrimaryTaxonomy { get; init; }
    public string? PracticeCity { get; init; }
    public string? PracticeState { get; init; }
    public string? PracticePostalCode { get; init; }

    /// <summary>The <b>practice</b> phone from NPPES, as published. Never a personal or mobile number (decision D6).</summary>
    public string? PracticePhone { get; init; }

    public double? DistanceMiles { get; init; }
}

/// <summary>
/// The result of a gateway call. A failure is a value, not an exception: the gateway never throws (standards.md
/// section 22), and <see cref="Message"/> is safe to show to a recruiter.
/// </summary>
public sealed class NpiSearchOutcome
{
    public bool Succeeded { get; init; }
    public string? Message { get; init; }
    public IReadOnlyList<NpiProviderSummary> Items { get; init; } = [];
    public int TotalItems { get; init; }
    public int PageNumber { get; init; } = 1;
    public int PageSize { get; init; } = 25;

    public static NpiSearchOutcome Success(IReadOnlyList<NpiProviderSummary> items, int totalItems, int pageNumber, int pageSize)
        => new() { Succeeded = true, Items = items, TotalItems = totalItems, PageNumber = pageNumber, PageSize = pageSize };

    public static NpiSearchOutcome Failure(string message)
        => new() { Succeeded = false, Message = message };
}
