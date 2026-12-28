using System.ComponentModel;
using NodaTime;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.ContactPoint.Models;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Prospect.Models;

/// <summary>One prospect with their contact points.</summary>
[ReadOnly(true)]
public class ProspectModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid ProspectId { get; internal set; }

    [Required]
    [MaxLength(DbEntity.Prospect.MaxLengthValues.FirstName)]
    public string FirstName { get; internal set; } = string.Empty;

    [Required]
    [MaxLength(DbEntity.Prospect.MaxLengthValues.LastName)]
    public string LastName { get; internal set; } = string.Empty;

    [MaxLength(DbEntity.Prospect.MaxLengthValues.Npi)]
    public string? Npi { get; internal set; }

    [MaxLength(DbEntity.Prospect.MaxLengthValues.TaxonomyCode)]
    public string? TaxonomyCode { get; internal set; }

    [MaxLength(DbEntity.Prospect.MaxLengthValues.Profession)]
    public string? Profession { get; internal set; }

    [MaxLength(DbEntity.Prospect.MaxLengthValues.Specialty)]
    public string? Specialty { get; internal set; }

    [MaxLength(DbEntity.Prospect.MaxLengthValues.City)]
    public string? City { get; internal set; }

    [MaxLength(DbEntity.Prospect.MaxLengthValues.StateCode)]
    public string? StateCode { get; internal set; }

    [MaxLength(DbEntity.Prospect.MaxLengthValues.PostalCode)]
    public string? PostalCode { get; internal set; }

    /// <summary>IANA zone the quiet hours are judged in. Null means unknown, and SMS is withheld until it is set.</summary>
    [MaxLength(DbEntity.Prospect.MaxLengthValues.TimeZoneId)]
    public string? TimeZoneId { get; internal set; }

    public Guid? BrandId { get; internal set; }

    [Required]
    public Guid OwnerUserId { get; internal set; }

    [Required]
    [MaxLength(ModelMaxLengthValues.PersonName)]
    public string OwnerName { get; internal set; } = string.Empty;

    [Required, EnumDataType(typeof(ProspectStageConstants))]
    public ProspectStageConstants Stage { get; internal set; }

    [LocalDateTimeRange]
    public LocalDateTime? StageChangedTimestamp { get; internal set; }

    [MaxLength(WriteProspectModelBase.MaxNotesLength)]
    public string? Notes { get; internal set; }

    /// <summary>Filled by <c>Find</c>; empty on the result of a write.</summary>
    public List<ContactPointModel> ContactPoints { get; internal set; } = [];

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"{FirstName} {LastName}";
}
