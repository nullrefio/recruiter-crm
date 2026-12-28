using System.Text.Json;
using System.Text.Json.Serialization;
using Nullref.RecruiterCrm.Integrations.Messaging.Email;

namespace Nullref.RecruiterCrm.Integrations.Messaging.Webhooks;

/// <summary>What an SES notification, once read, asks of us. Both null means "nothing this system acts on" (or unreadable).</summary>
public sealed record ParsedSesEvent(DeliveryStatusEvent? Delivery, InboundMessageEvent? Inbound)
{
    public static readonly ParsedSesEvent Nothing = new(null, null);
}

/// <summary>
/// Reads the JSON that SES publishes through SNS (the <c>Message</c> of a verified SNS notification): an event-publishing event
/// (<c>eventType</c>: Send, Delivery, Bounce, Complaint, Reject) or a legacy/receiving notification (<c>notificationType</c>:
/// Delivery, Bounce, Complaint, Received).
/// </summary>
/// <remarks>
/// <para>
/// <b>Status: written from general knowledge of SES's event JSON, never run against SES.</b> The field names used are
/// <c>mail.messageId</c>, <c>mail.source</c>, <c>mail.destination</c>, <c>mail.commonHeaders.{from,to,subject}</c>,
/// <c>bounce.bounceType</c>/<c>bounceSubType</c>/<c>bouncedRecipients[].diagnosticCode</c> and, for received mail, the raw message
/// in <c>content</c> (present only when the receipt rule's SNS action includes it, which AWS limits to about 150 KB).
/// </para>
/// <para>
/// What each means here: Delivery = delivered; Bounce = failed, and a <c>Permanent</c> one also signals a hard bounce; Complaint =
/// a complaint signal and no status change; Reject = failed; Send = sent; Received = an inbound email. Delay, open, click and
/// anything else is ignored. Pure; never throws.
/// </para>
/// </remarks>
public static class SesNotificationParser
{
    private const int MaxBodyLength = 5000;

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public static ParsedSesEvent Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return ParsedSesEvent.Nothing;

        SesWireEvent? wire;
        try
        {
            wire = JsonSerializer.Deserialize<SesWireEvent>(json, JsonOptions);
        }
        catch (JsonException)
        {
            return ParsedSesEvent.Nothing;
        }

        var kind = wire?.EventType ?? wire?.NotificationType;
        if (wire is null || string.IsNullOrWhiteSpace(kind))
            return ParsedSesEvent.Nothing;

        var messageId = wire.Mail?.MessageId?.Trim();
        if (string.IsNullOrEmpty(messageId))
            return ParsedSesEvent.Nothing;

        switch (kind.Trim().ToLowerInvariant())
        {
            case "send":
                return Status(messageId, MessageStatusConstants.Sent, null, null, DeliverySignalConstants.Unknown);

            case "delivery":
                return Status(messageId, MessageStatusConstants.Delivered, null, null, DeliverySignalConstants.Unknown);

            case "bounce":
                {
                    var permanent = string.Equals(wire.Bounce?.BounceType, "Permanent", StringComparison.OrdinalIgnoreCase);
                    var type = Clean(wire.Bounce?.BounceType) ?? "Unknown";
                    var subType = Clean(wire.Bounce?.BounceSubType);
                    var detail = Clean(wire.Bounce?.BouncedRecipients?.FirstOrDefault()?.DiagnosticCode);
                    return Status(
                        messageId,
                        MessageStatusConstants.Failed,
                        subType is null ? $"Bounce:{type}" : $"Bounce:{type}:{subType}",
                        detail is null ? $"The email bounced ({type})." : Cut(detail, 300),
                        permanent ? DeliverySignalConstants.HardBounce : DeliverySignalConstants.Unknown);
                }

            case "complaint":
                return Status(messageId, MessageStatusConstants.Unknown, null, null, DeliverySignalConstants.Complaint);

            case "reject":
                return Status(messageId, MessageStatusConstants.Failed, "Reject", "SES rejected the message before sending.", DeliverySignalConstants.Unknown);

            case "received":
                return Received(wire, messageId);

            default:
                return ParsedSesEvent.Nothing;
        }
    }

    private static ParsedSesEvent Status(string messageId, MessageStatusConstants status, string? errorCode, string? errorMessage, DeliverySignalConstants signal)
        => new(
            new DeliveryStatusEvent
            {
                ProviderName = SesEmailTransport.ProviderName,
                ProviderMessageId = messageId,
                Status = status,
                ErrorCode = errorCode,
                ErrorMessage = errorMessage,
                Signal = signal,
            },
            null);

    private static ParsedSesEvent Received(SesWireEvent wire, string messageId)
    {
        var headers = wire.Mail?.CommonHeaders;
        var fromText = headers?.From?.FirstOrDefault(x => !string.IsNullOrWhiteSpace(x)) ?? wire.Mail?.Source;
        if (!EmailAddressNormalizer.TryNormalize(AddressOf(fromText), out var from))
            return ParsedSesEvent.Nothing;

        var toText = wire.Mail?.Destination?.FirstOrDefault(x => !string.IsNullOrWhiteSpace(x))
                     ?? headers?.To?.FirstOrDefault(x => !string.IsNullOrWhiteSpace(x));
        var toAddress = AddressOf(toText);
        var to = EmailAddressNormalizer.TryNormalize(toAddress, out var normalizedTo) ? normalizedTo : toAddress ?? string.Empty;

        var body = MimeText.ExtractPlainText(wire.Content);
        if (body.Length == 0)
            body = "(no text content was included in the notification)";
        if (body.Length > MaxBodyLength)
            body = body[..MaxBodyLength];

        return new ParsedSesEvent(
            null,
            new InboundMessageEvent
            {
                Channel = ChannelConstants.Email,
                ProviderName = SesEmailTransport.ProviderName,
                ProviderMessageId = messageId,
                From = from,
                To = to,
                Subject = Cut(Clean(headers?.Subject), 300),
                Body = body,
            });
    }

    /// <summary>The address inside "Name &lt;a@b.com&gt;", or the text itself when there are no angle brackets.</summary>
    internal static string? AddressOf(string? headerValue)
    {
        if (string.IsNullOrWhiteSpace(headerValue))
            return null;

        var open = headerValue.LastIndexOf('<');
        var close = headerValue.LastIndexOf('>');
        return open >= 0 && close > open ? headerValue[(open + 1)..close].Trim() : headerValue.Trim();
    }

    private static string? Clean(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;

        // One line, no control characters: these end up in a stored error column and a subject line.
        var chars = text.Trim().Select(c => char.IsControl(c) ? ' ' : c).ToArray();
        return new string(chars);
    }

    private static string? Cut(string? text, int maxLength)
        => text is null || text.Length <= maxLength ? text : text[..maxLength];
}

// External wire models (standards.md section 22): SES's own field names, all nullable. Internal; not IModel.
internal sealed class SesWireEvent
{
    [JsonPropertyName("eventType")] public string? EventType { get; set; }
    [JsonPropertyName("notificationType")] public string? NotificationType { get; set; }
    [JsonPropertyName("mail")] public SesWireMail? Mail { get; set; }
    [JsonPropertyName("bounce")] public SesWireBounce? Bounce { get; set; }
    [JsonPropertyName("content")] public string? Content { get; set; }
}

internal sealed class SesWireMail
{
    [JsonPropertyName("messageId")] public string? MessageId { get; set; }
    [JsonPropertyName("source")] public string? Source { get; set; }
    [JsonPropertyName("destination")] public List<string>? Destination { get; set; }
    [JsonPropertyName("commonHeaders")] public SesWireCommonHeaders? CommonHeaders { get; set; }
}

internal sealed class SesWireCommonHeaders
{
    [JsonPropertyName("from")] public List<string>? From { get; set; }
    [JsonPropertyName("to")] public List<string>? To { get; set; }
    [JsonPropertyName("subject")] public string? Subject { get; set; }
}

internal sealed class SesWireBounce
{
    [JsonPropertyName("bounceType")] public string? BounceType { get; set; }
    [JsonPropertyName("bounceSubType")] public string? BounceSubType { get; set; }
    [JsonPropertyName("bouncedRecipients")] public List<SesWireBouncedRecipient>? BouncedRecipients { get; set; }
}

internal sealed class SesWireBouncedRecipient
{
    [JsonPropertyName("emailAddress")] public string? EmailAddress { get; set; }
    [JsonPropertyName("diagnosticCode")] public string? DiagnosticCode { get; set; }
}
