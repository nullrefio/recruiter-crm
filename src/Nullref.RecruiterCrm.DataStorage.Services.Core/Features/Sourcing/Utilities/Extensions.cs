using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Sourcing.Gateway;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Sourcing.Models;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Sourcing.Utilities;

public static class Extensions
{
    /// <summary>The form as NpiData criteria. Paging comes from the query, as the gateway clamps it.</summary>
    public static NpiSearchCriteria ToCriteria(this SourcingSearchQueryModel query)
        => new()
        {
            LastName = query.LastName,
            FirstName = query.FirstName,
            Credentials = (query.CredentialFilter ?? []).Select(x => x.Trim()).ToList(),
            States = (query.StateFilter ?? []).Select(x => x.Trim().ToUpperInvariant()).ToList(),
            City = query.City,
            PostalCode = query.PostalCode,
            NearPostalCode = query.NearPostalCode,
            RadiusMiles = query.RadiusMiles,
            Taxonomies = (query.TaxonomyFilter ?? []).Select(x => x.Trim()).ToList(),
            PrimaryTaxonomyOnly = query.PrimaryTaxonomyOnly,
            Specialty = query.Specialty,
            Text = query.Search,
            PageNumber = query.PageNumber,
            PageSize = query.PageSize,
        };

    /// <summary>
    /// A copy holding only the criteria: no page, no order. A saved search is a question, not a position in a result list.
    /// </summary>
    public static SourcingSearchQueryModel ToStoredCriteria(this SourcingSearchQueryModel query)
        => new()
        {
            LastName = query.LastName,
            FirstName = query.FirstName,
            CredentialFilter = query.CredentialFilter?.ToList(),
            StateFilter = query.StateFilter?.ToList(),
            City = query.City,
            PostalCode = query.PostalCode,
            NearPostalCode = query.NearPostalCode,
            RadiusMiles = query.RadiusMiles,
            TaxonomyFilter = query.TaxonomyFilter?.ToList(),
            PrimaryTaxonomyOnly = query.PrimaryTaxonomyOnly,
            Specialty = query.Specialty,
            Search = query.Search,
        };

    /// <summary>The same criteria for a given page.</summary>
    public static SourcingSearchQueryModel ForPage(this SourcingSearchQueryModel criteria, int pageNumber, int pageSize)
    {
        var copy = criteria.ToStoredCriteria();
        copy.PageNumber = pageNumber;
        copy.PageSize = pageSize;
        return copy;
    }

    public static SourcedProviderModel ToModel(this NpiProviderSummary item, Guid? existingProspectId, bool isAlreadyProspect)
        => new()
        {
            Npi = item.Npi,
            FirstName = item.FirstName,
            LastName = item.LastName,
            Credential = item.Credential,
            PrimaryTaxonomyCode = item.PrimaryTaxonomyCode,
            PrimaryTaxonomy = item.PrimaryTaxonomy,
            PracticeCity = item.PracticeCity,
            PracticeState = item.PracticeState,
            PracticePostalCode = item.PracticePostalCode,
            PracticePhone = item.PracticePhone,
            DistanceMiles = item.DistanceMiles,
            IsAlreadyProspect = isAlreadyProspect,
            ExistingProspectId = existingProspectId,
        };

    public static SavedSearchModel ToModel(this DbEntity.SavedSearch item, SourcingSearchQueryModel query)
        => new()
        {
            SavedSearchId = item.Id,
            Name = item.Name,
            Query = query,
            LastRunTimestamp = item.LastRunTimestamp?.ToLocalDateTime(),
            LastResultCount = item.LastResultCount,
        };

    /// <summary>
    /// A prospect built from an NpiData record. Owned by the caller, stage New, zone from the practice state when the state
    /// lies in a single zone (otherwise null, which means SMS is withheld until a recruiter sets it).
    /// </summary>
    public static DbEntity.Prospect ToProspect(this NpiProviderSummary item, Guid ownerUserId, Guid? brandId, DateTime now)
    {
        var state = item.PracticeState?.Trim().ToUpperInvariant();
        return new DbEntity.Prospect
        {
            FirstName = item.FirstName,
            LastName = item.LastName,
            Npi = item.Npi,
            TaxonomyCode = item.PrimaryTaxonomyCode,
            Profession = item.Credential,
            Specialty = item.PrimaryTaxonomy,
            City = item.PracticeCity,
            StateCode = state is { Length: 2 } ? state : null,
            PostalCode = item.PracticePostalCode,
            TimeZoneId = UsTimeZones.FromStateCode(state),
            BrandId = brandId,
            OwnerUserId = ownerUserId,
            Stage = ProspectStageConstants.New,
            StageChangedTimestamp = now,
        };
    }

    /// <summary>
    /// NPPES's practice phone as a contact point of kind Practice, source Nppes: the "practice line". Null when the number
    /// does not normalise. Never primary, never verified, never textable.
    /// </summary>
    public static DbEntity.ContactPoint? ToPracticeLine(this NpiProviderSummary item, Guid prospectId)
    {
        if (!PhoneNumberNormalizer.TryNormalize(item.PracticePhone, out var e164))
            return null;

        return new DbEntity.ContactPoint
        {
            ProspectId = prospectId,
            Type = ContactPointTypeConstants.Phone,
            Kind = ContactPointKindConstants.Practice,
            Value = e164,
            EnteredValue = item.PracticePhone,
            Source = ContactPointSourceConstants.Nppes,
            IsVerified = false,
            IsPrimary = false,
            IsActive = true,
        };
    }
}
