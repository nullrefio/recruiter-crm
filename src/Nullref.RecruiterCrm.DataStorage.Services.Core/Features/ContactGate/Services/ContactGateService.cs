using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Consent.Utilities;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.ContactGate.Models;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.ContactGate.Services;

public interface IContactGateService
{
    /// <summary>
    /// May this prospect be contacted on this channel right now, at the best of their contact points? When allowed,
    /// <see cref="ContactDecisionModel.ContactPointId"/> is the point to use.
    /// </summary>
    Task<ContactDecisionModel> CanContact(Guid prospectId, ChannelConstants channel);

    /// <summary>The same question about one specific contact point (for example, the one a queued message is addressed to).</summary>
    Task<ContactDecisionModel> CanContact(Guid prospectId, Guid contactPointId, ChannelConstants channel);
}

/// <summary>
/// <b>The single send gate</b> (decisions D4 to D6). Nothing may send a text or an email without asking
/// here first, and the answer is re-checked at the moment of sending, not when the message was queued.
/// </summary>
/// <remarks>
/// <para>
/// <b>It takes no caller.</b> The dispatcher and the inbound webhooks run with nobody signed in, so this service reads no
/// <c>IUserContextService</c> and does no row-scope check; the callers that do have a user (the prospect screen) check
/// visibility themselves before asking. A prospect that does not exist is an <see cref="Nullref.Common.ModelBases.Exceptions.EntityNotFoundException"/>.
/// </para>
/// <para>
/// <b>The rules, in the order they are checked</b> (the first one that fails is the reason returned):
/// </para>
/// <list type="number">
/// <item>The channel must be SMS or email (<see cref="ContactDecisionReasonConstants.UnsupportedChannel"/>). Phone calls do not go through the gate.</item>
/// <item>The prospect's stage is not Do not contact (<see cref="ContactDecisionReasonConstants.DoNotContactStage"/>).</item>
/// <item>The prospect has a contact point of the right type, phone for SMS and email for email (<see cref="ContactDecisionReasonConstants.NoContactPoint"/>), and it is active.</item>
/// <item>SMS is never sent to a practice line (<see cref="ContactDecisionReasonConstants.PracticeLineNotTextable"/>).</item>
/// <item>The value is not on the global suppression list (<see cref="ContactDecisionReasonConstants.Suppressed"/>). This beats consent.</item>
/// <item>A granted, un-withdrawn consent record exists for that contact point and channel (<see cref="ContactDecisionReasonConstants.NoConsent"/>, <see cref="ContactDecisionReasonConstants.ConsentWithdrawn"/>).</item>
/// <item>SMS only: the prospect's time zone is known (<see cref="ContactDecisionReasonConstants.TimeZoneUnknown"/>) and it is between 08:00 and 20:59 there (<see cref="ContactDecisionReasonConstants.QuietHours"/>).</item>
/// </list>
/// <para>
/// <b>Email is not subject to quiet hours</b> (decision D4) but is subject to consent: every email this system sends is
/// treated as marketing, so there is no "transactional" path around consent. Whether that is stricter than the law needs is a
/// question for counsel (messaging.md); the gate errs on the side of not sending.
/// </para>
/// <para>
/// <b>Which contact point.</b> Without a contact point id the gate considers the prospect's points of the right type in this
/// order: personal before practice, then primary, then oldest. It returns the first that passes every check, so a suppressed
/// primary falls back to a consented second address. When none passes, the answer is the refusal for the first (best) candidate.
/// </para>
/// <para>
/// <b>Time is read from the clock service</b> (<c>_dateService.CurrentDate</c>, UTC), never from the machine or the recruiter.
/// </para>
/// </remarks>
[ScopedLifetime]
public class ContactGateService : ServiceBase, IContactGateService
{
    public ContactGateService(IServiceConfiguration serviceConfiguration)
        : base(serviceConfiguration)
    {
    }

    public Task<ContactDecisionModel> CanContact(Guid prospectId, ChannelConstants channel)
        => Evaluate(prospectId, null, channel);

    public Task<ContactDecisionModel> CanContact(Guid prospectId, Guid contactPointId, ChannelConstants channel)
        => Evaluate(prospectId, contactPointId, channel);

    private async Task<ContactDecisionModel> Evaluate(Guid prospectId, Guid? contactPointId, ChannelConstants channel)
    {
        if (channel is not (ChannelConstants.Sms or ChannelConstants.Email))
            return Deny(channel, null, ContactDecisionReasonConstants.UnsupportedChannel,
                "Only text messages and email go through the contact check.");

        var prospect = await _context.Prospect
            .AsNoTracking()
            .Where(x => x.Id == prospectId)
            .Select(x => new { x.Stage, x.TimeZoneId })
            .FirstOrDefaultAsync()
            .ThrowIfNotFoundAsync(nameof(_context.Prospect));

        if (prospect.Stage == ProspectStageConstants.DoNotContact)
            return Deny(channel, null, ContactDecisionReasonConstants.DoNotContactStage,
                "This prospect is marked do not contact.");

        var type = channel == ChannelConstants.Sms ? ContactPointTypeConstants.Phone : ContactPointTypeConstants.Email;
        var typeName = channel == ChannelConstants.Sms ? "phone number" : "email address";

        var wantedId = contactPointId ?? Guid.Empty;
        var points = await _context.ContactPoint
            .AsNoTracking()
            .Where(x => x.ProspectId == prospectId && x.Type == type)
            .WhereIf(contactPointId.HasValue, x => x.Id == wantedId)
            .ToListAsync();

        if (points.Count == 0)
            return Deny(channel, null, ContactDecisionReasonConstants.NoContactPoint,
                contactPointId is null
                    ? $"This prospect has no {typeName}."
                    : $"That contact point is not a {typeName} of this prospect.");

        // Best first: a person's own point before an office line, then the one marked primary, then the oldest.
        var candidates = points
            .OrderBy(x => x.Kind == ContactPointKindConstants.Practice)
            .ThenByDescending(x => x.IsPrimary)
            .ThenBy(x => x.CreatedTimestamp)
            .ThenBy(x => x.Id)
            .ToList();

        // Two batches for all candidates, never a query per point.
        var values = candidates.Select(x => x.Value).Distinct().ToList();
        var suppressedValues = (await _context.Suppression
                .AsNoTracking()
                .Where(x => x.Type == type && values.Contains(x.NormalizedValue))
                .Select(x => x.NormalizedValue)
                .ToListAsync())
            .ToHashSet();

        var pointIds = candidates.Select(x => x.Id).ToList();
        var consents = await _context.ConsentRecord
            .AsNoTracking()
            .Where(x => x.Channel == channel && pointIds.Contains(x.ContactPointId))
            .ToListAsync();

        ContactDecisionModel? firstDenial = null;
        foreach (var point in candidates)
        {
            var denial = CheckPoint(point, channel, suppressedValues, consents);
            if (denial is not null)
            {
                firstDenial ??= denial;
                continue;
            }

            if (channel == ChannelConstants.Sms)
            {
                var hours = QuietHours.Check(prospect.TimeZoneId, _dateService.CurrentDate);
                if (hours == QuietHoursState.ZoneUnknown)
                    return Deny(channel, point.Id, ContactDecisionReasonConstants.TimeZoneUnknown,
                        "The prospect's time zone is not set, so quiet hours cannot be checked. Set it before texting.");

                if (hours == QuietHoursState.Quiet)
                    return Deny(channel, point.Id, ContactDecisionReasonConstants.QuietHours,
                        $"It is outside {QuietHours.FirstAllowedHour}:00 to {QuietHours.FirstQuietHour}:00 in the prospect's time zone.");
            }

            return new ContactDecisionModel
            {
                Allowed = true,
                Reason = ContactDecisionReasonConstants.Allowed,
                Channel = channel,
                ContactPointId = point.Id,
                Message = "Allowed.",
            };
        }

        return firstDenial!;
    }

    /// <summary>The refusal for one contact point, or null when the point itself passes (the time-of-day check comes after).</summary>
    private static ContactDecisionModel? CheckPoint(
        DbEntity.ContactPoint point,
        ChannelConstants channel,
        HashSet<string> suppressedValues,
        List<DbEntity.ConsentRecord> consents)
    {
        if (!point.IsActive)
            return Deny(channel, point.Id, ContactDecisionReasonConstants.ContactPointInactive,
                "This contact point is marked inactive.");

        if (channel == ChannelConstants.Sms && point.Kind == ContactPointKindConstants.Practice)
            return Deny(channel, point.Id, ContactDecisionReasonConstants.PracticeLineNotTextable,
                "A practice line is never texted.");

        if (suppressedValues.Contains(point.Value))
            return Deny(channel, point.Id, ContactDecisionReasonConstants.Suppressed,
                "This address or number is on the do-not-contact list.");

        var forPoint = consents.Where(x => x.ContactPointId == point.Id).ToList();
        if (forPoint.Any(x => x.PermitsContact()))
            return null;

        return forPoint.Any(x => x.Status == ConsentStatusConstants.Withdrawn || x.WithdrawnTimestamp is not null)
            ? Deny(channel, point.Id, ContactDecisionReasonConstants.ConsentWithdrawn,
                "Consent for this contact point was withdrawn.")
            : Deny(channel, point.Id, ContactDecisionReasonConstants.NoConsent,
                "No consent is recorded for this contact point on this channel.");
    }

    private static ContactDecisionModel Deny(ChannelConstants channel, Guid? contactPointId, ContactDecisionReasonConstants reason, string message)
        => new()
        {
            Allowed = false,
            Reason = reason,
            Channel = channel,
            ContactPointId = contactPointId,
            Message = message,
        };
}
