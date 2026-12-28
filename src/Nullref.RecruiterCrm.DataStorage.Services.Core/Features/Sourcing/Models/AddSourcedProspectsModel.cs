namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Sourcing.Models;

/// <summary>
/// Add selected search results as prospects. Only NPIs are sent: the name, location and phone are read again from NpiData
/// by the server, so a client cannot invent a clinician's details.
/// </summary>
public class AddSourcedProspectsModel : AbstractValidatableModel, IModel
{
    public const int MaxItems = 50;

    public List<string> NpiList { get; set; } = [];

    /// <summary>The brand the prospects belong to. Optional.</summary>
    public Guid? BrandId { get; set; }

    /// <summary>
    /// Also store NPPES's practice phone as a contact point of kind Practice ("practice line"). It is never texted.
    /// Off by default: it is the recruiter's choice.
    /// </summary>
    [Required]
    public bool ImportPracticePhone { get; set; }

    public override IEnumerable<ValidationResult> Validate(ValidationContext ctx)
    {
        foreach (var r in base.Validate(ctx)) yield return r;

        if (NpiList.Count == 0)
            yield return new ValidationResult("Select at least one provider.", [nameof(NpiList)]);

        if (NpiList.Count > MaxItems)
            yield return new ValidationResult($"At most {MaxItems} providers can be added at once.", [nameof(NpiList)]);

        if (NpiList.Any(x => x is null || x.Trim().Length != 10 || !x.Trim().All(char.IsAsciiDigit)))
            yield return new ValidationResult("An NPI is exactly ten digits.", [nameof(NpiList)]);
    }
}
