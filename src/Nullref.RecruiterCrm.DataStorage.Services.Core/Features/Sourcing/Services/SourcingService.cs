using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Authorization.Services;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Sourcing.Gateway;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Sourcing.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Sourcing.Utilities;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Sourcing.Services;

public interface ISourcingService
{
    /// <summary>Searches NpiData for clinicians. Each hit says whether it is already a prospect.</summary>
    [QueryMethod]
    Task<PaginatedResponseModel<SourcedProviderModel>> Search(SourcingSearchQueryModel query);

    /// <summary>Adds the selected NPIs as prospects owned by the caller, skipping NPIs that already exist.</summary>
    [CommandMethod]
    Task<ListItemsModel<SourcedProspectResultModel>> Add(AddSourcedProspectsModel model);
}

/// <summary>
/// Finding clinicians in NpiData and turning the chosen ones into prospects.
/// </summary>
/// <remarks>
/// <para>
/// <b>De-duplication is by NPI, across all owners.</b> NPI is unique on <c>prospect</c>, so a clinician one recruiter already
/// sourced cannot be sourced again by another; the result says "already a prospect" and gives the existing id only if the
/// caller may see it. A concurrent insert of the same NPI would hit the unique index and surface as a database error;
/// that race is not handled.
/// </para>
/// <para>
/// <b>The server re-reads every selected NPI from NpiData.</b> The request carries NPIs only, so names, location and phone
/// cannot be forged. If NpiData is down, nothing is added (an outage is an error, not a silent skip).
/// </para>
/// <para>
/// <b>What NPPES does not give us:</b> no personal email and no mobile number (decision D6). A new prospect therefore has no
/// contact point unless the recruiter chose to import the practice phone, which becomes a contact point of kind
/// <c>Practice</c>, source <c>Nppes</c> (the "practice line"), never primary, never textable.
/// </para>
/// </remarks>
[ScopedLifetime]
public class SourcingService : ServiceBase, ISourcingService
{
    private readonly IAccessService _accessService;
    private readonly INpiDataGateway _gateway;

    public SourcingService(IServiceConfiguration serviceConfiguration, IAccessService accessService, INpiDataGateway gateway)
        : base(serviceConfiguration)
    {
        _accessService = accessService.ThrowIfArgumentNull();
        _gateway = gateway.ThrowIfArgumentNull();
    }

    public async Task<PaginatedResponseModel<SourcedProviderModel>> Search(SourcingSearchQueryModel query)
    {
        query.Validate();

        var caller = await _accessService.Require(PermissionConstants.SourceProspects);

        var outcome = await _gateway.Search(query.ToCriteria());
        if (!outcome.Succeeded)
            throw ModelErrorCollection.ThrowError(outcome.Message ?? "NpiData is unavailable.");

        var npis = outcome.Items.Select(x => x.Npi).Where(x => x.Length > 0).Distinct().ToList();

        // One batch for the whole page, never a query per row (standards.md section 11).
        var existing = npis.Count == 0
            ? []
            : await _context.Prospect.AsNoTracking()
                .Where(x => x.Npi != null && npis.Contains(x.Npi))
                .Select(x => new { x.Id, Npi = x.Npi! })
                .ToListAsync();

        var visibleIds = npis.Count == 0
            ? new HashSet<Guid>()
            : (await _accessService.VisibleProspects(caller).AsNoTracking()
                .Where(x => x.Npi != null && npis.Contains(x.Npi))
                .Select(x => x.Id)
                .ToListAsync()).ToHashSet();

        var existingByNpi = existing.ToDictionary(x => x.Npi, x => x.Id);

        return new PaginatedResponseModel<SourcedProviderModel>
        {
            Items = outcome.Items
                .Select(x =>
                {
                    var isProspect = existingByNpi.TryGetValue(x.Npi, out var existingId);
                    return x.ToModel(isProspect && visibleIds.Contains(existingId) ? existingId : null, isProspect);
                })
                .ToList(),
            TotalItems = outcome.TotalItems,
            PageNumber = query.PageNumber,
            PageSize = query.PageSize,
            Search = query.Search,
        };
    }

    public async Task<ListItemsModel<SourcedProspectResultModel>> Add(AddSourcedProspectsModel model)
    {
        model.Validate();

        var caller = await _accessService.Require(PermissionConstants.SourceProspects);
        var now = _dateService.CurrentDate;

        var npis = model.NpiList.Select(x => x.Trim()).Distinct().ToList();

        if (model.BrandId is { } brandId)
        {
            var brand = _serviceConfiguration.BrandResolver.Resolve(brandId).ThrowIfNotFound(nameof(_context.Brand));
            if (!brand.IsActive)
                throw ModelErrorCollection.ThrowError("That brand is no longer active.");
        }

        var existing = (await _context.Prospect.AsNoTracking()
                .Where(x => x.Npi != null && npis.Contains(x.Npi))
                .Select(x => new { x.Id, Npi = x.Npi! })
                .ToListAsync())
            .ToDictionary(x => x.Npi, x => x.Id);

        var visibleIds = existing.Count == 0
            ? new HashSet<Guid>()
            : (await _accessService.VisibleProspects(caller).AsNoTracking()
                .Where(x => x.Npi != null && npis.Contains(x.Npi))
                .Select(x => x.Id)
                .ToListAsync()).ToHashSet();

        var toFetch = npis.Where(x => !existing.ContainsKey(x)).ToList();
        var found = new Dictionary<string, NpiProviderSummary>();
        if (toFetch.Count > 0)
        {
            var outcome = await _gateway.Find(toFetch);
            if (!outcome.Succeeded)
                throw ModelErrorCollection.ThrowError(outcome.Message ?? "NpiData is unavailable.");

            foreach (var item in outcome.Items)
                found.TryAdd(item.Npi, item);
        }

        var results = new List<SourcedProspectResultModel>(npis.Count);
        foreach (var npi in npis)
        {
            if (existing.TryGetValue(npi, out var existingId))
            {
                results.Add(Result(npi, false, visibleIds.Contains(existingId) ? existingId : null, "Already a prospect."));
                continue;
            }

            if (!found.TryGetValue(npi, out var provider))
            {
                results.Add(Result(npi, false, null, "Not found among active providers in NpiData."));
                continue;
            }

            if (string.IsNullOrWhiteSpace(provider.LastName))
            {
                results.Add(Result(npi, false, null, "NpiData has no name for this provider."));
                continue;
            }

            var prospect = provider.ToProspect(caller.UserId, model.BrandId, now);
            prospect.TruncateToMaxLength(false);
            _context.Prospect.Add(prospect);

            if (model.ImportPracticePhone && provider.ToPracticeLine(prospect.Id) is { } practiceLine)
                _context.ContactPoint.Add(practiceLine);

            results.Add(Result(npi, true, prospect.Id, "Added."));
        }

        await _context.SaveChangesAsync();

        return results.ToListModel();
    }

    private static SourcedProspectResultModel Result(string npi, bool added, Guid? prospectId, string message)
        => new()
        {
            Npi = npi,
            Added = added,
            ProspectId = prospectId,
            Message = message,
        };
}
