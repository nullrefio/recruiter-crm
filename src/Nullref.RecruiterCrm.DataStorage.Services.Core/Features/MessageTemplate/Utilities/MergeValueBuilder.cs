namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.MessageTemplate.Utilities;

/// <summary>
/// The values a template's merge fields are filled with, for one prospect (or sample values for an editor preview). The
/// one place the field names are tied to the data, so a new field in <see cref="MergeFields"/> gets a value here.
/// </summary>
public static class MergeValueBuilder
{
    /// <summary>
    /// The values for a prospect. <c>unsubscribe_url</c> and <c>postal_address</c> are not here: the sender adds them,
    /// per message, when it builds an email.
    /// </summary>
    /// <param name="prospect">The recipient.</param>
    /// <param name="owner">The recruiter who owns the prospect, for <c>recruiter_name</c>; null leaves the fallback.</param>
    /// <param name="brand">The prospect's brand, for <c>brand_name</c>; null leaves the fallback.</param>
    public static Dictionary<string, string?> ForProspect(DbEntity.Prospect prospect, DbEntity.AppUser? owner, DbEntity.Brand? brand)
        => new(StringComparer.OrdinalIgnoreCase)
        {
            ["first_name"] = prospect.FirstName,
            ["last_name"] = prospect.LastName,
            ["full_name"] = $"{prospect.FirstName} {prospect.LastName}".Trim(),
            ["profession"] = prospect.Profession,
            ["specialty"] = prospect.Specialty,
            ["city"] = prospect.City,
            ["state"] = prospect.StateCode,
            ["recruiter_name"] = owner is null ? null : $"{owner.FirstName} {owner.LastName}".Trim(),
            ["brand_name"] = brand?.Name,
        };

    /// <summary>The documented example value of every field, for previewing with no prospect.</summary>
    public static Dictionary<string, string?> Sample()
        => MergeFields.All.ToDictionary(x => x.Name, x => (string?)x.Example, StringComparer.OrdinalIgnoreCase);
}
