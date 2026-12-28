using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Prospect.Models;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Prospect.Utilities;

public static class Extensions
{
    /// <summary>The one include list for a prospect read: the owner, for the name.</summary>
    public static IQueryable<DbEntity.Prospect> WithProspectIncludes(this IQueryable<DbEntity.Prospect> query)
        => query.Include(x => x.OwnerUser);

    public static string OwnerName(this DbEntity.Prospect item)
        => item.OwnerUser is { } owner ? $"{owner.FirstName} {owner.LastName}".Trim() : string.Empty;

    public static ProspectListModel ToListModel(this DbEntity.Prospect item)
        => new()
        {
            ProspectId = item.Id,
            FirstName = item.FirstName,
            LastName = item.LastName,
            Npi = item.Npi,
            Profession = item.Profession,
            Specialty = item.Specialty,
            City = item.City,
            StateCode = item.StateCode,
            Stage = item.Stage,
            StageChangedTimestamp = item.StageChangedTimestamp?.ToLocalDateTime(),
            OwnerUserId = item.OwnerUserId,
            OwnerName = item.OwnerName(),
        };

    public static ProspectModel ToModel(this DbEntity.Prospect item)
        => new()
        {
            ProspectId = item.Id,
            FirstName = item.FirstName,
            LastName = item.LastName,
            Npi = item.Npi,
            TaxonomyCode = item.TaxonomyCode,
            Profession = item.Profession,
            Specialty = item.Specialty,
            City = item.City,
            StateCode = item.StateCode,
            PostalCode = item.PostalCode,
            TimeZoneId = item.TimeZoneId,
            BrandId = item.BrandId,
            OwnerUserId = item.OwnerUserId,
            OwnerName = item.OwnerName(),
            Stage = item.Stage,
            StageChangedTimestamp = item.StageChangedTimestamp?.ToLocalDateTime(),
            Notes = item.Notes,
        };

    /// <summary>Copies the typed fields onto a prospect. Nothing else (owner, stage, NPI) changes here.</summary>
    public static void ApplyTo(this WriteProspectModelBase model, DbEntity.Prospect item)
    {
        var state = string.IsNullOrWhiteSpace(model.StateCode) ? null : model.StateCode.Trim().ToUpperInvariant();

        item.FirstName = model.FirstName;
        item.LastName = model.LastName;
        item.TaxonomyCode = model.TaxonomyCode;
        item.Profession = model.Profession;
        item.Specialty = model.Specialty;
        item.City = model.City;
        item.StateCode = state;
        item.PostalCode = model.PostalCode;
        item.TimeZoneId = string.IsNullOrWhiteSpace(model.TimeZoneId) ? UsTimeZones.FromStateCode(state) : model.TimeZoneId.Trim();
        item.BrandId = model.BrandId;
        item.Notes = model.Notes;
    }
}
