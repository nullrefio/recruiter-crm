namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Prospect.Models;

/// <summary>
/// Adds a prospect by hand (sourcing from NpiData is the usual route). The new prospect is in the New stage.
/// </summary>
public class CreateProspectModel : WriteProspectModelBase, IModel
{
    /// <summary>The ten-digit National Provider Identifier, if known. Unique across all prospects.</summary>
    [AutoTrim, MaxLength(DbEntity.Prospect.MaxLengthValues.Npi), RegularExpression(@"^\d{10}$", ErrorMessage = "An NPI is ten digits.")]
    public string? Npi { get; set; }

    /// <summary>Who owns it. Empty means the caller. Another owner is allowed only for team leads (their team) and admins.</summary>
    public Guid? OwnerUserId { get; set; }
}
