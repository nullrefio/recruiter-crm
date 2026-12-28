using Microsoft.Extensions.Logging;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Activity.Utilities;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.ContactGate.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.ContactGate.Services;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Message.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Message.Utilities;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.MessageTemplate.Utilities;
using Nullref.RecruiterCrm.Integrations.Messaging;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Message.Services;

public interface IMessageDeliveryService
{
    /// <summary>
    /// Sends one message to a prospect, through the contact gate. Never throws for a refusal or a provider failure; the result says
    /// what happened. <b>Leaves unsaved changes in the context</b> (the final message state, its activity); the caller adds its
    /// own and saves once. A prospect that does not exist is an <see cref="Nullref.Common.ModelBases.Exceptions.EntityNotFoundException"/>.
    /// </summary>
    Task<DeliveryResult> Deliver(DeliveryRequest request);
}

/// <summary>
/// <b>The only place in Services.Core that hands a message to a sender</b>. Everything that leaves the system
/// passes the contact gate here, and a test (<c>NoCodePathSendsWithoutTheGateTests</c>) fails if any other class takes a sender.
/// </summary>
/// <remarks>
/// <para>
/// <b>The pipeline, in order.</b>
/// </para>
/// <list type="number">
/// <item><b>Gate.</b> <see cref="IContactGateService.CanContact(Guid, ChannelConstants)"/>. A refusal becomes a <c>Blocked</c> message row
/// with the reason and an activity, except <c>QuietHours</c>, which is only a "not now" (<see cref="DeliveryOutcome.Deferred"/>).</item>
/// <item><b>Send window.</b> The step's local-hour window in the recipient's zone. Closed means deferred to the next opening.</item>
/// <item><b>Compose.</b> Merge fields, then the opt-out line (text) or postal address and unsubscribe link (email). Anything that
/// cannot be composed (no unsubscribe link configured, no postal address, text too long) is a <c>Failed</c> row, never a send.</item>
/// <item><b>Queue.</b> A <c>Queued</c> row is saved, and the enrolment is leased, <b>before</b> the provider is called. This is
/// the one place a command saves twice; it exists so that a crash during the send leaves evidence (a stale Queued row the next run
/// reads as "may or may not have been sent") instead of a message that is both sent and forgotten.</item>
/// <item><b>Gate again, at send time.</b> The same contact point is re-checked immediately before the provider call, so a STOP or
/// a suppression that landed in between still wins.</item>
/// <item><b>Send</b> through the sender the kill switch selects. Off means the log-only sender: the row is <c>Sent</c> with provider
/// <c>LogOnly</c> and nothing leaves the system. The result is written to the row, and an activity is added to the same save.</item>
/// </list>
/// <para>
/// <b>The kill switches are read here</b> (<see cref="MessagingSettings"/>), not in the senders, and the sender is chosen before
/// anything else so even a blocked row reports the "from" a real send would have used.
/// </para>
/// </remarks>
[ScopedLifetime]
public class MessageDeliveryService : ServiceBase, IMessageDeliveryService
{
    /// <summary>How long an enrolment is held while its message is in flight.</summary>
    public const int LeaseMinutes = 10;

    private readonly IContactGateService _contactGate;
    private readonly IMessageSenderSelector _senderSelector;
    private readonly MessagingSettings _settings;

    public MessageDeliveryService(
        IServiceConfiguration serviceConfiguration,
        IContactGateService contactGate,
        IMessageSenderSelector senderSelector,
        MessagingSettings settings)
        : base(serviceConfiguration)
    {
        _contactGate = contactGate.ThrowIfArgumentNull();
        _senderSelector = senderSelector.ThrowIfArgumentNull();
        _settings = settings.ThrowIfArgumentNull();
    }

    public async Task<DeliveryResult> Deliver(DeliveryRequest request)
    {
        request.ThrowIfArgumentNull();

        var now = _dateService.CurrentDate;
        var enabled = request.Channel == ChannelConstants.Sms ? _settings.SmsEnabled : _settings.EmailEnabled;
        var sender = _senderSelector.Select(request.Channel, enabled);

        // 1. The gate. A prospect that does not exist throws here, before anything is written.
        var decision = await _contactGate.CanContact(request.ProspectId, request.Channel);

        var prospect = await _context.Prospect
            .AsNoTracking()
            .Include(x => x.Brand)
            .Include(x => x.OwnerUser)
            .FirstOrDefaultAsync(x => x.Id == request.ProspectId)
            .ThrowIfNotFoundAsync(nameof(_context.Prospect));

        var values = MergeValueBuilder.ForProspect(prospect, prospect.OwnerUser, prospect.Brand);

        DbEntity.ContactPoint? point = null;
        if (decision.ContactPointId is { } pointId)
            point = await _context.ContactPoint.AsNoTracking().FirstOrDefaultAsync(x => x.Id == pointId);

        if (!decision.Allowed)
        {
            if (decision.Reason == ContactDecisionReasonConstants.QuietHours)
                return Deferred(DeferUntil(prospect.TimeZoneId, request, now), decision.Message, null, decision.Reason);

            return Refuse(request, sender, point, Plain(request, values), decision, now, DeliveryOutcome.Blocked);
        }

        if (point is null)
            return Fail(request, sender, null, Plain(request, values), "NoContactPoint", "The contact check allowed a send but gave no contact point.", now);

        // 2. The step's send window, in the recipient's time zone.
        if (!SendWindow.IsOpen(prospect.TimeZoneId, request.WindowStartHour, request.WindowEndHour, now))
            return Deferred(DeferUntil(prospect.TimeZoneId, request, now), "Outside the step's send window in the prospect's time zone.", null, null);

        // 3. Compose.
        string? subject = null;
        string body;
        if (request.Channel == ChannelConstants.Sms)
        {
            body = MessageComposer.ComposeSms(request.BodyTemplate, values);
            if (body.Length > MessageComposer.MaxSmsLength)
                return Fail(request, sender, point, body, "BodyTooLong", $"A text can be at most {MessageComposer.MaxSmsLength} characters once the opt-out line is added.", now);
        }
        else
        {
            if (!_settings.CanBuildUnsubscribeLink)
                return Fail(request, sender, point, Plain(request, values), "NotConfigured",
                    $"Email needs Messaging:PublicBaseUrl and a Messaging:UnsubscribeSigningKey of at least {UnsubscribeToken.MinKeyLength} characters.", now);

            var address = FirstNonBlank(prospect.Brand?.PostalAddress, _settings.PostalAddress);
            if (address is null)
                return Fail(request, sender, point, Plain(request, values), "NoPostalAddress",
                    "Email needs a postal address: set it on the brand or in Messaging:PostalAddress.", now);

            var unsubscribeUrl = UnsubscribeToken.BuildUrl(_settings.PublicBaseUrl, _settings.UnsubscribeSigningKey, point.Id);
            values["unsubscribe_url"] = unsubscribeUrl;
            values["postal_address"] = address;

            (subject, body) = MessageComposer.ComposeEmail(request.SubjectTemplate, request.BodyTemplate, values, unsubscribeUrl, address);
        }

        // 4. Queue: the row and the lease are saved before the provider is called.
        var message = NewMessage(request, sender, point, subject, body, MessageStatusConstants.Queued);
        _context.Message.Add(message);
        if (request.Lease is { } lease)
            lease.NextSendTimestamp = now.AddMinutes(LeaseMinutes);
        await _context.SaveChangesAsync();

        // 5. The gate again, for the same contact point, at the moment of sending.
        var recheck = await _contactGate.CanContact(request.ProspectId, point.Id, request.Channel);
        if (!recheck.Allowed)
        {
            var outcome = recheck.Reason == ContactDecisionReasonConstants.QuietHours ? DeliveryOutcome.Deferred : DeliveryOutcome.Blocked;
            ApplyRefusal(message, recheck, now);
            return new DeliveryResult
            {
                Outcome = outcome,
                Message = message,
                Reason = recheck.Reason,
                Detail = recheck.Message,
                NotBefore = outcome == DeliveryOutcome.Deferred ? DeferUntil(prospect.TimeZoneId, request, now) : null,
            };
        }

        // 6. Send.
        var outbound = new OutboundMessage
        {
            MessageId = message.Id,
            Channel = request.Channel,
            To = message.ToAddress,
            From = message.FromAddress,
            Subject = subject,
            Body = body,
            UnsubscribeUrl = request.Channel == ChannelConstants.Email
                ? UnsubscribeToken.BuildUrl(_settings.PublicBaseUrl, _settings.UnsubscribeSigningKey, point.Id)
                : null,
        };

        SendResult result;
        try
        {
            result = await sender.Send(outbound);
        }
        catch (Exception exception)
        {
            // A sender must not throw; one that does is treated as a failed send, not allowed to stop the batch.
            _logger.LogError(exception, "Sender {Sender} threw for message {MessageId}", sender.Name, message.Id);
            result = SendResult.Failure("Exception", $"The sender failed ({exception.GetType().Name}).");
        }

        message.ProviderName = Cut(sender.Name, DbEntity.Message.MaxLengthValues.ProviderName);

        if (result.Succeeded)
        {
            message.Status = MessageStatusConstants.Sent;
            message.ProviderMessageId = Cut(result.ProviderMessageId, DbEntity.Message.MaxLengthValues.ProviderMessageId);
            message.SentTimestamp = now;
            _context.Activity.Add(message.ToActivity(now, sender.Name == LogOnlyMessageSender.ProviderName ? "Logged, not sent" : "Sent"));

            return new DeliveryResult { Outcome = DeliveryOutcome.Sent, Message = message, Detail = "Sent." };
        }

        message.Status = MessageStatusConstants.Failed;
        message.ErrorCode = Cut(result.ErrorCode ?? "Unknown", DbEntity.Message.MaxLengthValues.ErrorCode);
        message.ErrorMessage = Cut(result.ErrorMessage, DbEntity.Message.MaxLengthValues.ErrorMessage);
        _context.Activity.Add(message.ToActivity(now, $"Failed: {message.ErrorCode}"));

        return new DeliveryResult
        {
            Outcome = DeliveryOutcome.Failed,
            Message = message,
            ErrorCode = message.ErrorCode,
            Detail = message.ErrorMessage ?? "The send failed.",
        };
    }

    // --------------------------------------------------------------------------------------- outcomes

    /// <summary>A refusal by the gate before anything was queued: a Blocked row and its activity, unsaved.</summary>
    private DeliveryResult Refuse(
        DeliveryRequest request,
        IMessageSender sender,
        DbEntity.ContactPoint? point,
        string body,
        ContactDecisionModel decision,
        DateTime now,
        DeliveryOutcome outcome)
    {
        var message = NewMessage(request, sender, point, null, body, MessageStatusConstants.Blocked);
        _context.Message.Add(message);
        ApplyRefusal(message, decision, now);

        return new DeliveryResult
        {
            Outcome = outcome,
            Message = message,
            Reason = decision.Reason,
            Detail = decision.Message,
        };
    }

    /// <summary>A message that could not be composed: a Failed row and its activity, unsaved. Nothing was sent.</summary>
    private DeliveryResult Fail(
        DeliveryRequest request,
        IMessageSender sender,
        DbEntity.ContactPoint? point,
        string body,
        string errorCode,
        string errorMessage,
        DateTime now)
    {
        var message = NewMessage(request, sender, point, null, body, MessageStatusConstants.Failed);
        message.ErrorCode = Cut(errorCode, DbEntity.Message.MaxLengthValues.ErrorCode);
        message.ErrorMessage = Cut(errorMessage, DbEntity.Message.MaxLengthValues.ErrorMessage);
        _context.Message.Add(message);
        _context.Activity.Add(message.ToActivity(now, $"Failed: {message.ErrorCode}"));

        return new DeliveryResult
        {
            Outcome = DeliveryOutcome.Failed,
            Message = message,
            ErrorCode = message.ErrorCode,
            Detail = errorMessage,
        };
    }

    private static DeliveryResult Deferred(DateTime notBefore, string detail, DbEntity.Message? message, ContactDecisionReasonConstants? reason)
        => new()
        {
            Outcome = DeliveryOutcome.Deferred,
            Message = message,
            NotBefore = notBefore,
            Reason = reason,
            Detail = detail,
        };

    private void ApplyRefusal(DbEntity.Message message, ContactDecisionModel decision, DateTime now)
    {
        message.Status = MessageStatusConstants.Blocked;
        message.ErrorCode = Cut(decision.Reason.ToString(), DbEntity.Message.MaxLengthValues.ErrorCode);
        message.ErrorMessage = Cut(decision.Message, DbEntity.Message.MaxLengthValues.ErrorMessage);
        _context.Activity.Add(message.ToActivity(now, $"Blocked: {decision.Message}"));
    }

    // --------------------------------------------------------------------------------------- helpers

    private static DbEntity.Message NewMessage(
        DeliveryRequest request,
        IMessageSender sender,
        DbEntity.ContactPoint? point,
        string? subject,
        string body,
        MessageStatusConstants status)
    {
        var from = sender.FromAddress(request.Channel);
        return new DbEntity.Message
        {
            ProspectId = request.ProspectId,
            ContactPointId = point?.Id,
            EnrollmentId = request.EnrollmentId,
            SequenceStepId = request.SequenceStepId,
            Channel = request.Channel,
            Direction = DirectionConstants.Outbound,
            Status = status,
            FromAddress = Cut(string.IsNullOrWhiteSpace(from) ? "unknown" : from, DbEntity.Message.MaxLengthValues.FromAddress)!,
            ToAddress = Cut(point?.Value ?? "(none)", DbEntity.Message.MaxLengthValues.ToAddress)!,
            Subject = Cut(subject, DbEntity.Message.MaxLengthValues.Subject),
            Body = string.IsNullOrWhiteSpace(body) ? "(empty)" : body,
        };
    }

    /// <summary>What the template says once the merge fields are filled, with no footer: the body of a row for a message that was never composed.</summary>
    private static string Plain(DeliveryRequest request, IReadOnlyDictionary<string, string?> values)
        => MergeFields.Render(request.BodyTemplate, values);

    /// <summary>The next time worth trying again: the next opening of the send window, or an hour on when the window is open but the contact check still says no.</summary>
    private static DateTime DeferUntil(string? timeZoneId, DeliveryRequest request, DateTime now)
    {
        var open = SendWindow.NextOpen(timeZoneId, request.WindowStartHour, request.WindowEndHour, now);
        return open > now ? open : now.AddHours(1);
    }

    private static string? FirstNonBlank(params string?[] values)
        => values.Select(x => x?.Trim()).FirstOrDefault(x => !string.IsNullOrEmpty(x));

    private static string? Cut(string? text, int maxLength)
        => text is null || text.Length <= maxLength ? text : text[..maxLength];
}
