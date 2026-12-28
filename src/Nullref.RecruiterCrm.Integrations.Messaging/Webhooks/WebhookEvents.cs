namespace Nullref.RecruiterCrm.Integrations.Messaging.Webhooks;

// Vendor-neutral results of reading a verified webhook. The vendors' own wire models stay internal to this assembly
// (standards.md section 22); Services.Core sees only these plain classes, which it maps onto its own models.

/// <summary>A message a person sent us: a text to our number or an email to our receiving address.</summary>
public sealed class InboundMessageEvent
{
    public ChannelConstants Channel { get; init; }

    /// <summary><c>Twilio</c> or <c>SES</c>: the <c>message.provider_name</c> it is stored under.</summary>
    public string ProviderName { get; init; } = string.Empty;

    /// <summary>The provider's id for this inbound message (Twilio's <c>MessageSid</c>, SES's receiving message id). A replay carries the same one.</summary>
    public string ProviderMessageId { get; init; } = string.Empty;

    /// <summary>The sender, already normalised (E.164 for a text, lower-case address for an email).</summary>
    public string From { get; init; } = string.Empty;

    /// <summary>Our number or address, normalised when it can be.</summary>
    public string To { get; init; } = string.Empty;

    public string? Subject { get; init; }

    /// <summary>The text of the reply; for an email, the first text/plain part when one could be read.</summary>
    public string Body { get; init; } = string.Empty;
}

/// <summary>A provider's report on one message we sent.</summary>
public sealed class DeliveryStatusEvent
{
    public string ProviderName { get; init; } = string.Empty;

    /// <summary>The id the send returned (Twilio's <c>SM...</c> sid, SES's message id): what <c>message.provider_message_id</c> holds.</summary>
    public string ProviderMessageId { get; init; } = string.Empty;

    /// <summary><see cref="MessageStatusConstants.Queued"/>, <c>Sent</c>, <c>Delivered</c> or <c>Failed</c>; <c>Unknown</c> means the report changes no status (a complaint, for example).</summary>
    public MessageStatusConstants Status { get; init; }

    public string? ErrorCode { get; init; }

    public string? ErrorMessage { get; init; }

    /// <summary>What the report says about the recipient, if anything.</summary>
    public DeliverySignalConstants Signal { get; init; }
}
