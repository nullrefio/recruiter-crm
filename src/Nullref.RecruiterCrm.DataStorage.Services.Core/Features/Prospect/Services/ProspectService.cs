using Nullref.Common.ModelBases.Exceptions;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Authorization.Services;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Authorization.Utilities;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.ContactGate.Services;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.ContactPoint.Services;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Prospect.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Prospect.Utilities;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Prospect.Services;

public interface IProspectService
{
    /// <summary>The prospects the caller may see, filtered, searched and sorted.</summary>
    [QueryMethod]
    Task<PaginatedResponseModel<ProspectListModel>> Get(ProspectListQueryModel query);

    /// <summary>One prospect with their contact points. A prospect outside the caller's scope is a 404.</summary>
    [QueryMethod("Find")]
    Task<ProspectModel> Get(Guid prospectId);

    [CommandMethod]
    Task<ProspectModel> Create(CreateProspectModel model);

    [CommandMethod]
    Task<ProspectModel> Update(Guid prospectId, UpdateProspectModel model);

    [CommandMethod]
    Task<ProspectModel> ChangeStage(Guid prospectId, ChangeProspectStageModel model);

    /// <summary>Gives a prospect to another recruiter. Team leads within their team, admins anywhere.</summary>
    [CommandMethod]
    Task<ProspectModel> Reassign(Guid prospectId, ReassignProspectModel model);

    /// <summary>What the contact gate says about the prospect on each channel right now.</summary>
    [QueryMethod]
    Task<ProspectContactabilityModel> GetContactability(Guid prospectId);
}

/// <summary>
/// Prospects: the list, one prospect, create, edit, stage, reassign.
/// </summary>
/// <remarks>
/// <para>
/// <b>Row scope comes from <see cref="IAccessService.VisibleProspects"/></b> for every read and write: a recruiter sees their
/// own, a team lead the team's, an admin all. A prospect outside the scope is a 404, never a 403, so ids cannot be probed.
/// A filter from the client can only narrow the scope.
/// </para>
/// <para>
/// <b>Stage changes.</b> Any stage can be set by hand except <c>HandedOff</c>, which belongs to the hand-off (step 11), and a
/// handed-off prospect's stage is not changed by hand. <b>Moving to Do not contact also puts every contact point of the
/// prospect on the suppression list in the same save</b>, so the block follows the person if they are sourced again.
/// <b>Moving out of Do not contact needs <see cref="PermissionConstants.ManageSuppression"/></b> (admins) and does not lift those
/// suppressions: an admin removes them separately, and consent must be recorded afresh.
/// </para>
/// <para>
/// <b>Owner.</b> A new prospect belongs to its creator. Assigning someone else, on create or later, needs the team or all
/// view permission (team lead, admin); a team lead can only assign within their team; the new owner must be an active user who
/// is not a viewer.
/// </para>
/// <para>
/// <b>The contact points on <c>Find</c></b> come from <see cref="IContactPointService"/> so they carry the suppression flag;
/// that service repeats the visibility check, which costs a second seat read and keeps one rule in one place.
/// </para>
/// </remarks>
[ScopedLifetime]
public class ProspectService : ServiceBase, IProspectService
{
    private readonly IAccessService _accessService;
    private readonly IContactGateService _contactGateService;
    private readonly IContactPointService _contactPointService;

    public ProspectService(
        IServiceConfiguration serviceConfiguration,
        IAccessService accessService,
        IContactGateService contactGateService,
        IContactPointService contactPointService)
        : base(serviceConfiguration)
    {
        _accessService = accessService.ThrowIfArgumentNull();
        _contactGateService = contactGateService.ThrowIfArgumentNull();
        _contactPointService = contactPointService.ThrowIfArgumentNull();
    }

    public async Task<PaginatedResponseModel<ProspectListModel>> Get(ProspectListQueryModel query)
    {
        query.Validate();

        var caller = await _accessService.GetCaller();

        return await _accessService.VisibleProspects(caller)
            .AsNoTracking()
            .WithProspectIncludes()
            .WhereAnyMatch(query.StageFilter, x => x.Stage)
            .WhereAnyMatch(query.OwnerFilter, x => x.OwnerUserId)
            .WhereAnyMatch(query.StateFilter, x => x.StateCode)
            .WhereSearchCi(query.Search, x => x.FirstName, x => x.LastName)
            .Mapper(query, x => x.ToListModel())
            .ApplySort()
            .ToPagedModel();
    }

    public async Task<ProspectModel> Get(Guid prospectId)
    {
        var caller = await _accessService.GetCaller();
        var model = await Read(caller, prospectId);
        model.ContactPoints = (await _contactPointService.Get(prospectId)).Items.ToList();
        return model;
    }

    public async Task<ProspectModel> Create(CreateProspectModel model)
    {
        model.Validate();

        var caller = await _accessService.Require(PermissionConstants.EditProspects);

        var ownerId = await ResolveOwner(caller, model.OwnerUserId);

        if (model.BrandId is { } brandId)
            ThrowIfBrandUnusable(brandId);

        if (!string.IsNullOrWhiteSpace(model.Npi))
            await _context.Prospect
                .AsNoTracking()
                .AnyAsync(x => x.Npi == model.Npi)
                .ThrowIfExistsAsync("A prospect with that NPI already exists.");

        var entity = new DbEntity.Prospect
        {
            Npi = string.IsNullOrWhiteSpace(model.Npi) ? null : model.Npi,
            OwnerUserId = ownerId,
            Stage = ProspectStageConstants.New,
            StageChangedTimestamp = _dateService.CurrentDate,
        };
        model.ApplyTo(entity);
        _context.Prospect.Add(entity);

        await _context.SaveChangesAsync();

        return await Read(caller, entity.Id);
    }

    public async Task<ProspectModel> Update(Guid prospectId, UpdateProspectModel model)
    {
        model.Validate();

        var caller = await _accessService.Require(PermissionConstants.EditProspects);
        var entity = await _accessService.LoadProspect(caller, prospectId);

        if (model.BrandId is { } brandId && brandId != entity.BrandId)
            ThrowIfBrandUnusable(brandId);

        model.ApplyTo(entity);
        await _context.SaveChangesAsync();

        return await Read(caller, prospectId);
    }

    public async Task<ProspectModel> ChangeStage(Guid prospectId, ChangeProspectStageModel model)
    {
        model.Validate();

        var caller = await _accessService.Require(PermissionConstants.EditProspects);
        var entity = await _accessService.LoadProspect(caller, prospectId);

        if (entity.Stage == model.Stage)
            return await Read(caller, prospectId);

        if (model.Stage == ProspectStageConstants.HandedOff)
            throw ModelErrorCollection.ThrowError("A prospect becomes handed off through the hand-off, not by changing the stage.");

        if (entity.Stage == ProspectStageConstants.HandedOff)
            throw ModelErrorCollection.ThrowError("A handed-off prospect's stage is managed by the hand-off.");

        if (entity.Stage == ProspectStageConstants.DoNotContact && !caller.Has(PermissionConstants.ManageSuppression))
            throw new ForbiddenException();

        var now = _dateService.CurrentDate;

        if (model.Stage == ProspectStageConstants.DoNotContact)
            await SuppressContactPoints(entity, caller, model.Reason);

        entity.Stage = model.Stage;
        entity.StageChangedTimestamp = now;

        // The stage and the suppressions are saved together or not at all.
        await _context.SaveChangesAsync();

        return await Read(caller, prospectId);
    }

    public async Task<ProspectModel> Reassign(Guid prospectId, ReassignProspectModel model)
    {
        model.Validate();

        var caller = await _accessService.Require(PermissionConstants.EditProspects);
        var entity = await _accessService.LoadProspect(caller, prospectId);

        if (!caller.Has(PermissionConstants.ViewTeamProspects) && !caller.Has(PermissionConstants.ViewAllProspects))
            throw new ForbiddenException();

        entity.OwnerUserId = await ResolveOwner(caller, model.OwnerUserId);
        await _context.SaveChangesAsync();

        return await Read(caller, prospectId);
    }

    public async Task<ProspectContactabilityModel> GetContactability(Guid prospectId)
    {
        var caller = await _accessService.GetCaller();
        await _accessService.ReadProspect(caller, prospectId);

        return new ProspectContactabilityModel
        {
            ProspectId = prospectId,
            Sms = await _contactGateService.CanContact(prospectId, ChannelConstants.Sms),
            Email = await _contactGateService.CanContact(prospectId, ChannelConstants.Email),
        };
    }

    private async Task<ProspectModel> Read(CallerSeat caller, Guid prospectId)
    {
        var entity = await _accessService.VisibleProspects(caller)
            .AsNoTracking()
            .WithProspectIncludes()
            .FirstOrDefaultAsync(x => x.Id == prospectId)
            .ThrowIfNotFoundAsync(nameof(_context.Prospect));

        return entity.ToModel();
    }

    /// <summary>
    /// The user a prospect should belong to. The caller themself always works; anyone else needs the team or all view
    /// permission, and a team lead is limited to their own team.
    /// </summary>
    private async Task<Guid> ResolveOwner(CallerSeat caller, Guid? ownerUserId)
    {
        if (ownerUserId is null || ownerUserId == caller.UserId)
            return caller.UserId;

        var canAssign = caller.Has(PermissionConstants.ViewTeamProspects) || caller.Has(PermissionConstants.ViewAllProspects);
        if (!canAssign)
            throw new ForbiddenException();

        var target = await _context.AppUser
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == ownerUserId)
            .ThrowIfNotFoundAsync(nameof(_context.AppUser));

        if (!target.IsActive || target.Role is UserRoleConstants.Viewer or UserRoleConstants.Unknown)
            throw ModelErrorCollection.ThrowError("That user cannot own prospects.");

        if (!caller.Has(PermissionConstants.ViewAllProspects) && (caller.TeamId is null || target.TeamId != caller.TeamId))
            throw ModelErrorCollection.ThrowError("Prospects can only be assigned to someone on your team.");

        return target.Id;
    }

    private void ThrowIfBrandUnusable(Guid brandId)
    {
        var brand = _serviceConfiguration.BrandResolver.Resolve(brandId).ThrowIfNotFound(nameof(_context.Brand));
        if (!brand.IsActive)
            throw ModelErrorCollection.ThrowError("That brand is no longer active.");
    }

    /// <summary>
    /// Adds a suppression for every contact point of the prospect that is not already suppressed (active or not: a number
    /// that bounced today may be reactivated tomorrow). Added to the context only; the caller saves.
    /// </summary>
    private async Task SuppressContactPoints(DbEntity.Prospect prospect, CallerSeat caller, string? reason)
    {
        var points = await _context.ContactPoint
            .AsNoTracking()
            .Where(x => x.ProspectId == prospect.Id)
            .Select(x => new { x.Type, x.Value })
            .ToListAsync();

        if (points.Count == 0)
            return;

        var values = points.Select(x => x.Value).Distinct().ToList();
        var already = (await _context.Suppression
                .AsNoTracking()
                .Where(x => values.Contains(x.NormalizedValue))
                .Select(x => new { x.Type, x.NormalizedValue })
                .ToListAsync())
            .Select(x => (x.Type, x.NormalizedValue))
            .ToHashSet();

        foreach (var point in points.Distinct())
        {
            if (already.Contains((point.Type, point.Value)))
                continue;

            _context.Suppression.Add(new DbEntity.Suppression
            {
                Type = point.Type,
                NormalizedValue = point.Value,
                Reason = SuppressionReasonConstants.Manual,
                Detail = string.IsNullOrWhiteSpace(reason) ? "Prospect marked do not contact." : reason,
                ProspectId = prospect.Id,
                AddedByUserId = caller.UserId,
            });
        }
    }
}
