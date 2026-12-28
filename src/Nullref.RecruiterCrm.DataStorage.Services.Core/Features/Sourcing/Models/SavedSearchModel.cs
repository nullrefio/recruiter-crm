using System.ComponentModel;
using NodaTime;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Sourcing.Models;

[ReadOnly(true)]
public class SavedSearchModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid SavedSearchId { get; internal set; }

    [Required]
    [MaxLength(DbEntity.SavedSearch.MaxLengthValues.Name)]
    public string Name { get; internal set; } = string.Empty;

    /// <summary>The criteria, handed back so the client can fill the form or run it.</summary>
    [Required]
    public SourcingSearchQueryModel Query { get; internal set; } = new();

    [LocalDateTimeRange]
    public LocalDateTime? LastRunTimestamp { get; internal set; }

    /// <summary>How many providers matched the last time the search was run.</summary>
    public int? LastResultCount { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => Name;
}
