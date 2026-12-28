using System.ComponentModel;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Sourcing.Models;

/// <summary>What happened to one selected NPI when results were added as prospects.</summary>
[ReadOnly(true)]
public class SourcedProspectResultModel : AbstractValidatableModel, IModel
{
    public readonly struct MaxLengthValues
    {
        public const int Message = 200;
    }

    [Required]
    [MaxLength(DbEntity.Prospect.MaxLengthValues.Npi)]
    public string Npi { get; internal set; } = string.Empty;

    [Required]
    public bool Added { get; internal set; }

    /// <summary>The new prospect, or the existing one when it is visible to the caller.</summary>
    public Guid? ProspectId { get; internal set; }

    [Required]
    [MaxLength(MaxLengthValues.Message)]
    public string Message { get; internal set; } = string.Empty;
}
