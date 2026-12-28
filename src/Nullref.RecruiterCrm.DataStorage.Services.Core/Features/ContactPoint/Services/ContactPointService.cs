using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Authorization.Services;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.ContactPoint.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.ContactPoint.Utilities;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.ContactPoint.Services;

public interface IContactPointService
{
    /// <summary>A prospect's emails and phone numbers, primary first, each flagged when its value is suppressed.</summary>
    [QueryMethod]
    Task<ListItemsModel<ContactPointModel>> Get(Guid prospectId);

    [CommandMethod]
    Task<ContactPointModel> Create(Guid prospectId, CreateContactPointModel model);

    [CommandMethod]
    Task<ContactPointModel> Update(Guid prospectId, Guid contactPointId, UpdateContactPointModel model);
}

/// <summary>
/// Emails and phone numbers of prospects.
/// </summary>
/// <remarks>
/// <para>
/// <b>Values are normalised on the way in</b> (<see cref="ContactValueNormalizer"/>), and a value that cannot be normalised is
/// refused. Consent, suppression and the gate all compare the normalised form exactly.
/// </para>
/// <para>
/// <b>A contact point is never deleted.</b> Consent records and sent messages point at it, and a deleted number could be
/// re-added without its history. A bad point is marked inactive.
/// </para>
/// <para>
/// <b>Primary is per prospect and type.</b> The first point of a type becomes primary; making another primary clears the
/// previous one in the same save. The gate prefers a personal point over a practice line whatever the primary flag says.
/// </para>
/// <para>
/// Adding a value that is already suppressed is allowed (the recruiter should see it listed) and is flagged; it is never contacted.
/// </para>
/// </remarks>
[ScopedLifetime]
public class ContactPointService : ServiceBase, IContactPointService
{
    private readonly IAccessService _accessService;

    public ContactPointService(IServiceConfiguration serviceConfiguration, IAccessService accessService)
        : base(serviceConfiguration)
    {
        _accessService = accessService.ThrowIfArgumentNull();
    }

    public async Task<ListItemsModel<ContactPointModel>> Get(Guid prospectId)
    {
        var caller = await _accessService.GetCaller();
        await _accessService.ReadProspect(caller, prospectId);

        var points = await _context.ContactPoint
            .AsNoTracking()
            .Where(x => x.ProspectId == prospectId)
            .ToListAsync();

        var suppressed = await GetSuppressed(points);

        return points
            .OrderBy(x => x.Type)
            .ThenByDescending(x => x.IsPrimary)
            .ThenBy(x => x.CreatedTimestamp)
            .ThenBy(x => x.Id)
            .Select(x => x.ToModel(suppressed.Contains((x.Type, x.Value))))
            .ToListModel();
    }

    public async Task<ContactPointModel> Create(Guid prospectId, CreateContactPointModel model)
    {
        model.Validate();

        var caller = await _accessService.Require(PermissionConstants.EditProspects);
        await _accessService.ReadProspect(caller, prospectId);

        if (!ContactValueNormalizer.TryNormalize(model.Type, model.Value, out var value))
            throw ModelErrorCollection.ThrowError(model.Type == ContactPointTypeConstants.Email
                ? "That is not a usable email address."
                : "That is not a usable phone number. Include the area code.");

        await _context.ContactPoint
            .AnyAsync(x => x.ProspectId == prospectId && x.Type == model.Type && x.Value == value)
            .ThrowIfExistsAsync("That contact point is already on this prospect.");

        var sameType = await _context.ContactPoint
            .Where(x => x.ProspectId == prospectId && x.Type == model.Type)
            .ToListAsync();

        var makePrimary = model.IsPrimary || !sameType.Any(x => x.IsPrimary && x.IsActive);
        if (makePrimary)
        {
            foreach (var other in sameType.Where(x => x.IsPrimary))
                other.IsPrimary = false;
        }

        var entity = new DbEntity.ContactPoint
        {
            ProspectId = prospectId,
            Type = model.Type,
            Kind = model.Kind,
            Value = value,
            EnteredValue = model.Value,
            Source = model.Source,
            IsVerified = false,
            IsPrimary = makePrimary,
            IsActive = true,
        };
        _context.ContactPoint.Add(entity);

        await _context.SaveChangesAsync();

        var suppressed = await GetSuppressed([entity]);
        return entity.ToModel(suppressed.Contains((entity.Type, entity.Value)));
    }

    public async Task<ContactPointModel> Update(Guid prospectId, Guid contactPointId, UpdateContactPointModel model)
    {
        model.Validate();

        var caller = await _accessService.Require(PermissionConstants.EditProspects);
        await _accessService.ReadProspect(caller, prospectId);

        var entity = await _context.ContactPoint
            .FirstOrDefaultAsync(x => x.Id == contactPointId && x.ProspectId == prospectId)
            .ThrowIfNotFoundAsync(nameof(_context.ContactPoint));

        if (model.IsPrimary && !entity.IsPrimary)
        {
            var others = await _context.ContactPoint
                .Where(x => x.ProspectId == prospectId && x.Type == entity.Type && x.IsPrimary && x.Id != entity.Id)
                .ToListAsync();
            foreach (var other in others)
                other.IsPrimary = false;
        }

        entity.Kind = model.Kind;
        entity.IsPrimary = model.IsPrimary;
        entity.IsActive = model.IsActive;

        if (model.IsVerified && !entity.IsVerified)
            entity.VerifiedTimestamp = _dateService.CurrentDate;
        else if (!model.IsVerified)
            entity.VerifiedTimestamp = null;
        entity.IsVerified = model.IsVerified;

        await _context.SaveChangesAsync();

        var suppressed = await GetSuppressed([entity]);
        return entity.ToModel(suppressed.Contains((entity.Type, entity.Value)));
    }

    /// <summary>One batch for all the points: which (type, value) pairs are on the suppression list.</summary>
    private async Task<HashSet<(ContactPointTypeConstants Type, string Value)>> GetSuppressed(IReadOnlyCollection<DbEntity.ContactPoint> points)
    {
        var values = points.Select(x => x.Value).Distinct().ToList();
        if (values.Count == 0)
            return [];

        var rows = await _context.Suppression
            .AsNoTracking()
            .Where(x => values.Contains(x.NormalizedValue))
            .Select(x => new { x.Type, x.NormalizedValue })
            .ToListAsync();

        return rows.Select(x => (x.Type, x.NormalizedValue)).ToHashSet();
    }
}
