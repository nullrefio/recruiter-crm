using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Authorization.Services;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Consent.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Consent.Utilities;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Consent.Services;

public interface IConsentService
{
    /// <summary>Every consent event for a prospect, newest first, withdrawn ones included.</summary>
    [QueryMethod]
    Task<ListItemsModel<ConsentModel>> Get(Guid prospectId);

    [CommandMethod]
    Task<ConsentModel> Record(Guid prospectId, RecordConsentModel model);

    [CommandMethod]
    Task<ConsentModel> Withdraw(Guid prospectId, Guid consentId, WithdrawConsentModel model);
}

/// <summary>
/// Recording and withdrawing consent (decision D4). Consent belongs to one contact point on one channel.
/// </summary>
/// <remarks>
/// <para>
/// <b>Rows are never deleted or overwritten.</b> A withdrawal stamps the same row (<c>WithdrawnTimestamp</c>, status, reason),
/// so who agreed to what wording and when, and when they stopped, survives. A fresh grant after a withdrawal is a new row.
/// </para>
/// <para>
/// <b>What is refused at the door:</b> the channel must fit the contact point (SMS needs a phone, email an email); no SMS
/// consent on a practice line (it would never be used and records a consent that was not given by a person); a suppressed
/// value; a prospect in the Do not contact stage; an inactive point; and a second active grant for the same point and channel.
/// Withdrawal is always allowed.
/// </para>
/// <para>
/// <b>The timestamp is when it was recorded</b>, not when the prospect agreed; the model carries no back-dating. Put the
/// real date in the evidence reference if the two differ.
/// </para>
/// </remarks>
[ScopedLifetime]
public class ConsentService : ServiceBase, IConsentService
{
    private readonly IAccessService _accessService;

    public ConsentService(IServiceConfiguration serviceConfiguration, IAccessService accessService)
        : base(serviceConfiguration)
    {
        _accessService = accessService.ThrowIfArgumentNull();
    }

    public async Task<ListItemsModel<ConsentModel>> Get(Guid prospectId)
    {
        var caller = await _accessService.GetCaller();
        await _accessService.ReadProspect(caller, prospectId);

        var records = await _context.ConsentRecord
            .AsNoTracking()
            .Where(x => x.ProspectId == prospectId)
            .ToListAsync();

        return records
            .OrderByDescending(x => x.ConsentTimestamp)
            .ThenBy(x => x.Id)
            .Select(x => x.ToModel())
            .ToListModel();
    }

    public async Task<ConsentModel> Record(Guid prospectId, RecordConsentModel model)
    {
        model.Validate();

        var caller = await _accessService.Require(PermissionConstants.ManageConsent);
        var prospect = await _accessService.ReadProspect(caller, prospectId);

        if (prospect.Stage == ProspectStageConstants.DoNotContact)
            throw ModelErrorCollection.ThrowError("This prospect is marked do not contact, so consent cannot be recorded.");

        var point = await _context.ContactPoint
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == model.ContactPointId && x.ProspectId == prospectId)
            .ThrowIfNotFoundAsync(nameof(_context.ContactPoint));

        var expectedType = model.Channel == ChannelConstants.Sms ? ContactPointTypeConstants.Phone : ContactPointTypeConstants.Email;
        if (point.Type != expectedType)
            throw ModelErrorCollection.ThrowError(model.Channel == ChannelConstants.Sms
                ? "Text message consent needs a phone number."
                : "Email consent needs an email address.");

        if (model.Channel == ChannelConstants.Sms && point.Kind == ContactPointKindConstants.Practice)
            throw ModelErrorCollection.ThrowError("A practice line is never texted, so text message consent cannot be recorded for it.");

        if (!point.IsActive)
            throw ModelErrorCollection.ThrowError("This contact point is marked inactive.");

        var suppressed = await _context.Suppression
            .AsNoTracking()
            .AnyAsync(x => x.Type == point.Type && x.NormalizedValue == point.Value);
        if (suppressed)
            throw ModelErrorCollection.ThrowError("This address or number is on the do-not-contact list, so consent cannot be recorded.");

        var existing = await _context.ConsentRecord
            .AsNoTracking()
            .Where(x => x.ContactPointId == point.Id && x.Channel == model.Channel)
            .ToListAsync();
        if (existing.Any(x => x.PermitsContact()))
            throw ModelErrorCollection.ThrowError("Consent is already recorded for this contact point on that channel.");

        var entity = new DbEntity.ConsentRecord
        {
            ProspectId = prospectId,
            ContactPointId = point.Id,
            Channel = model.Channel,
            Status = ConsentStatusConstants.Granted,
            Method = model.Method,
            WordingShown = model.WordingShown,
            EvidenceReference = model.EvidenceReference,
            ConsentTimestamp = _dateService.CurrentDate,
            CapturedByUserId = caller.UserId,
        };
        _context.ConsentRecord.Add(entity);
        await _context.SaveChangesAsync();

        return entity.ToModel();
    }

    public async Task<ConsentModel> Withdraw(Guid prospectId, Guid consentId, WithdrawConsentModel model)
    {
        model.Validate();

        var caller = await _accessService.Require(PermissionConstants.ManageConsent);
        await _accessService.ReadProspect(caller, prospectId);

        var entity = await _context.ConsentRecord
            .FirstOrDefaultAsync(x => x.Id == consentId && x.ProspectId == prospectId)
            .ThrowIfNotFoundAsync(nameof(_context.ConsentRecord));

        if (entity.Status == ConsentStatusConstants.Withdrawn || entity.WithdrawnTimestamp is not null)
            throw ModelErrorCollection.ThrowError("This consent has already been withdrawn.");

        entity.Status = ConsentStatusConstants.Withdrawn;
        entity.WithdrawnTimestamp = _dateService.CurrentDate;
        entity.WithdrawnReason = model.Reason;
        await _context.SaveChangesAsync();

        return entity.ToModel();
    }
}
