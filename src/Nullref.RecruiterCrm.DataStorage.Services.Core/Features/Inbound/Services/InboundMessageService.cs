using Microsoft.Extensions.Logging;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Activity.Utilities;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Inbound.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Inbound.Utilities;
using Nullref.RecruiterCrm.Integrations.Messaging.Webhooks;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Inbound.Services;

public interface IInboundMessageService
{
    /// <summary>
    /// Records a verified inbound text or email: matches it to a prospect, writes the message row and its activity, applies a STOP-style
    /// opt-out or stops the prospect's sequences and makes a follow-up for the owner. <b>Leaves the changes unsaved</b>; the caller saves once.
    /// A replay (same provider and message id) changes nothing. Never throws for a sender we do not know.
    /// </summary>
    Task<InboundMessageResult> Record(InboundMessageEvent inbound);
}

/// <summary>
/// Reply and STOP handling (decisions D4 and D8). No caller: it runs for an anonymous, signature-verified webhook.
/// </summary>
/// <remarks>
/// <para>
/// <b>Matching.</b> The sender is matched to contact points by <b>normalised value</b> (E.164 phone, lower-case email) on the right
/// type. When several prospects share the value, the reply belongs to the one whose contact point we last wrote to
/// (the latest sent outbound message), else the oldest contact point. A sender with no contact point is an <b>unknown sender</b>.
/// </para>
/// <para>
/// <b>Unknown senders create no prospect and no follow-up.</b> They also cannot be stored as a message row: <c>message.prospect_id</c> is
/// required, so there is nothing to attach it to (a recorded gap, see this slice's notes in AGENTS.md). What is kept is what protects the sender:
/// a STOP keyword from an unknown number or address still adds a suppression, so we never message them if they are added later.
/// </para>
/// <para>
/// <b>A STOP-style reply</b> (<see cref="OptOutKeywords"/>: STOP, UNSUBSCRIBE, CANCEL, END, QUIT, STOPALL as the whole reply) is recorded as a
/// message and an activity, withdraws consent on that channel for every contact point with that value, adds a suppression and stops
/// <b>every</b> enrolment of every prospect who has that value (<c>StoppedByOptOut</c>), all in the caller's one save. It makes no follow-up:
/// the person asked to be left alone. For email the keyword is looked for on the first line that is not quoted.
/// </para>
/// <para>
/// <b>Any other reply</b> is recorded, stops the prospect's Active and Paused enrolments (<c>StoppedByReply</c>, <c>NextSendTimestamp</c> null,
/// <c>CompletedTimestamp</c> set) and makes a follow-up task for the prospect's owner, due now. A second reply while that follow-up is still open
/// does not make another. A prospect in the Do not contact stage gets the message recorded and the sequences stopped but no follow-up.
/// The prospect's stage is not changed (moving to Engaged stays a recruiter's call).
/// </para>
/// <para>
/// <b>Idempotent by provider message id:</b> the message row is unique on (provider, provider message id), so a replay is found and reported
/// as a duplicate before anything is written.
/// </para>
/// </remarks>
[ScopedLifetime]
public class InboundMessageService : ServiceBase, IInboundMessageService
{
    /// <summary>How much of the reply is copied into the follow-up's notes.</summary>
    public const int ExcerptLength = 300;

    private readonly IOptOutService _optOut;

    public InboundMessageService(IServiceConfiguration serviceConfiguration, IOptOutService optOut)
        : base(serviceConfiguration)
    {
        _optOut = optOut.ThrowIfArgumentNull();
    }

    public async Task<InboundMessageResult> Record(InboundMessageEvent inbound)
    {
        inbound.ThrowIfArgumentNull();

        var now = _dateService.CurrentDate;
        var type = inbound.Channel == ChannelConstants.Sms ? ContactPointTypeConstants.Phone : ContactPointTypeConstants.Email;

        if (inbound.Channel is not (ChannelConstants.Sms or ChannelConstants.Email)
            || string.IsNullOrWhiteSpace(inbound.ProviderName)
            || string.IsNullOrWhiteSpace(inbound.ProviderMessageId)
            || !ContactValueNormalizer.TryNormalize(type, inbound.From, out var from))
            return new InboundMessageResult { Outcome = WebhookOutcomeConstants.Ignored };

        var duplicate = await _context.Message
            .AsNoTracking()
            .AnyAsync(x => x.ProviderName == inbound.ProviderName && x.ProviderMessageId == inbound.ProviderMessageId);
        if (duplicate)
            return new InboundMessageResult { Outcome = WebhookOutcomeConstants.Duplicate };

        var isOptOut = OptOutKeywords.IsOptOut(KeywordText(inbound));
        var reason = inbound.Channel == ChannelConstants.Sms ? SuppressionReasonConstants.OptOut : SuppressionReasonConstants.Unsubscribed;
        var detail = inbound.Channel == ChannelConstants.Sms ? "Replied with an opt-out keyword by text message." : "Replied to an email with an opt-out keyword.";

        var points = await _context.ContactPoint
            .AsNoTracking()
            .Where(x => x.Type == type && x.Value == from)
            .OrderBy(x => x.CreatedTimestamp)
            .ThenBy(x => x.Id)
            .ToListAsync();

        if (points.Count == 0)
        {
            // An unknown sender: no prospect, no follow-up, no message row. A STOP is still honoured, by value.
            if (!isOptOut)
            {
                _logger.LogInformation("Inbound {Channel} message from an unknown sender was not recorded", inbound.Channel);
                return new InboundMessageResult { Outcome = WebhookOutcomeConstants.Unmatched };
            }

            await _optOut.Apply(new OptOutRequest
            {
                Channel = inbound.Channel,
                Value = from,
                Reason = reason,
                Detail = detail,
                StopEnrollments = true,
            });
            return new InboundMessageResult { Outcome = WebhookOutcomeConstants.Unmatched, OptedOut = true };
        }

        // Several prospects can share a value. The reply is to whichever contact point we wrote to last, else the oldest.
        var nullablePointIds = points.Select(x => (Guid?)x.Id).ToList();
        var lastOutbound = await _context.Message
            .AsNoTracking()
            .Where(x => x.Direction == DirectionConstants.Outbound && x.SentTimestamp != null && nullablePointIds.Contains(x.ContactPointId))
            .OrderByDescending(x => x.SentTimestamp)
            .ThenBy(x => x.Id)
            .FirstOrDefaultAsync();
        var point = (lastOutbound is null ? null : points.FirstOrDefault(x => x.Id == lastOutbound.ContactPointId)) ?? points[0];

        var prospect = await _context.Prospect
            .AsNoTracking()
            .Where(x => x.Id == point.ProspectId)
            .Select(x => new { x.Id, x.FirstName, x.LastName, x.OwnerUserId, x.Stage })
            .FirstOrDefaultAsync()
            .ThrowIfNotFoundAsync(nameof(_context.Prospect));

        var message = inbound.ToMessage(point, lastOutbound?.EnrollmentId, now);
        _context.Message.Add(message);
        _context.Activity.Add(message.ToActivity(now, isOptOut ? "Opt-out received" : "Reply received"));

        if (isOptOut)
        {
            var optOut = await _optOut.Apply(new OptOutRequest
            {
                Channel = inbound.Channel,
                Value = from,
                Reason = reason,
                Detail = detail,
                ProspectId = prospect.Id,
                StopEnrollments = true,
                EnrollmentStopReason = "Opted out by reply",
            });

            return new InboundMessageResult
            {
                Outcome = WebhookOutcomeConstants.Processed,
                ProspectId = prospect.Id,
                OptedOut = true,
                EnrollmentsStopped = optOut.EnrollmentsStopped,
            };
        }

        var enrollments = await _context.Enrollment
            .Where(x => x.ProspectId == prospect.Id
                        && (x.Status == EnrollmentStatusConstants.Active || x.Status == EnrollmentStatusConstants.Paused))
            .ToListAsync();

        foreach (var enrollment in enrollments)
        {
            enrollment.Status = EnrollmentStatusConstants.StoppedByReply;
            enrollment.NextSendTimestamp = null;
            enrollment.CompletedTimestamp = now;
            enrollment.StoppedReason = "Prospect replied";
        }

        var followUpCreated = false;
        if (prospect.Stage != ProspectStageConstants.DoNotContact)
            followUpCreated = await AddFollowUp(prospect.Id, prospect.OwnerUserId, $"{prospect.FirstName} {prospect.LastName}".Trim(), inbound, now);

        return new InboundMessageResult
        {
            Outcome = WebhookOutcomeConstants.Processed,
            ProspectId = prospect.Id,
            EnrollmentsStopped = enrollments.Count,
            FollowUpCreated = followUpCreated,
        };
    }

    /// <summary>A task for the owner, due now. Not repeated while an earlier one for the same prospect is still open.</summary>
    private async Task<bool> AddFollowUp(Guid prospectId, Guid ownerUserId, string name, InboundMessageEvent inbound, DateTime now)
    {
        var title = Cut($"Reply from {name} - follow up", DbEntity.FollowUpTask.MaxLengthValues.Title)!;

        var open = await _context.FollowUpTask
            .AsNoTracking()
            .AnyAsync(x => x.ProspectId == prospectId && !x.IsDone && x.Title == title);
        if (open)
            return false;

        var how = inbound.Channel == ChannelConstants.Sms ? "text message" : "email";
        var excerpt = Cut(OneLine(inbound.Body), ExcerptLength);
        var subject = string.IsNullOrWhiteSpace(inbound.Subject) ? string.Empty : $" Subject: {OneLine(inbound.Subject)}.";

        _context.FollowUpTask.Add(new DbEntity.FollowUpTask
        {
            ProspectId = prospectId,
            AssignedUserId = ownerUserId,
            Title = title,
            Notes = $"They replied by {how}.{subject} \"{excerpt}\"",
            IsDone = false,
            DueTimestamp = now,
        });

        return true;
    }

    /// <summary>The text a keyword is looked for in: the whole of a text; the first line of an email that is not quoted.</summary>
    private static string KeywordText(InboundMessageEvent inbound)
        => inbound.Channel == ChannelConstants.Sms
            ? inbound.Body
            : inbound.Body
                .Split('\n')
                .Select(x => x.Trim())
                .FirstOrDefault(x => x.Length > 0 && !x.StartsWith('>')) ?? string.Empty;

    private static string OneLine(string text)
        => string.Join(' ', text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).Where(x => x.Length > 0));

    private static string? Cut(string? text, int maxLength)
        => text is null || text.Length <= maxLength ? text : text[..maxLength];
}
