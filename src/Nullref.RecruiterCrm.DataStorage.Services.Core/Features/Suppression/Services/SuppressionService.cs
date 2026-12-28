using Nullref.Common.ModelBases.Exceptions;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Authorization.Services;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Suppression.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Suppression.Utilities;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Suppression.Services;

public interface ISuppressionService
{
    [QueryMethod]
    Task<PaginatedResponseModel<SuppressionModel>> Get(SuppressionListQueryModel query);

    [CommandMethod]
    Task<SuppressionModel> Create(CreateSuppressionModel model);

    [CommandMethod]
    Task Delete(Guid suppressionId);
}

/// <summary>
/// The global do-not-contact list (decisions D4, D5). Administrators only.
/// </summary>
/// <remarks>
/// <para>
/// Entries are keyed by <b>type and normalised value</b>, not by prospect, so a number stays blocked when the same person is
/// sourced again under a new prospect. A phone suppression blocks every phone channel; an email suppression blocks email.
/// </para>
/// <para>
/// <b>Removing an entry needs <see cref="PermissionConstants.ManageSettings"/> as well as
/// <see cref="PermissionConstants.ManageSuppression"/>.</b> Today only the Admin role holds both, so the second check changes nothing;
/// it is there so that a role later given the right to add entries does not silently get the right to lift them.
/// Lifting an entry does not restore consent: the gate still needs a granted consent record.
/// </para>
/// <para>
/// Entries are added by the system as well (the prospect service when a prospect becomes Do not contact; later the STOP,
/// unsubscribe and bounce handlers). Those paths write rows directly, with no caller.
/// </para>
/// </remarks>
[ScopedLifetime]
public class SuppressionService : ServiceBase, ISuppressionService
{
    private readonly IAccessService _accessService;

    public SuppressionService(IServiceConfiguration serviceConfiguration, IAccessService accessService)
        : base(serviceConfiguration)
    {
        _accessService = accessService.ThrowIfArgumentNull();
    }

    public async Task<PaginatedResponseModel<SuppressionModel>> Get(SuppressionListQueryModel query)
    {
        query.Validate();

        await _accessService.Require(PermissionConstants.ManageSuppression);

        return await _context.Suppression
            .AsNoTracking()
            .WhereAnyMatch(query.TypeFilter, x => x.Type)
            .WhereAnyMatch(query.ReasonFilter, x => x.Reason)
            .WhereSearchCi(query.Search, x => x.NormalizedValue)
            .Mapper(query, x => x.ToModel())
            .ApplySort()
            .ToPagedModel();
    }

    public async Task<SuppressionModel> Create(CreateSuppressionModel model)
    {
        model.Validate();

        var caller = await _accessService.Require(PermissionConstants.ManageSuppression);

        if (!ContactValueNormalizer.TryNormalize(model.Type, model.Value, out var value))
            throw ModelErrorCollection.ThrowError(model.Type == ContactPointTypeConstants.Email
                ? "That is not a usable email address."
                : "That is not a usable phone number. Include the area code.");

        if (model.ProspectId is { } prospectId)
            await _accessService.ReadProspect(caller, prospectId);

        await _context.Suppression
            .AnyAsync(x => x.Type == model.Type && x.NormalizedValue == value)
            .ThrowIfExistsAsync("That address or number is already on the do-not-contact list.");

        var entity = new DbEntity.Suppression
        {
            Type = model.Type,
            NormalizedValue = value,
            Reason = model.Reason,
            Detail = model.Detail,
            ProspectId = model.ProspectId,
            AddedByUserId = caller.UserId,
        };
        _context.Suppression.Add(entity);
        await _context.SaveChangesAsync();

        return entity.ToModel();
    }

    public async Task Delete(Guid suppressionId)
    {
        var caller = await _accessService.Require(PermissionConstants.ManageSuppression);
        if (!caller.Has(PermissionConstants.ManageSettings))
            throw new ForbiddenException();

        var entity = await _context.Suppression
            .FirstOrDefaultAsync(x => x.Id == suppressionId)
            .ThrowIfNotFoundAsync(nameof(_context.Suppression));

        _context.Suppression.Remove(entity);
        await _context.SaveChangesAsync();
    }
}
