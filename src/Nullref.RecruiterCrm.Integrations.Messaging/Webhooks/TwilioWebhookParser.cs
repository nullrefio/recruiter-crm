using Nullref.RecruiterCrm.Integrations.Messaging.Twilio;

namespace Nullref.RecruiterCrm.Integrations.Messaging.Webhooks;

/// <summary>
/// Reads the form fields of a Twilio webhook <b>after its signature has been verified</b>. Field names are Twilio's
/// (<c>MessageSid</c>, <c>From</c>, <c>To</c>, <c>Body</c>, <c>MessageStatus</c>, <c>ErrorCode</c>, <c>NumMedia</c>), written from general
/// knowledge of the Programmable Messaging webhook parameters and not checked against Twilio's current documentation.
/// </summary>
/// <remarks>Pure; never throws. A request it cannot make sense of gives null, which the caller reports as ignored.</remarks>
public static class TwilioWebhookParser
{
    /// <summary>The longest reply kept. Twilio's own limit is lower; this only stops a hostile body being stored whole.</summary>
    public const int MaxBodyLength = 4000;

    /// <summary>Twilio error 21610: "attempt to send to unsubscribed recipient", reported when the person has already replied STOP to Twilio.</summary>
    public const string UnsubscribedRecipientErrorCode = "21610";

    /// <summary>An incoming text. Null when it has no message id or its sender is not a phone number (a WhatsApp or short-code sender, for example).</summary>
    public static InboundMessageEvent? ParseInbound(IReadOnlyDictionary<string, string> form)
    {
        if (form is null)
            return null;

        var sid = First(form, "MessageSid", "SmsSid");
        var from = First(form, "From");
        if (sid is null || from is null)
            return null;

        if (!PhoneNumberNormalizer.TryNormalize(from, out var sender))
            return null;

        var to = First(form, "To") ?? string.Empty;
        var recipient = PhoneNumberNormalizer.TryNormalize(to, out var normalizedTo) ? normalizedTo : to;

        form.TryGetValue("Body", out var body);
        body = (body ?? string.Empty).Trim();
        if (body.Length == 0 && int.TryParse(First(form, "NumMedia"), out var media) && media > 0)
            body = "(media message; attachments are not stored)";
        if (body.Length > MaxBodyLength)
            body = body[..MaxBodyLength];

        return new InboundMessageEvent
        {
            Channel = ChannelConstants.Sms,
            ProviderName = TwilioSmsSender.ProviderName,
            ProviderMessageId = sid,
            From = sender,
            To = recipient,
            Body = body,
        };
    }

    /// <summary>A status callback for a text we sent. Null when it names no message or reports nothing this system acts on.</summary>
    public static DeliveryStatusEvent? ParseStatus(IReadOnlyDictionary<string, string> form)
    {
        if (form is null)
            return null;

        var sid = First(form, "MessageSid", "SmsSid");
        var raw = First(form, "MessageStatus", "SmsStatus")?.ToLowerInvariant();
        if (sid is null || raw is null)
            return null;

        var status = raw switch
        {
            "queued" or "accepted" or "scheduled" or "sending" => MessageStatusConstants.Queued,
            "sent" => MessageStatusConstants.Sent,
            "delivered" or "read" => MessageStatusConstants.Delivered,
            "undelivered" or "failed" => MessageStatusConstants.Failed,
            _ => MessageStatusConstants.Unknown,
        };

        var errorCode = First(form, "ErrorCode");
        var signal = errorCode == UnsubscribedRecipientErrorCode ? DeliverySignalConstants.OptedOut : DeliverySignalConstants.Unknown;

        if (status == MessageStatusConstants.Unknown && signal == DeliverySignalConstants.Unknown)
            return null;

        return new DeliveryStatusEvent
        {
            ProviderName = TwilioSmsSender.ProviderName,
            ProviderMessageId = sid,
            Status = status,
            ErrorCode = errorCode is null ? null : $"Twilio{errorCode}",
            ErrorMessage = errorCode is null ? null : $"Twilio reported error {errorCode} ({raw}).",
            Signal = signal,
        };
    }

    private static string? First(IReadOnlyDictionary<string, string> form, params string[] names)
    {
        foreach (var name in names)
        {
            if (form.TryGetValue(name, out var value) && !string.IsNullOrWhiteSpace(value))
                return value.Trim();
        }

        return null;
    }
}
