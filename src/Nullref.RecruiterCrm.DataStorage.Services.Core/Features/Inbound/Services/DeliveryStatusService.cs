using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Inbound.Models;
using Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Inbound.Utilities;
using Nullref.RecruiterCrm.Integrations.Messaging.Webhooks;

namespace Nullref.RecruiterCrm.DataStorage.Services.Core.Features.Inbound.Services;

public interface IDeliveryStatusService
{
    /// <summary>
    /// Applies a provider's delivery report to the message it is about. <b>Leaves the changes unsaved</b>; the caller saves once. Idempotent:
    /// a replay, or a report that would move the status backwards, changes nothing and is reported as a duplicate.
    /// </summary>
    Task<DeliveryStatusResult> Apply(DeliveryStatusEvent report);
}

/// <summary>
/// Delivery status from Twilio callbacks and SES events (decision D8). No caller.
/// </summary>
/// <remarks>
/// <para>
/// <b>The match is the outbound message's provider id</b> (<c>Message.ProviderMessageId</c>, with its provider name): Twilio's <c>SM...</c> sid,
/// SES's message id. The log-only sender's <c>logonly-{id}</c> ids are never reported by anyone. A report about a message we do not
/// have is <c>Unmatched</c>, changes nothing, and is not an error.
/// </para>
/// <para>
/// <b>Status rules</b> are <see cref="DeliveryStatusRules"/>: forwards only, Delivered and Failed are final. A Delivered report stamps
/// <c>DeliveredTimestamp</c> once; a Failed report records the provider's code and message. Sent, Delivered and Failed stamp nothing twice.
/// </para>
/// <para>
/// <b>Signals about the recipient</b> are acted on even when the status does not move (they are idempotent): a Twilio 21610 (the person already
/// replied STOP to Twilio) is treated as a STOP; an SES complaint withdraws email consent and suppresses the address; a permanent bounce suppresses
/// the address and marks the contact point inactive. The address acted on is the one stored on <i>our</i> message row, never one taken from the
/// report. No activity is written for a status change (the send already put one on the timeline).
/// </para>
/// </remarks>
[ScopedLifetime]
public class DeliveryStatusService : ServiceBase, IDeliveryStatusService
{
    private readonly IOptOutService _optOut;

    public DeliveryStatusService(IServiceConfiguration serviceConfiguration, IOptOutService optOut)
        : base(serviceConfiguration)
    {
        _optOut = optOut.ThrowIfArgumentNull();
    }

    public async Task<DeliveryStatusResult> Apply(DeliveryStatusEvent report)
    {
        report.ThrowIfArgumentNull();

        if (string.IsNullOrWhiteSpace(report.ProviderName) || string.IsNullOrWhiteSpace(report.ProviderMessageId))
            return new DeliveryStatusResult { Outcome = WebhookOutcomeConstants.Ignored };

        var now = _dateService.CurrentDate;

        var message = await _context.Message
            .FirstOrDefaultAsync(x => x.Direction == DirectionConstants.Outbound
                                      && x.ProviderName == report.ProviderName
                                      && x.ProviderMessageId == report.ProviderMessageId);
        if (message is null)
            return new DeliveryStatusResult { Outcome = WebhookOutcomeConstants.Unmatched };

        var statusChanged = DeliveryStatusRules.Advances(message.Status, report.Status);
        if (statusChanged)
        {
            message.Status = report.Status;

            switch (report.Status)
            {
                case MessageStatusConstants.Sent:
                    message.SentTimestamp ??= now;
                    break;

                case MessageStatusConstants.Delivered:
                    message.SentTimestamp ??= now;
                    message.DeliveredTimestamp = now;
                    break;

                case MessageStatusConstants.Failed:
                    message.ErrorCode = Cut(report.ErrorCode ?? "Failed", DbEntity.Message.MaxLengthValues.ErrorCode);
                    message.ErrorMessage = Cut(report.ErrorMessage, DbEntity.Message.MaxLengthValues.ErrorMessage);
                    break;
            }
        }

        var signalChanged = report.Signal != DeliverySignalConstants.Unknown && await ApplySignal(message, report.Signal);

        return new DeliveryStatusResult
        {
            Outcome = statusChanged || signalChanged ? WebhookOutcomeConstants.Processed : WebhookOutcomeConstants.Duplicate,
            StatusChanged = statusChanged,
        };
    }

    private async Task<bool> ApplySignal(DbEntity.Message message, DeliverySignalConstants signal)
    {
        var request = signal switch
        {
            DeliverySignalConstants.OptedOut => new OptOutRequest
            {
                Channel = message.Channel,
                Value = message.ToAddress,
                Reason = SuppressionReasonConstants.OptOut,
                Detail = "The provider reported that the recipient has opted out.",
                ProspectId = message.ProspectId,
                StopEnrollments = true,
                EnrollmentStopReason = "Opted out (provider report)",
            },
            DeliverySignalConstants.Complaint => new OptOutRequest
            {
                Channel = ChannelConstants.Email,
                Value = message.ToAddress,
                Reason = SuppressionReasonConstants.Complaint,
                Detail = "The recipient marked an email as spam.",
                ProspectId = message.ProspectId,
            },
            DeliverySignalConstants.HardBounce => new OptOutRequest
            {
                Channel = ChannelConstants.Email,
                Value = message.ToAddress,
                Reason = SuppressionReasonConstants.Bounced,
                Detail = "The address bounced permanently.",
                ProspectId = message.ProspectId,
                WithdrawConsent = false,
                DeactivateContactPoints = true,
            },
            _ => null,
        };

        if (request is null)
            return false;

        var result = await _optOut.Apply(request);
        return result.Changed;
    }

    private static string? Cut(string? text, int maxLength)
        => text is null || text.Length <= maxLength ? text : text[..maxLength];
}
