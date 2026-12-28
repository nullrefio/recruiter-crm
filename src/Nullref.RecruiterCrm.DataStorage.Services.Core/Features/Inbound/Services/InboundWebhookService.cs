using Microsoft.Extensions.Logging;
using Nullref.Common.ModelBases.Exceptions;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Inbound.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Inbound.Utilities;
using Nullref.RecruiterCrm.Integrations.Messaging.Webhooks;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Inbound.Services;

public interface IInboundWebhookService
{
    /// <summary>
    /// Anonymous. A text a prospect sent to our Twilio number. Verifies <c>X-Twilio-Signature</c> against <c>Messaging:Twilio:InboundUrl</c>
    /// (a bad or missing signature, or a missing token or URL, is <see cref="ForbiddenException"/> and nothing is read or written), then records the reply
    /// or applies a STOP.
    /// </summary>
    [CommandMethod]
    Task<WebhookResultModel> ReceiveTwilioReply(TwilioWebhookModel model);

    /// <summary>Anonymous. A Twilio delivery-status callback. Verified against <c>Messaging:Twilio:StatusCallbackUrl</c>; applies the status change.</summary>
    [CommandMethod]
    Task<WebhookResultModel> ReceiveTwilioStatus(TwilioWebhookModel model);

    /// <summary>
    /// Anonymous. An Amazon SNS message carrying an SES event (delivery, bounce, complaint) or received mail. The SNS signature is verified and the topic
    /// must be <c>Messaging:Email:SnsTopicArn</c> (else <see cref="ForbiddenException"/>); a subscription confirmation is followed only after that.
    /// </summary>
    [CommandMethod]
    Task<WebhookResultModel> ReceiveSes(SnsWebhookModel model);
}

/// <summary>
/// The anonymous provider webhooks for replies and delivery status (decision D8). The controller that exposes them is rate-limited
/// (<c>webhooks</c> policy) and carries <c>[HasPermissionSkipValidate]</c>; <b>this service is the signature check</b>, so nothing here runs on an
/// unverified request.
/// </summary>
/// <remarks>
/// <para>
/// <b>Order, always:</b> validate the shape, verify the signature, read the vendor's fields, apply, one <c>SaveChangesAsync</c>. A request that fails
/// verification gets <see cref="ForbiddenException"/> (403) whatever the reason (bad signature, wrong topic, nothing configured), is logged without its
/// content, and touches nothing. It does <b>not</b> say which check failed.
/// </para>
/// <para>
/// <b>No caller.</b> Nobody is signed in. The services it calls (<see cref="IInboundMessageService"/>, <see cref="IDeliveryStatusService"/>,
/// <see cref="IOptOutService"/>) take none either, and nothing here sends a message.
/// </para>
/// <para>
/// <b>Replays.</b> Providers retry. A replayed reply is found by its provider message id and changes nothing; a replayed delivery report cannot move a
/// status backwards or stamp twice. Two copies of one reply that arrive at the same instant are caught by the unique index on (provider, provider
/// message id): the second save fails, the service sees the first copy is there and reports a duplicate.
/// </para>
/// <para>
/// <b>Status: never run against Twilio or SNS.</b> The signature schemes are in <c>TwilioSignatureVerifier</c> and <c>SnsMessageVerifier</c>.
/// </para>
/// </remarks>
[ScopedLifetime]
public class InboundWebhookService : ServiceBase, IInboundWebhookService
{
    private readonly IInboundMessageService _inboundMessages;
    private readonly IDeliveryStatusService _deliveryStatus;
    private readonly ISnsMessageVerifier _snsVerifier;
    private readonly ISnsSubscriptionConfirmer _snsConfirmer;
    private readonly MessagingSettings _settings;

    public InboundWebhookService(
        IServiceConfiguration serviceConfiguration,
        IInboundMessageService inboundMessages,
        IDeliveryStatusService deliveryStatus,
        ISnsMessageVerifier snsVerifier,
        ISnsSubscriptionConfirmer snsConfirmer,
        MessagingSettings settings)
        : base(serviceConfiguration)
    {
        _inboundMessages = inboundMessages.ThrowIfArgumentNull();
        _deliveryStatus = deliveryStatus.ThrowIfArgumentNull();
        _snsVerifier = snsVerifier.ThrowIfArgumentNull();
        _snsConfirmer = snsConfirmer.ThrowIfArgumentNull();
        _settings = settings.ThrowIfArgumentNull();
    }

    public async Task<WebhookResultModel> ReceiveTwilioReply(TwilioWebhookModel model)
    {
        model.Validate();
        RequireTwilioSignature(model, _settings.Twilio.InboundUrl, "reply");

        var inbound = TwilioWebhookParser.ParseInbound(model.ToSingleValues());
        if (inbound is null)
            return WebhookOutcomeConstants.Ignored.ToModel();

        return await SaveInbound(inbound);
    }

    public async Task<WebhookResultModel> ReceiveTwilioStatus(TwilioWebhookModel model)
    {
        model.Validate();
        RequireTwilioSignature(model, _settings.Twilio.StatusCallbackUrl, "status");

        var report = TwilioWebhookParser.ParseStatus(model.ToSingleValues());
        if (report is null)
            return WebhookOutcomeConstants.Ignored.ToModel();

        return await SaveStatus(report);
    }

    public async Task<WebhookResultModel> ReceiveSes(SnsWebhookModel model)
    {
        model.Validate();

        var verified = await _snsVerifier.Verify(model.Body, _settings.Email.SnsTopicArn);
        if (!verified.IsValid)
        {
            _logger.LogWarning("An SNS webhook was refused: {Reason}", verified.FailureReason);
            throw new ForbiddenException();
        }

        switch (verified.Type)
        {
            case "SubscriptionConfirmation":
                {
                    // Only after the signature and the topic have been verified.
                    var confirmed = await _snsConfirmer.Confirm(verified);
                    return confirmed
                        ? WebhookOutcomeConstants.Confirmed.ToModel()
                        : new WebhookResultModel { Outcome = WebhookOutcomeConstants.Ignored, Message = "The subscription could not be confirmed." };
                }

            case "Notification":
                {
                    var parsed = SesNotificationParser.Parse(verified.Message);
                    if (parsed.Delivery is not null)
                        return await SaveStatus(parsed.Delivery);
                    if (parsed.Inbound is not null)
                        return await SaveInbound(parsed.Inbound);
                    return WebhookOutcomeConstants.Ignored.ToModel();
                }

            default:
                return WebhookOutcomeConstants.Ignored.ToModel();
        }
    }

    // --------------------------------------------------------------------------------------- helpers

    private void RequireTwilioSignature(TwilioWebhookModel model, string url, string endpoint)
    {
        var token = _settings.Twilio.AuthToken;
        if (string.IsNullOrEmpty(token) || string.IsNullOrWhiteSpace(url))
        {
            _logger.LogWarning("A Twilio {Endpoint} webhook was refused: the auth token or the endpoint URL is not configured", endpoint);
            throw new ForbiddenException();
        }

        if (!TwilioSignatureVerifier.Verify(token, url, model.ToSignedPairs(), model.Signature))
        {
            _logger.LogWarning("A Twilio {Endpoint} webhook was refused: the signature does not match", endpoint);
            throw new ForbiddenException();
        }
    }

    private async Task<WebhookResultModel> SaveStatus(DeliveryStatusEvent report)
    {
        var result = await _deliveryStatus.Apply(report);
        await _context.SaveChangesAsync();
        return result.Outcome.ToModel();
    }

    private async Task<WebhookResultModel> SaveInbound(InboundMessageEvent inbound)
    {
        var result = await _inboundMessages.Record(inbound);

        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // Two copies of one reply arrived together and the unique index let one through. If the other is there, this was a replay.
            _context.ChangeTracker.Clear();
            var recorded = await _context.Message
                .AsNoTracking()
                .AnyAsync(x => x.ProviderName == inbound.ProviderName && x.ProviderMessageId == inbound.ProviderMessageId);
            if (!recorded)
                throw;

            _logger.LogInformation("A concurrent copy of an inbound {Channel} message was already recorded", inbound.Channel);
            return WebhookOutcomeConstants.Duplicate.ToModel();
        }

        return result.Outcome.ToModel();
    }
}
