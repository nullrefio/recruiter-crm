using System.ComponentModel;
using NodaTime;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Prospect.Models;

/// <summary>A row of the prospect list.</summary>
[ReadOnly(true)]
public class ProspectListModel : AbstractValidatableModel, IModel
{
    [Required, Sortable(AppendLast = true, MappedField = nameof(DbEntity.Prospect.Id))]
    public Guid ProspectId { get; internal set; }

    [Required, Searchable, Sortable]
    [MaxLength(DbEntity.Prospect.MaxLengthValues.FirstName)]
    public string FirstName { get; internal set; } = string.Empty;

    [Required, Searchable, Sortable(IsDefault = true)]
    [MaxLength(DbEntity.Prospect.MaxLengthValues.LastName)]
    public string LastName { get; internal set; } = string.Empty;

    [MaxLength(DbEntity.Prospect.MaxLengthValues.Npi)]
    [Sortable]
    public string? Npi { get; internal set; }

    [MaxLength(DbEntity.Prospect.MaxLengthValues.Profession)]
    public string? Profession { get; internal set; }

    [MaxLength(DbEntity.Prospect.MaxLengthValues.Specialty)]
    public string? Specialty { get; internal set; }

    [MaxLength(DbEntity.Prospect.MaxLengthValues.City)]
    [Sortable]
    public string? City { get; internal set; }

    [MaxLength(DbEntity.Prospect.MaxLengthValues.StateCode)]
    [Sortable]
    public string? StateCode { get; internal set; }

    [Required, EnumDataType(typeof(ProspectStageConstants)), Sortable]
    public ProspectStageConstants Stage { get; internal set; }

    [LocalDateTimeRange]
    [Sortable(MappedField = nameof(DbEntity.Prospect.StageChangedTimestamp))]
    public LocalDateTime? StageChangedTimestamp { get; internal set; }

    [Required]
    public Guid OwnerUserId { get; internal set; }

    [Required]
    [MaxLength(ModelMaxLengthValues.PersonName)]
    public string OwnerName { get; internal set; } = string.Empty;

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"{FirstName} {LastName}";
}
