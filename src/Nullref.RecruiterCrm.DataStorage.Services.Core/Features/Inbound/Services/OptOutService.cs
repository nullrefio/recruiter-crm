using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Inbound.Models;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Inbound.Services;

public interface IOptOutService
{
    /// <summary>
    /// Applies an opt-out to a normalised phone number or email address. <b>Leaves the changes unsaved</b>: the caller adds its own and
    /// saves once, so a STOP reply, its message row and its opt-out are one transaction. Safe to repeat: a repeat finds nothing left to
    /// change and reports <see cref="OptOutResult.Changed"/> false.
    /// </summary>
    Task<OptOutResult> Apply(OptOutRequest request);
}

/// <summary>
/// The one place a STOP reply, an unsubscribe, a complaint, a hard bounce and a provider's "recipient opted out" report are turned
/// into rows (decisions D4 and D5). No caller: it runs for an anonymous webhook.
/// </summary>
/// <remarks>
/// <para>
/// <b>What it does, for a value (a number or an address) on a channel:</b> withdraws every Granted or Pending consent for every
/// contact point that has that value (the same number on two prospects is two contact points), adds the suppression if the value is
/// not already suppressed, and, when asked, stops every Active or Paused enrolment of every prospect who has the value
/// (<c>StoppedByOptOut</c>, <c>NextSendTimestamp</c> null, <c>CompletedTimestamp</c> set) or marks the contact points inactive.
/// </para>
/// <para>
/// <b>A suppression is by value, not by prospect</b>, so it also holds when nobody on file has the value (a STOP from a number we
/// do not know). The suppression row is not touched if one exists, whatever its reason: an earlier manual entry stays as it was.
/// Consent rows are never deleted; the withdrawal stamps the same row.
/// </para>
/// </remarks>
[ScopedLifetime]
public class OptOutService : ServiceBase, IOptOutService
{
    public OptOutService(IServiceConfiguration serviceConfiguration)
        : base(serviceConfiguration)
    {
    }

    public async Task<OptOutResult> Apply(OptOutRequest request)
    {
        request.ThrowIfArgumentNull();

        var now = _dateService.CurrentDate;
        var type = request.Channel == ChannelConstants.Sms ? ContactPointTypeConstants.Phone : ContactPointTypeConstants.Email;
        var result = new OptOutResult();

        var points = await _context.ContactPoint
            .Where(x => x.Type == type && x.Value == request.Value)
            .ToListAsync();
        var pointIds = points.Select(x => x.Id).ToList();
        var prospectIds = points.Select(x => x.ProspectId).Distinct().ToList();

        if (request.WithdrawConsent && pointIds.Count > 0)
        {
            var consents = await _context.ConsentRecord
                .Where(x => x.Channel == request.Channel
                            && pointIds.Contains(x.ContactPointId)
                            && x.WithdrawnTimestamp == null
                            && x.Status != ConsentStatusConstants.Withdrawn)
                .ToListAsync();

            foreach (var consent in consents)
            {
                consent.Status = ConsentStatusConstants.Withdrawn;
                consent.WithdrawnTimestamp = now;
                consent.WithdrawnReason = Cut(request.Detail, DbEntity.ConsentRecord.MaxLengthValues.WithdrawnReason);
            }

            result.ConsentsWithdrawn = consents.Count;
        }

        // Local first: a suppression added earlier in this same unsaved unit of work counts too.
        var suppressed = _context.Suppression.Local.Any(x => x.Type == type && x.NormalizedValue == request.Value)
                         || await _context.Suppression.AnyAsync(x => x.Type == type && x.NormalizedValue == request.Value);
        if (!suppressed)
        {
            _context.Suppression.Add(new DbEntity.Suppression
            {
                Type = type,
                NormalizedValue = request.Value,
                Reason = request.Reason,
                Detail = Cut(request.Detail, DbEntity.Suppression.MaxLengthValues.Detail),
                ProspectId = request.ProspectId,
                AddedByUserId = null,
            });
            result.SuppressionAdded = true;
        }

        if (request.DeactivateContactPoints)
        {
            foreach (var point in points.Where(x => x.IsActive))
            {
                point.IsActive = false;
                point.IsPrimary = false;
                result.ContactPointsDeactivated++;
            }
        }

        if (request.StopEnrollments && prospectIds.Count > 0)
        {
            var enrollments = await _context.Enrollment
                .Where(x => prospectIds.Contains(x.ProspectId)
                            && (x.Status == EnrollmentStatusConstants.Active || x.Status == EnrollmentStatusConstants.Paused))
                .ToListAsync();

            foreach (var enrollment in enrollments)
            {
                enrollment.Status = EnrollmentStatusConstants.StoppedByOptOut;
                enrollment.NextSendTimestamp = null;
                enrollment.CompletedTimestamp = now;
                enrollment.StoppedReason = Cut(request.EnrollmentStopReason, DbEntity.Enrollment.MaxLengthValues.StoppedReason);
            }

            result.EnrollmentsStopped = enrollments.Count;
        }

        return result;
    }

    private static string? Cut(string? text, int maxLength)
        => text is null || text.Length <= maxLength ? text : text[..maxLength];
}
