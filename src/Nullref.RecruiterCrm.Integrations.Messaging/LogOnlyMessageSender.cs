namespace Nullref.RecruiterCrm.Integrations.Messaging;

/// <summary>
/// The default sender: delivers nothing. The caller records the message in the outbox (the <c>message</c> table) and this
/// only reports success with a synthetic provider id, so the rest of the pipeline behaves exactly as it will with a real one.
/// </summary>
/// <remarks>
/// The "From" it reports is the configured Twilio number or email sender when there is one (so the outbox shows what a real
/// send would have used) and a fixed placeholder otherwise.
/// </remarks>
public sealed class LogOnlyMessageSender : LoggerContainer, IMessageSender
{
    public const string ProviderName = "LogOnly";
    public const string PlaceholderFrom = "log-only";

    private readonly MessagingSettings _settings;

    public LogOnlyMessageSender(ILoggerFactory loggerFactory, MessagingSettings settings)
        : base(loggerFactory)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
    }

    public string Name => ProviderName;

    public string FromAddress(ChannelConstants channel)
    {
        var configured = channel switch
        {
            ChannelConstants.Sms => _settings.Twilio.FromNumber,
            ChannelConstants.Email => _settings.Email.FromAddress,
            _ => string.Empty,
        };
        return string.IsNullOrWhiteSpace(configured) ? PlaceholderFrom : configured;
    }

    public Task<SendResult> Send(OutboundMessage message)
    {
        // The recipient and the text are deliberately not logged: the outbox row is the record, and logs are not for personal data.
        _logger.LogInformation("Log-only sender accepted {Channel} message {MessageId}; nothing was delivered", message.Channel, message.MessageId);
        return Task.FromResult(SendResult.Success($"logonly-{message.MessageId:N}"));
    }
}
