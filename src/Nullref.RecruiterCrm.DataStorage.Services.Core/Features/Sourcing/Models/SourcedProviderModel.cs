using System.ComponentModel;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Sourcing.Models;

/// <summary>One NpiData search result, with whether it is already a prospect. Our own shape, not NpiData's.</summary>
[ReadOnly(true)]
public class SourcedProviderModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(DbEntity.Prospect.MaxLengthValues.Npi)]
    public string Npi { get; internal set; } = string.Empty;

    [Required]
    [MaxLength(DbEntity.Prospect.MaxLengthValues.FirstName)]
    public string FirstName { get; internal set; } = string.Empty;

    [Required]
    [MaxLength(DbEntity.Prospect.MaxLengthValues.LastName)]
    public string LastName { get; internal set; } = string.Empty;

    [MaxLength(DbEntity.Prospect.MaxLengthValues.Profession)]
    public string? Credential { get; internal set; }

    [MaxLength(DbEntity.Prospect.MaxLengthValues.TaxonomyCode)]
    public string? PrimaryTaxonomyCode { get; internal set; }

    [MaxLength(DbEntity.Prospect.MaxLengthValues.Specialty)]
    public string? PrimaryTaxonomy { get; internal set; }

    [MaxLength(DbEntity.Prospect.MaxLengthValues.City)]
    public string? PracticeCity { get; internal set; }

    [MaxLength(DbEntity.Prospect.MaxLengthValues.StateCode)]
    public string? PracticeState { get; internal set; }

    [MaxLength(DbEntity.Prospect.MaxLengthValues.PostalCode)]
    public string? PracticePostalCode { get; internal set; }

    /// <summary>The practice phone as NPPES publishes it. A practice line: never texted.</summary>
    [MaxLength(DbEntity.ContactPoint.MaxLengthValues.EnteredValue)]
    public string? PracticePhone { get; internal set; }

    public double? DistanceMiles { get; internal set; }

    /// <summary>True when a prospect with this NPI already exists (owned by anyone).</summary>
    [Required]
    public bool IsAlreadyProspect { get; internal set; }

    /// <summary>The existing prospect, only when the caller is allowed to see it.</summary>
    public Guid? ExistingProspectId { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"{FirstName} {LastName} ({Npi})";
}
