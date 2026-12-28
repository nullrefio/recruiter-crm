using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Authorization.Services;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Sourcing.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Sourcing.Utilities;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Sourcing.Services;

public interface ISavedSearchService
{
    /// <summary>The caller's own saved searches, by name.</summary>
    [QueryMethod]
    Task<ListItemsModel<SavedSearchModel>> Get();

    [QueryMethod("Find")]
    Task<SavedSearchModel> Get(Guid savedSearchId);

    [CommandMethod]
    Task<SavedSearchModel> Create(WriteSavedSearchModel model);

    [CommandMethod]
    Task<SavedSearchModel> Update(Guid savedSearchId, WriteSavedSearchModel model);

    [CommandMethod]
    Task Delete(Guid savedSearchId);

    /// <summary>Runs the saved search against NpiData (one page) and records when and how many it matched.</summary>
    [CommandMethod]
    Task<PaginatedResponseModel<SourcedProviderModel>> Run(Guid savedSearchId, SavedSearchRunModel model);
}

/// <summary>
/// A recruiter's named NpiData searches, for re-running. Private to their owner: another user's saved search is a 404.
/// </summary>
/// <remarks>
/// The criteria are stored as JSON text (<c>saved_search.criteria_json</c>) with the paging stripped, in the dedicated
/// serializer options of standards.md section 18 (camelCase, nulls dropped, enums as names). A row whose JSON no longer
/// reads is logged and shown as an empty search; it does not throw.
/// </remarks>
[ScopedLifetime]
public class SavedSearchService : ServiceBase, ISavedSearchService
{
    public const int MaxSavedSearchesPerUser = 25;

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly IAccessService _accessService;
    private readonly ISourcingService _sourcingService;

    public SavedSearchService(IServiceConfiguration serviceConfiguration, IAccessService accessService, ISourcingService sourcingService)
        : base(serviceConfiguration)
    {
        _accessService = accessService.ThrowIfArgumentNull();
        _sourcingService = sourcingService.ThrowIfArgumentNull();
    }

    public async Task<ListItemsModel<SavedSearchModel>> Get()
    {
        var caller = await _accessService.Require(PermissionConstants.SourceProspects);

        var entities = await _context.SavedSearch
            .AsNoTracking()
            .Where(x => x.OwnerUserId == caller.UserId)
            .OrderBy(x => x.Name)
            .ToListAsync();

        return entities.Select(x => x.ToModel(Deserialize(x))).ToListModel();
    }

    public async Task<SavedSearchModel> Get(Guid savedSearchId)
    {
        var caller = await _accessService.Require(PermissionConstants.SourceProspects);
        var entity = await LoadOwned(caller.UserId, savedSearchId, track: false);
        return entity.ToModel(Deserialize(entity));
    }

    public async Task<SavedSearchModel> Create(WriteSavedSearchModel model)
    {
        model.Validate();

        var caller = await _accessService.Require(PermissionConstants.SourceProspects);

        var count = await _context.SavedSearch.AsNoTracking().CountAsync(x => x.OwnerUserId == caller.UserId);
        if (count >= MaxSavedSearchesPerUser)
            throw ModelErrorCollection.ThrowError($"You can keep up to {MaxSavedSearchesPerUser} saved searches. Delete one to add another.");

        var criteria = model.Query.ToStoredCriteria();
        var entity = new DbEntity.SavedSearch
        {
            OwnerUserId = caller.UserId,
            Name = model.Name,
            CriteriaJson = Serialize(criteria),
        };
        _context.SavedSearch.Add(entity);
        await _context.SaveChangesAsync();

        return entity.ToModel(criteria);
    }

    public async Task<SavedSearchModel> Update(Guid savedSearchId, WriteSavedSearchModel model)
    {
        model.Validate();

        var caller = await _accessService.Require(PermissionConstants.SourceProspects);
        var entity = await LoadOwned(caller.UserId, savedSearchId, track: true);

        var criteria = model.Query.ToStoredCriteria();
        entity.Name = model.Name;
        entity.CriteriaJson = Serialize(criteria);
        // The old count describes a different question now.
        entity.LastRunTimestamp = null;
        entity.LastResultCount = null;
        await _context.SaveChangesAsync();

        return entity.ToModel(criteria);
    }

    public async Task Delete(Guid savedSearchId)
    {
        var caller = await _accessService.Require(PermissionConstants.SourceProspects);
        var entity = await LoadOwned(caller.UserId, savedSearchId, track: true);

        _context.SavedSearch.Remove(entity);
        await _context.SaveChangesAsync();
    }

    public async Task<PaginatedResponseModel<SourcedProviderModel>> Run(Guid savedSearchId, SavedSearchRunModel model)
    {
        model.Validate();

        var caller = await _accessService.Require(PermissionConstants.SourceProspects);
        var entity = await LoadOwned(caller.UserId, savedSearchId, track: true);

        var query = Deserialize(entity).ForPage(model.PageNumber, model.PageSize);
        var results = await _sourcingService.Search(query);

        entity.LastRunTimestamp = _dateService.CurrentDate;
        entity.LastResultCount = results.TotalItems;
        await _context.SaveChangesAsync();

        return results;
    }

    private async Task<DbEntity.SavedSearch> LoadOwned(Guid ownerUserId, Guid savedSearchId, bool track)
    {
        // Scoped by owner in the predicate, not checked afterwards: a saved search that is not yours is indistinguishable from
        // one that does not exist, which is the right answer.
        var query = track ? _context.SavedSearch : _context.SavedSearch.AsNoTracking();
        return await query
            .FirstOrDefaultAsync(x => x.Id == savedSearchId && x.OwnerUserId == ownerUserId)
            .ThrowIfNotFoundAsync(nameof(_context.SavedSearch));
    }

    private static string Serialize(SourcingSearchQueryModel criteria)
        => JsonSerializer.Serialize(criteria, SerializerOptions);

    private SourcingSearchQueryModel Deserialize(DbEntity.SavedSearch entity)
    {
        try
        {
            return JsonSerializer.Deserialize<SourcingSearchQueryModel>(entity.CriteriaJson, SerializerOptions) ?? new SourcingSearchQueryModel();
        }
        catch (JsonException exception)
        {
            _logger.LogWarning(exception, "Saved search {SavedSearchId} has criteria that no longer read; showing it empty.", entity.Id);
            return new SourcingSearchQueryModel();
        }
    }
}
