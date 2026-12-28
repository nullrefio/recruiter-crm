using Microsoft.Extensions.Logging;
using Api = Nullref.NpiData.ApiClient;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Sourcing.Gateway;

public interface INpiDataGateway
{
    /// <summary>Searches active, non-excluded individual providers. Never throws; a failure is <see cref="NpiSearchOutcome.Succeeded"/> false.</summary>
    Task<NpiSearchOutcome> Search(NpiSearchCriteria criteria);

    /// <summary>
    /// Looks up exact NPIs in one call (at most <see cref="NpiDataGateway.MaxFindItems"/>). An NPI that is unknown, deactivated or
    /// excluded is simply absent from <see cref="NpiSearchOutcome.Items"/>. Never throws.
    /// </summary>
    Task<NpiSearchOutcome> Find(IReadOnlyCollection<string> npis);
}

/// <summary>
/// The only place that touches <c>Nullref.NpiData.ApiClient</c>. Everything it returns is our own shape
/// (<see cref="NpiSearchOutcome"/>), and nothing it does throws into the caller (standards.md section 22).
/// </summary>
/// <remarks>
/// <para>
/// <b>Named arguments only.</b> The generated <c>ProviderGetAsync(...)</c> search overload takes every query parameter
/// positionally, and that list changes whenever NpiData adds a filter (NpiData's own <c>AGENTS.md</c> says external callers
/// must use named arguments). The call below names all 59 parameters, none has a default, so adding a filter on NpiData's
/// side makes this file fail to compile (loudly, and in one place) instead of silently shifting arguments.
/// </para>
/// <para>
/// Fixed by this gateway, not by the caller: individuals only, active only, not HHS-OIG excluded, practice-location
/// address. A recruiter cannot source an excluded provider.
/// </para>
/// <para>
/// The client is optional in the constructor so a host without <c>NpiData:BaseUrl</c> still starts; every call then
/// returns a failure saying NpiData is not configured. Wire it in the host with <c>AddNpiDataClient(...)</c>.
/// </para>
/// </remarks>
[ScopedLifetime]
public class NpiDataGateway : LoggerContainer, INpiDataGateway
{
    /// <summary>NpiData's own page ceiling.</summary>
    public const int MaxPageSize = 100;

    /// <summary>Exact NPIs per <see cref="Find"/> call.</summary>
    public const int MaxFindItems = 50;

    private readonly Api.IProviderClient? _provider;

    public NpiDataGateway(ILoggerFactory loggerFactory, Api.NpiDataClient? client = null)
        : base(loggerFactory)
    {
        _provider = client?.Provider;
    }

    public async Task<NpiSearchOutcome> Search(NpiSearchCriteria criteria)
    {
        if (criteria is null) return NpiSearchOutcome.Failure("No search criteria were given.");
        if (_provider is null) return NpiSearchOutcome.Failure(NotConfiguredMessage);

        var pageSize = Math.Clamp(criteria.PageSize, 1, MaxPageSize);
        var pageNumber = Math.Max(1, criteria.PageNumber);

        try
        {
            var page = await _provider.ProviderGetAsync(
                npiFilter: null,
                lastName: Blank(criteria.LastName),
                firstName: Blank(criteria.FirstName),
                organizationName: null,
                entityTypeFilter: [Api.NpiEntityTypeConstants.Individual],
                credentialFilter: NullIfEmpty(criteria.Credentials),
                sexFilter: null,
                stateFilter: NullIfEmpty(criteria.States),
                city: Blank(criteria.City),
                postalCode: Blank(criteria.PostalCode),
                nearPostalCode: Blank(criteria.NearPostalCode),
                radiusMiles: criteria.RadiusMiles,
                addressType: Api.ProviderSearchAddressConstants.PracticeLocation,
                phone: null,
                taxonomyFilter: NullIfEmpty(criteria.Taxonomies),
                primaryTaxonomyOnly: criteria.PrimaryTaxonomyOnly,
                specialty: Blank(criteria.Specialty),
                licenseStateCode: null,
                licenseNumber: null,
                status: Api.ProviderStatusFilterConstants.Active,
                performsHcpcsFilter: null,
                prescribesInPartD: null,
                inShortageCountyFilter: null,
                inUnderservedCounty: null,
                medicareEnrolled: null,
                medicareOptedOut: null,
                isOpioidTreatmentProgram: null,
                medicareEnrollmentPending: null,
                canOrderAndRefer: null,
                exclusionStatus: Api.ExclusionFilterConstants.NotExcluded,
                enumerationDateFrom: null,
                enumerationDateTo: null,
                lastUpdateDateFrom: null,
                lastUpdateDateTo: null,
                includeOtherNames: false,
                includeSecondaryLocations: false,
                endpointTypeFilter: null,
                authorizedOfficialLastName: null,
                graduationYearFrom: null,
                graduationYearTo: null,
                medicalSchool: null,
                facilityCcnFilter: null,
                countyFipsFilter: null,
                groupPacId: null,
                offersTelehealth: null,
                acceptsMedicareAssignment: null,
                practiceAddressChangedWithinDays: null,
                minMedicareVolumePercentile: null,
                maxGroupSize: null,
                minBillingOrganizationCount: null,
                outOfStateLicenseWithinDays: null,
                minLicenseStateCount: null,
                medicareSpecialtyFilter: null,
                reassignsToNpi: null,
                pageNumber: pageNumber,
                pageSize: pageSize,
                order: null,
                search: Blank(criteria.Text));

            return ToOutcome(page, pageNumber, pageSize);
        }
        catch (Exception exception)
        {
            return Failure(exception, "search");
        }
    }

    public async Task<NpiSearchOutcome> Find(IReadOnlyCollection<string> npis)
    {
        if (npis is null || npis.Count == 0) return NpiSearchOutcome.Success([], 0, 1, 1);
        if (npis.Count > MaxFindItems) return NpiSearchOutcome.Failure($"At most {MaxFindItems} NPIs can be looked up at once.");
        if (_provider is null) return NpiSearchOutcome.Failure(NotConfiguredMessage);

        try
        {
            var page = await _provider.ProviderGetAsync(
                npiFilter: npis.ToList(),
                lastName: null,
                firstName: null,
                organizationName: null,
                entityTypeFilter: [Api.NpiEntityTypeConstants.Individual],
                credentialFilter: null,
                sexFilter: null,
                stateFilter: null,
                city: null,
                postalCode: null,
                nearPostalCode: null,
                radiusMiles: null,
                addressType: Api.ProviderSearchAddressConstants.PracticeLocation,
                phone: null,
                taxonomyFilter: null,
                primaryTaxonomyOnly: false,
                specialty: null,
                licenseStateCode: null,
                licenseNumber: null,
                status: Api.ProviderStatusFilterConstants.Active,
                performsHcpcsFilter: null,
                prescribesInPartD: null,
                inShortageCountyFilter: null,
                inUnderservedCounty: null,
                medicareEnrolled: null,
                medicareOptedOut: null,
                isOpioidTreatmentProgram: null,
                medicareEnrollmentPending: null,
                canOrderAndRefer: null,
                exclusionStatus: Api.ExclusionFilterConstants.NotExcluded,
                enumerationDateFrom: null,
                enumerationDateTo: null,
                lastUpdateDateFrom: null,
                lastUpdateDateTo: null,
                includeOtherNames: false,
                includeSecondaryLocations: false,
                endpointTypeFilter: null,
                authorizedOfficialLastName: null,
                graduationYearFrom: null,
                graduationYearTo: null,
                medicalSchool: null,
                facilityCcnFilter: null,
                countyFipsFilter: null,
                groupPacId: null,
                offersTelehealth: null,
                acceptsMedicareAssignment: null,
                practiceAddressChangedWithinDays: null,
                minMedicareVolumePercentile: null,
                maxGroupSize: null,
                minBillingOrganizationCount: null,
                outOfStateLicenseWithinDays: null,
                minLicenseStateCount: null,
                medicareSpecialtyFilter: null,
                reassignsToNpi: null,
                pageNumber: 1,
                pageSize: Math.Clamp(npis.Count, 1, MaxPageSize),
                order: null,
                search: null);

            return ToOutcome(page, 1, Math.Clamp(npis.Count, 1, MaxPageSize));
        }
        catch (Exception exception)
        {
            return Failure(exception, "lookup");
        }
    }

    internal const string NotConfiguredMessage = "NpiData is not configured for this environment, so provider search is unavailable.";

    private NpiSearchOutcome Failure(Exception exception, string what)
    {
        _logger.LogWarning(exception, "NpiData {What} failed.", what);

        return NpiSearchOutcome.Failure(exception is Api.ApiException api
            ? api.StatusCode switch
            {
                422 => "NpiData did not accept these search criteria. Check the ZIP code, the radius and the page number.",
                429 => "NpiData is limiting requests. Wait a minute and try again.",
                503 => "NpiData cannot run that search right now. Try again later.",
                _ => $"NpiData is unavailable right now (HTTP {api.StatusCode}). Try again later.",
            }
            : "NpiData could not be reached. Try again later.");
    }

    private static NpiSearchOutcome ToOutcome(Api.ProviderListModelPaginatedResponseModel? page, int pageNumber, int pageSize)
    {
        if (page is null) return NpiSearchOutcome.Failure("NpiData returned an empty response.");

        var items = (page.Items ?? []).Where(x => x is not null).Select(ToSummary).ToList();
        return NpiSearchOutcome.Success(items, page.TotalItems, pageNumber, pageSize);
    }

    // Strings are cut to our own column sizes here, so nothing a vendor sends can overflow a prospect or a response model.
    private static NpiProviderSummary ToSummary(Api.ProviderListModel item)
        => new()
        {
            Npi = Limit(item.Npi, DbEntity.Prospect.MaxLengthValues.Npi) ?? string.Empty,
            FirstName = Limit(item.FirstName, DbEntity.Prospect.MaxLengthValues.FirstName) ?? string.Empty,
            LastName = Limit(item.LastName, DbEntity.Prospect.MaxLengthValues.LastName) ?? string.Empty,
            Credential = Limit(item.Credential, DbEntity.Prospect.MaxLengthValues.Profession),
            PrimaryTaxonomyCode = Limit(item.PrimaryTaxonomyCode, DbEntity.Prospect.MaxLengthValues.TaxonomyCode),
            PrimaryTaxonomy = Limit(item.PrimaryTaxonomy, DbEntity.Prospect.MaxLengthValues.Specialty),
            PracticeCity = Limit(item.PracticeCity, DbEntity.Prospect.MaxLengthValues.City),
            PracticeState = Limit(item.PracticeState, DbEntity.Prospect.MaxLengthValues.StateCode),
            PracticePostalCode = Limit(item.PracticePostalCode, DbEntity.Prospect.MaxLengthValues.PostalCode),
            PracticePhone = Limit(item.PracticePhone, DbEntity.ContactPoint.MaxLengthValues.EnteredValue),
            DistanceMiles = item.DistanceMiles,
        };

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string? Limit(string? value, int max)
    {
        var trimmed = Blank(value);
        return trimmed is not null && trimmed.Length > max ? trimmed[..max] : trimmed;
    }

    private static List<string>? NullIfEmpty(IReadOnlyList<string>? values)
    {
        var kept = (values ?? []).Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim()).ToList();
        return kept.Count == 0 ? null : kept;
    }
}
