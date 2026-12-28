namespace Nullref.RecruiterCrm.Integrations.Messaging.Email;

/// <summary>
/// The email <see cref="IMessageSender"/>: the checks every outgoing email must pass, then the <see cref="IEmailTransport"/>.
/// Used only when <c>Messaging:EmailEnabled</c> is true.
/// </summary>
/// <remarks>
/// <para>
/// <b>Defence in depth, not the gate.</b> The composer already put the unsubscribe link and postal address in the body. This
/// refuses, whatever the caller did, an email with no unsubscribe link, no subject, no body, or a line break in the subject or
/// recipient (header injection).
/// </para>
/// <para>The provider name stored is the transport's (<c>SES</c>), because that is who has the message.</para>
/// </remarks>
public sealed class EmailMessageSender : LoggerContainer, IMessageSender
{
    private readonly IEmailTransport _transport;
    private readonly MessagingSettings _settings;

    public EmailMessageSender(ILoggerFactory loggerFactory, IEmailTransport transport, MessagingSettings settings)
        : base(loggerFactory)
    {
        _transport = transport ?? throw new ArgumentNullException(nameof(transport));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
    }

    public string Name => _transport.Name;

    public string FromAddress(ChannelConstants channel)
        => string.IsNullOrWhiteSpace(_settings.Email.FromAddress) ? "email" : _settings.Email.FromAddress;

    public async Task<SendResult> Send(OutboundMessage message)
    {
        if (message is null)
            return SendResult.Failure("BadRequest", "No message was given.");

        if (message.Channel != ChannelConstants.Email)
            return SendResult.Failure("WrongChannel", "The email sender only sends email.");

        if (string.IsNullOrWhiteSpace(message.To) || string.IsNullOrWhiteSpace(message.Subject) || string.IsNullOrWhiteSpace(message.Body))
            return SendResult.Failure("BadRequest", "An email needs a recipient, a subject and a body.");

        if (HasLineBreak(message.To) || HasLineBreak(message.Subject))
            return SendResult.Failure("BadRequest", "The recipient and subject must each be a single line.");

        if (string.IsNullOrWhiteSpace(message.UnsubscribeUrl))
            return SendResult.Failure("MissingUnsubscribe", "An email is never sent without an unsubscribe link.");

        try
        {
            return await _transport.Send(message);
        }
        catch (Exception exception)
        {
            // The contract says a transport never throws; this keeps that true even for one that breaks it.
            _logger.LogWarning(exception, "Email transport threw for message {MessageId}", message.MessageId);
            return SendResult.Failure("Exception", $"The email provider could not be reached ({exception.GetType().Name}).");
        }
    }

    private static bool HasLineBreak(string text)
        => text.Contains('\r') || text.Contains('\n');
}
