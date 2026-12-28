namespace Nullref.RecruiterCrm.Integrations.Messaging;

/// <summary>
/// One message handed to an <see cref="IMessageSender"/>: already composed, already cleared by the contact gate. The sender
/// adds nothing and decides nothing; it only delivers.
/// </summary>
/// <remarks>
/// A plain class on purpose (standards.md section 22): this assembly has no EF and no <c>IModel</c>, and nothing here is ever
/// returned from a controller.
/// </remarks>
public sealed class OutboundMessage
{
    /// <summary>Our <c>message</c> row id. Used only for the provider's logs and as the idempotency hint; the provider's own id comes back in <see cref="SendResult"/>.</summary>
    public Guid MessageId { get; init; }

    public ChannelConstants Channel { get; init; }

    /// <summary>Recipient: an E.164 number for a text, an address for an email. Already normalised.</summary>
    public string To { get; init; } = string.Empty;

    /// <summary>Sender number or address, as <see cref="IMessageSender.FromAddress"/> reported it.</summary>
    public string From { get; init; } = string.Empty;

    /// <summary>Email only.</summary>
    public string? Subject { get; init; }

    public string Body { get; init; } = string.Empty;

    /// <summary>Email only: the one-click unsubscribe address, sent as the <c>List-Unsubscribe</c> header as well as in the body.</summary>
    public string? UnsubscribeUrl { get; init; }
}

/// <summary>What a sender reports. A sender never throws; a failure is <see cref="Succeeded"/> false with a code and a message.</summary>
public sealed class SendResult
{
    public bool Succeeded { get; init; }

    /// <summary>The provider's id for the message, the key a delivery webhook looks it up by. Null on failure.</summary>
    public string? ProviderMessageId { get; init; }

    /// <summary>A short stable code such as <c>NotConfigured</c>, <c>Http401</c> or the provider's own error code.</summary>
    public string? ErrorCode { get; init; }

    /// <summary>A sentence for a person. Never contains a secret.</summary>
    public string? ErrorMessage { get; init; }

    public static SendResult Success(string? providerMessageId)
        => new() { Succeeded = true, ProviderMessageId = providerMessageId };

    public static SendResult Failure(string errorCode, string errorMessage)
        => new() { Succeeded = false, ErrorCode = errorCode, ErrorMessage = errorMessage };
}
